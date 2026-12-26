using Abp.RadzenUI.Features.TabPages;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class TabPageNavigatorTests : TabPageTestBase
{
    private readonly FakeNavigationManager _navigation = new();

    [Fact]
    public async Task Leaving_captures_the_page_and_returning_restores_it()
    {
        var (manager, _) = await StartAsync("/a", "/b", "/a");
        var filter = Track(manager, "filter", "");
        filter.Value = "x";

        _navigation.NavigateTo("/b");
        _navigation.NavigateTo("/a");

        Assert.Equal("x", Track(manager, "filter", "").Value);
    }

    [Theory]
    [InlineData("/404")]
    [InlineData("/Forbidden")]
    [InlineData("/account/linked-accounts/callback?x=1")]
    public async Task Excluded_pages_have_no_tab(string url)
    {
        var (manager, _) = await StartAsync("/a", url);

        Assert.Null(manager.Active);
        Assert.Equal(["/a"], Paths(manager));
    }

    [Fact]
    public async Task Not_found_content_has_no_tab()
    {
        var (manager, navigator) = await StartAsync("/a");
        _navigation.Navigated = () => navigator.Activate(isNotFound: true);

        _navigation.NavigateTo("/missing");

        Assert.Null(manager.Active);
        Assert.Equal(["/a"], Paths(manager));
    }

    [Fact]
    public async Task Clicking_a_menu_link_goes_to_the_saved_url()
    {
        var (manager, _) = await StartAsync("/products?code=A", "/b");
        SetMenu(manager, ("/products", "Products"));

        _navigation.Click("/products");

        Assert.Equal("https://localhost/products?code=A", _navigation.Uri);
    }

    [Fact]
    public async Task Clicking_the_menu_of_the_current_page_forgets_the_url_the_page_set()
    {
        var (manager, _) = await StartAsync("/orders");
        SetMenu(manager, ("/orders", "Orders"));
        manager.Context.SetUrl("/orders?status=Paid");

        _navigation.Click("/orders");

        Assert.Equal("https://localhost/orders", _navigation.Uri);
        Assert.Equal("./orders", manager.Active!.Url);
    }

    [Fact]
    public async Task Clicking_the_menu_of_another_page_goes_to_the_url_the_page_set()
    {
        var (manager, _) = await StartAsync("/orders?status=New");
        SetMenu(manager, ("/orders", "Orders"));
        manager.Context.SetUrl("/orders?status=Paid");
        _navigation.NavigateTo("/other");

        _navigation.Click("/orders");

        Assert.Equal("https://localhost/orders?status=Paid", _navigation.Uri);
    }

    [Fact]
    public async Task Navigating_in_code_is_not_redirected()
    {
        var (manager, _) = await StartAsync("/products?code=A", "/b");
        SetMenu(manager, ("/products", "Products"));

        _navigation.NavigateTo("/products");

        Assert.Equal("https://localhost/products", _navigation.Uri);
    }

    [Fact]
    public async Task Closing_the_active_tab_navigates_and_removes_it()
    {
        var (manager, navigator) = await StartAsync("/a", "/b");

        navigator.Close(manager.Active!);

        Assert.Equal("https://localhost/a", _navigation.Uri);
        Assert.Equal(["/a"], Paths(manager));
    }

    [Fact]
    public async Task Closing_the_others_from_another_tab_navigates_to_it()
    {
        var (manager, navigator) = await StartAsync("/a", "/b", "/c");

        navigator.Close(manager.Tabs[0], TabPageCloseScope.Others);

        Assert.Equal("https://localhost/a", _navigation.Uri);
        Assert.Equal(["/a"], Paths(manager));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tab_stays_when_the_page_blocks_the_close(bool pageRegisteredFirst)
    {
        var (manager, navigator) = await StartAsync("/a", "/b");
        if (pageRegisteredFirst)
        {
            navigator.Stop();
        }

        var pageLock = _navigation.RegisterLocationChangingHandler(context =>
        {
            context.PreventNavigation();
            return ValueTask.CompletedTask;
        });
        navigator.Start();

        navigator.Close(manager.Active!);
        Assert.Equal("https://localhost/b", _navigation.Uri);

        // 之后正常去同一个目标，不能当成那次关闭。
        pageLock.Dispose();
        _navigation.NavigateTo("/a");

        Assert.Equal(["/a", "/b"], Paths(manager));
    }

    /// <summary>Radzen 的 QueryStringThemeService 就是这样补上外观参数的。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rewriting_the_url_with_appearance_parameters_is_the_same_navigation(bool rewriterRegisteredFirst)
    {
        var (manager, navigator) = await StartAsync("/a", "/b");
        var filter = Track(manager, "filter", "");
        filter.Value = "x";
        _navigation.NavigateTo("/a");
        _navigation.NavigateTo("/c");
        if (rewriterRegisteredFirst)
        {
            navigator.Stop();
        }

        _navigation.RegisterLocationChangingHandler(context =>
        {
            if (!context.TargetLocation.Contains("theme="))
            {
                context.PreventNavigation();
                _navigation.NavigateTo(context.TargetLocation + "?theme=dark");
            }

            return ValueTask.CompletedTask;
        });
        navigator.Start();

        navigator.Close(manager.Active!);

        Assert.Equal("https://localhost/b?theme=dark", _navigation.Uri);
        Assert.Equal(["/a", "/b"], Paths(manager));
        Assert.Equal("x", Track(manager, "filter", "").Value);
    }

    [Fact]
    public async Task Stopped_navigator_no_longer_listens()
    {
        var (_, navigator) = await StartAsync("/a");
        Assert.True(_navigation.IsLocked);

        navigator.Dispose();

        Assert.False(_navigation.IsLocked);
    }

    private async Task<(TabPageManager Manager, TabPageNavigator Navigator)> StartAsync(params string[] urls)
    {
        var manager = await CreateEnabledAsync();
        var navigator = new TabPageNavigator(_navigation, manager);
        _navigation.Navigated = () => navigator.Activate(isNotFound: false);
        navigator.Start();
        foreach (var url in urls)
        {
            _navigation.NavigateTo(url);
        }

        return (manager, navigator);
    }

    /// <summary>与 Blazor Server 一样，先通知处理函数，未被阻止才改变地址。</summary>
    private sealed class FakeNavigationManager : NavigationManager
    {
        public FakeNavigationManager() => Initialize("https://localhost/", "https://localhost/");

        /// <summary>代替布局的 <c>OnParametersSet</c>。</summary>
        public Action? Navigated { get; set; }

        public bool IsLocked { get; private set; }

        public void Click(string uri) => Navigate(uri, intercepted: true);

        protected override void NavigateToCore(string uri, NavigationOptions options) => Navigate(uri, intercepted: false);

        protected override void SetNavigationLockState(bool value) => IsLocked = value;

        private void Navigate(string uri, bool intercepted)
        {
            var notification = NotifyLocationChangingAsync(uri, null, intercepted);
            Assert.True(notification.IsCompletedSuccessfully);
            if (notification.Result)
            {
                Uri = ToAbsoluteUri(uri).AbsoluteUri;
                Navigated?.Invoke();
                NotifyLocationChanged(intercepted);
            }
        }
    }
}
