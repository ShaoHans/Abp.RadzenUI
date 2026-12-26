using Abp.RadzenUI.Components.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Radzen;
using Radzen.Blazor;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class AbpCrudPageBaseTests : GridTestBase
{
    private readonly List<(int Skip, int Top, string? Sorting)> _queries = [];
    private CrudPage _page = default!;
    private bool _asyncPermissions;
    private bool _awaitsBeforeBase;
    private bool _showsGrid = true;
    private string? _gridKey;
    private string? _pageKey;

    public AbpCrudPageBaseTests() =>
        Page = builder =>
        {
            builder.OpenComponent<CrudPage>(0);
            builder.AddComponentParameter(1, nameof(CrudPage.Test), this);
            builder.CloseComponent();
        };

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    public async Task Restored_list_is_queried_once_by_the_grid(bool roundTrips, bool asyncPermissions, bool awaitsBeforeBase)
    {
        UseRoundTrips(roundTrips);
        _asyncPermissions = asyncPermissions;
        _awaitsBeforeBase = awaitsBeforeBase;
        await UseListAsync();

        await GoAsync("/list");

        Assert.Equal((20, 10, "Name desc"), Assert.Single(_queries));
        Assert.Equal(2, _page.Grid.CurrentPage);
        Assert.Equal("n20", _page.Entities[0].Name);
        Assert.False(_page.IsLoading);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Restored_page_rebuilt_in_the_same_context_queries_again(bool asyncPermissions)
    {
        _asyncPermissions = asyncPermissions;
        await UseListAsync();
        await GoAsync("/list");
        _queries.Clear();
        var restored = _page;

        await RebuildPageAsync();

        Assert.NotSame(restored, _page);
        Assert.Equal((0, 10, null), Assert.Single(_queries));
        Assert.Equal("n0", _page.Entities[0].Name);
        Assert.False(_page.IsLoading);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Without_a_claiming_grid_the_page_queries(bool asyncPermissions)
    {
        _asyncPermissions = asyncPermissions;
        await UseListAsync();

        _showsGrid = false;
        await GoAsync("/list");

        Assert.Equal((0, 10, null), Assert.Single(_queries));
        Assert.Equal("n0", _page.Entities[0].Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Without_a_snapshot_the_page_queries_once(bool enabled)
    {
        await UseManagerAsync(enabled);
        await GoAsync("/list");

        Assert.Equal((0, 10, null), Assert.Single(_queries));
    }

    [Fact]
    public async Task Page_queries_again_after_tab_pages_are_turned_off()
    {
        await UseListAsync();
        await GoAsync("/list");
        await Renderer.RunAsync(() => Manager.SetEnabledAsync(false));
        await GoAsync("/other");
        _queries.Clear();

        // 关闭后上下文跨页面复用，不能记得上次恢复过。
        await GoAsync("/list");

        Assert.Equal((0, 10, null), Assert.Single(_queries));
    }

    [Fact]
    public async Task Custom_key_is_shared_by_page_and_grid()
    {
        _pageKey = _gridKey = "Orders";
        await UseListAsync();
        await GoAsync("/list");

        Assert.Equal(20, Assert.Single(_queries).Skip);
    }

    [Fact]
    public async Task Opted_out_grid_leaves_the_query_to_the_page()
    {
        _pageKey = _gridKey = "";
        await UseListAsync();
        await GoAsync("/list");

        Assert.Equal((0, 10, null), Assert.Single(_queries));
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        var appService = new Mock<IItemAppService>();
        appService.Setup(x => x.GetListAsync(It.IsAny<PagedAndSortedResultRequestDto>())).Returns(async (PagedAndSortedResultRequestDto input) =>
        {
            _queries.Add((input.SkipCount, input.MaxResultCount, string.IsNullOrEmpty(input.Sorting) ? null : input.Sorting));
            await Task.Yield();
            var items = Enumerable.Range(input.SkipCount, input.MaxResultCount).Select(x => new ItemDto { Id = Guid.NewGuid(), Name = "n" + x });
            return new PagedResultDto<ItemDto>(100, items.ToList());
        });
        services.AddSingleton(appService.Object);
        foreach (var type in InjectedTypes(typeof(CrudPage)).Where(x => services.All(s => s.ServiceType != x)))
        {
            // 其余依赖在这些测试中用不到。
            if (type.IsInterface)
            {
                services.AddSingleton(type, ((Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(type))!).Object);
            }
        }
    }

    /// <summary>打开列表，排序并翻到第 3 页后离开。</summary>
    private async Task UseListAsync()
    {
        await GoAsync("/list");
        Assert.Equal((0, 10, null), Assert.Single(_queries));
        await Renderer.RunAsync(() =>
        {
            _page.Grid.OrderByDescending("Name");
            return Task.CompletedTask;
        });
        await Renderer.RunAsync(() => _page.Grid.GoToPage(2));
        await GoAsync("/other");
        _queries.Clear();
    }

    private static IEnumerable<Type> InjectedTypes(Type? type)
    {
        for (; type is not null; type = type.BaseType)
        {
            foreach (var property in type.GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
            {
                if (property.IsDefined(typeof(InjectAttribute), false))
                {
                    yield return property.PropertyType;
                }
            }
        }
    }

    public interface IItemAppService : ICrudAppService<ItemDto, Guid>;

    public sealed class ItemDto : EntityDto<Guid>
    {
        public string? Name { get; set; }
    }

    private sealed class CrudPage : AbpCrudPageBase<IItemAppService, ItemDto, Guid>
    {
        [Parameter]
        public AbpCrudPageBaseTests Test { get; set; } = default!;

        public RadzenDataGrid<ItemDto> Grid => _grid;

        public IReadOnlyList<ItemDto> Entities => _entities;

        public bool IsLoading => _isLoading;

        protected override string TabStateKey => Test._pageKey ?? base.TabStateKey;

        protected override void OnInitialized() => Test._page = this;

        protected override async Task OnInitializedAsync()
        {
            if (Test._awaitsBeforeBase)
            {
                await Task.Yield();
            }

            await base.OnInitializedAsync();
        }

        protected override async Task SetPermissionsAsync()
        {
            if (Test._asyncPermissions)
            {
                await Task.Yield();
            }
        }

        protected override Task<ItemDto> SetEditDialogModelAsync(ItemDto dto) => Task.FromResult(dto);

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (!Test._showsGrid)
            {
                return;
            }

            builder.OpenComponent<LocalizedDataGrid<ItemDto>>(0);
            builder.AddComponentParameter(1, "Data", _entities);
            builder.AddComponentParameter(2, "Count", _totalCount);
            builder.AddComponentParameter(3, "LoadData", EventCallback.Factory.Create<LoadDataArgs>(this, LoadDataAsync));
            builder.AddComponentParameter(4, "AllowPaging", true);
            builder.AddComponentParameter(5, "AllowSorting", true);
            builder.AddComponentParameter(6, "TabStateKey", Test._gridKey);
            builder.AddComponentParameter(7, "Columns", (RenderFragment)(columns =>
            {
                columns.OpenComponent<RadzenDataGridColumn<ItemDto>>(0);
                columns.AddComponentParameter(1, "Property", "Name");
                columns.CloseComponent();
            }));
            builder.AddComponentReferenceCapture(8, x => _grid = (LocalizedDataGrid<ItemDto>)x);
            builder.CloseComponent();
        }
    }
}
