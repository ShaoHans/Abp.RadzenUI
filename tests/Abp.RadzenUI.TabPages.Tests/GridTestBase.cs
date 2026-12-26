using Abp.RadzenUI.Components.Shared;
using Abp.RadzenUI.Features.TabPages;
using Abp.RadzenUI.Infrastructure.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using Radzen;
using Radzen.Blazor;
using Xunit;

#pragma warning disable BL0006 // 测试渲染器只能基于这些类型

namespace Abp.RadzenUI.TabPages.Tests;

/// <summary>真实渲染页面和 <see cref="LocalizedDataGrid{TItem}"/>，记录每次查询。</summary>
public abstract class GridTestBase : TabPageTestBase, IAsyncLifetime
{
    private ServiceProvider _services = default!;
    private Host _host = default!;
    private string? _currentPath;

    internal TestRenderer Renderer { get; private set; } = default!;

    private protected FakeJsRuntime Js { get; } = new();

    protected GridPageSizePreferenceService PageSize { get; } = new();

    protected TabPageManager Manager { get; private set; } = default!;

    /// <summary><c>false</c> 时页面在标签页的级联范围之外。</summary>
    protected bool Cascades { get; set; } = true;

    /// <summary>页面内容，路径为 <c>/list</c> 时渲染。</summary>
    protected RenderFragment Page { get; set; } = _ => { };

    public async Task InitializeAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddRadzenComponents();
        services.AddSingleton<IJSRuntime>(Js);
        services.AddSingleton(PageSize);
        services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        services.AddSingleton<NavigationManager, FakeNavigationManager>();
        services.AddSingleton(typeof(IStringLocalizer<>), typeof(EmptyLocalizer<>));
        services.AddSingleton<IStringLocalizerFactory, EmptyLocalizerFactory>();
        ConfigureServices(services);
        _services = services.BuildServiceProvider();
        Renderer = new TestRenderer(_services, _services.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>());
        await UseManagerAsync(enabled: true);
    }

    public async Task DisposeAsync()
    {
        await Renderer.DisposeAsync();
        await _services.DisposeAsync();
    }

    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <summary>换一个管理器，存储不变，相当于刷新浏览器。</summary>
    protected async Task UseManagerAsync(bool enabled)
    {
        Manager = CreateManager();
        await Manager.InitializeAsync(Owner, enabled, suspended: false);
        _currentPath = null;
        _host = new Host(this);
        await Renderer.RunAsync(() =>
        {
            Renderer.Mount(_host);
            return Task.CompletedTask;
        });
    }

    protected void UseRoundTrips(bool roundTrips) => Renderer.RoundTrip = Js.RoundTrip = roundTrips;

    protected Task GoAsync(string url) => Renderer.RunAsync(() =>
    {
        Navigate(url);
        return Task.CompletedTask;
    });

    /// <summary>地址不变时重建页面，如再点一次同一菜单而权限检查是异步的。</summary>
    protected async Task RebuildPageAsync()
    {
        var path = _currentPath;
        foreach (var current in new[] { null, path })
        {
            await Renderer.RunAsync(() =>
            {
                _currentPath = current;
                _host.Refresh();
                return Task.CompletedTask;
            });
        }
    }

    /// <summary>不等页面安静下来，须在调度器上调用。</summary>
    protected void Navigate(string url)
    {
        Go(Manager, url);
        _currentPath = PathOf(url);
        _host.Refresh();
    }

    private sealed class Host(GridTestBase test) : ComponentBase
    {
        public void Refresh() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            RenderFragment body = test._currentPath == "/list" ? test.Page : _ => { };
            if (!test.Cascades)
            {
                builder.AddContent(0, body);
                return;
            }

            builder.OpenComponent<CascadingValue<TabPageContext>>(1);
            builder.SetKey(test.Manager.PageKey);
            builder.AddComponentParameter(2, "Value", test.Manager.Context);
            builder.AddComponentParameter(3, "IsFixed", true);
            builder.AddComponentParameter(4, "ChildContent", body);
            builder.CloseComponent();
        }
    }

    private sealed class FakeNavigationManager : NavigationManager
    {
        public FakeNavigationManager() => Initialize("https://localhost/", "https://localhost/list");
    }

    private sealed class EmptyLocalizer<T> : IStringLocalizer<T>
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] => this[name];

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }

    private sealed class EmptyLocalizerFactory : IStringLocalizerFactory
    {
        public IStringLocalizer Create(Type resourceSource) => new EmptyLocalizer<object>();

        public IStringLocalizer Create(string baseName, string location) => new EmptyLocalizer<object>();
    }
}
