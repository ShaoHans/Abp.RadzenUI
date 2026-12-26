using Abp.RadzenUI.Components.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Radzen;
using Radzen.Blazor;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

/// <summary>页面不继承 AbpCrudPageBase，自己在 <c>OnInitializedAsync</c> 里查询第一页。</summary>
public class PageOwnQueryTests : GridTestBase
{
    private readonly List<(bool ByPage, int Skip, string? Sorting)> _queries = [];
    private QueryPage _page = default!;
    private bool _queriesItself = true;
    private int _permissionDelay;
    private int _pageQueryDelay;
    private int _totalsDelay;

    public PageOwnQueryTests() =>
        Page = builder =>
        {
            builder.OpenComponent<QueryPage>(0);
            builder.AddComponentParameter(1, nameof(QueryPage.Test), this);
            builder.CloseComponent();
        };

    [Theory]
    [InlineData(false, 0, 0, 0)]
    [InlineData(true, 0, 0, 0)]
    [InlineData(true, 0, 10, 0)]
    [InlineData(true, 6, 0, 0)]
    [InlineData(true, 6, 10, 0)]
    [InlineData(false, 0, 10, 0)]
    [InlineData(false, 6, 10, 0)]
    // 列表之后还要查合计：页面的结果可能在表格的查询结束之前到达。
    [InlineData(true, 0, 10, 20)]
    [InlineData(true, 6, 0, 20)]
    [InlineData(true, 6, 10, 20)]
    public async Task Rows_match_the_restored_page(bool roundTrips, int permissionDelay, int pageQueryDelay, int totalsDelay)
    {
        UseRoundTrips(roundTrips);
        await UseListAsync();
        (_permissionDelay, _pageQueryDelay, _totalsDelay) = (permissionDelay, pageQueryDelay, totalsDelay);

        await GoAsync("/list");

        Assert.Equal(2, _page.Grid.CurrentPage);
        Assert.Equal("n20", _page.Items[0].Name);
        Assert.Equal((false, 20, "Name desc"), _queries[^1]);
        Assert.InRange(_queries.Count, 2, 3);
    }

    [Fact]
    public async Task Overwritten_rows_are_queried_again_only_once()
    {
        await UseListAsync();
        (_permissionDelay, _pageQueryDelay) = (6, 10);
        await GoAsync("/list");
        _queries.Clear();

        await Renderer.RunAsync(_page.RemoveFirst);

        Assert.Empty(_queries);
        Assert.Equal(9, _page.Items.Count);
    }

    [Fact]
    public async Task Without_a_page_query_nothing_is_queried_twice()
    {
        _queriesItself = false;
        await UseListAsync();

        await GoAsync("/list");
        await Renderer.RunAsync(() => _page.Grid.GoToPage(3));
        await Renderer.RunAsync(() => _page.Grid.GoToPage(4));

        Assert.Equal([20, 30, 40], _queries.Select(x => x.Skip));
    }

    [Fact]
    public async Task First_visit_is_queried_by_the_page_only()
    {
        (_permissionDelay, _pageQueryDelay) = (6, 10);

        await GoAsync("/list");

        Assert.Equal((true, 0, null), Assert.Single(_queries));
    }

    private async Task UseListAsync()
    {
        await GoAsync("/list");
        await Renderer.RunAsync(() =>
        {
            _page.Grid.OrderByDescending("Name");
            return Task.CompletedTask;
        });
        await Renderer.RunAsync(() => _page.Grid.GoToPage(2));
        await GoAsync("/other");
        _queries.Clear();
    }

    private static async Task DelayAsync(int turns)
    {
        for (var i = 0; i < turns; i++)
        {
            await Task.Yield();
        }
    }

    private sealed record Item(string Name);

    private sealed class QueryPage : ComponentBase
    {
        private int _count;

        [Parameter]
        public PageOwnQueryTests Test { get; set; } = default!;

        public LocalizedDataGrid<Item> Grid { get; private set; } = default!;

        public List<Item> Items { get; private set; } = [];

        public Task RemoveFirst()
        {
            Items = Items.Skip(1).ToList();
            StateHasChanged();
            return Task.CompletedTask;
        }

        protected override async Task OnInitializedAsync()
        {
            Test._page = this;
            await DelayAsync(Test._permissionDelay);
            if (Test._queriesItself)
            {
                await QueryAsync(new LoadDataArgs { Top = 10 }, byPage: true);
            }
        }

        private async Task QueryAsync(LoadDataArgs args, bool byPage)
        {
            var skip = args.Skip ?? 0;
            Test._queries.Add((byPage, skip, string.IsNullOrEmpty(args.OrderBy) ? null : args.OrderBy));
            await DelayAsync(1 + (byPage ? Test._pageQueryDelay : 0));
            Items = Enumerable.Range(skip, args.Top ?? 10).Select(x => new Item("n" + x)).ToList();
            _count = 100;
            if (Test._totalsDelay > 0)
            {
                StateHasChanged();
                await DelayAsync(Test._totalsDelay);
            }
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<LocalizedDataGrid<Item>>(0);
            builder.AddComponentParameter(1, "Data", Items);
            builder.AddComponentParameter(2, "Count", _count);
            builder.AddComponentParameter(3, "LoadData", EventCallback.Factory.Create<LoadDataArgs>(this, x => QueryAsync(x, byPage: false)));
            builder.AddComponentParameter(4, "AllowPaging", true);
            builder.AddComponentParameter(5, "AllowSorting", true);
            builder.AddComponentParameter(6, "Columns", (RenderFragment)(columns =>
            {
                columns.OpenComponent<RadzenDataGridColumn<Item>>(0);
                columns.AddComponentParameter(1, "Property", "Name");
                columns.CloseComponent();
            }));
            builder.AddComponentReferenceCapture(7, x => Grid = (LocalizedDataGrid<Item>)x);
            builder.CloseComponent();
        }
    }
}
