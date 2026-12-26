using Abp.RadzenUI.Features.TabPages;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class TabPageManagerTests : TabPageTestBase
{
    [Fact]
    public async Task Same_path_opens_a_single_tab()
    {
        var manager = await CreateEnabledAsync("/orders/1", "/orders/2", "/ORDERS/1/", "/products?code=A", "/products?code=B");

        Assert.Equal(["/orders/1", "/orders/2", "/products"], Paths(manager));
        Assert.Equal("./products?code=B", manager.Active!.Url);
    }

    [Fact]
    public async Task Activate_is_idempotent()
    {
        var manager = await CreateEnabledAsync("/a");
        var (key, context, calls) = (manager.PageKey, manager.Context, Storage.Calls.Count);
        var changed = 0;
        manager.Changed += () => changed++;

        manager.Activate("/a", UrlOf("/a"), true);

        Assert.Same(key, manager.PageKey);
        Assert.Same(context, manager.Context);
        Assert.Equal(calls, Storage.Calls.Count);
        Assert.Equal(0, changed);
    }

    [Fact]
    public async Task Returning_from_a_page_with_another_layout_restores_the_state()
    {
        var manager = await CreateEnabledAsync("/a");
        Track(manager, "f", "").Value = "x";
        var key = manager.PageKey;

        // 该页面不经过 Activate，返回时是新的布局实例。
        manager.CaptureBeforeLeaving("/fullscreen");
        manager.ForgetCurrentPage();
        manager.Activate("/a", UrlOf("/a"), createsTab: true);

        Assert.NotSame(key, manager.PageKey);
        Assert.Equal("x", Track(manager, "f", "").Value);
        Assert.Equal(["/a"], Paths(manager));
    }

    [Fact]
    public async Task Page_key_and_context_change_only_with_the_path()
    {
        var manager = await CreateEnabledAsync("/a");
        var (key, context) = (manager.PageKey, manager.Context);

        Go(manager, "/a?x=1");
        Assert.Same(key, manager.PageKey);
        Assert.Same(context, manager.Context);

        Go(manager, "/b");
        Assert.NotSame(key, manager.PageKey);
        Assert.NotSame(context, manager.Context);
    }

    [Theory]
    [InlineData("/b", "/c")]
    [InlineData("/c", "/b")]
    public async Task Closing_the_active_tab_goes_right_then_left(string active, string neighbour)
    {
        var manager = await CreateEnabledAsync("/a", "/b", "/c", active);

        var target = manager.Close(active);

        Assert.Equal(UrlOf(neighbour), target);
        Assert.Contains(active, Paths(manager));

        Go(manager, target!);
        Assert.DoesNotContain(active, Paths(manager));
        Assert.Equal(neighbour, manager.Active!.Path);
        Assert.DoesNotContain(Storage.Index!.Tabs, x => x.Path == active);
    }

    [Fact]
    public async Task Closing_another_tab_does_not_navigate()
    {
        var manager = await CreateEnabledAsync("/a", "/b");

        Assert.Null(manager.Close("/a"));
        Assert.Equal(["/b"], Paths(manager));
        Assert.Equal("/b", manager.Active!.Path);
    }

    [Theory]
    [InlineData(TabPageCloseScope.Others, "/c", "/b", "/,/b", "/b")]
    [InlineData(TabPageCloseScope.Others, "/b", "/b", "/,/b", null)]
    [InlineData(TabPageCloseScope.Right, "/a", "/b", "/,/a,/b", null)]
    [InlineData(TabPageCloseScope.All, "/", "/b", "/", null)]
    [InlineData(TabPageCloseScope.Others, "/c", "/", "/", "/")]
    [InlineData(TabPageCloseScope.Right, "/c", "/a", "/,/a", "/a")]
    [InlineData(TabPageCloseScope.All, "/b", "/c", "/", "/")]
    public async Task Closing_several_tabs_keeps_the_home_and_leaves_the_active_one_last(
        TabPageCloseScope scope, string active, string clicked, string remaining, string? navigatesTo)
    {
        var manager = await CreateEnabledAsync();
        SetMenu(manager, ("/", "Home"));
        foreach (var url in new[] { "/a", "/b", "/c", active })
        {
            Go(manager, url);
        }

        var target = manager.Close(manager.Tabs.Single(x => x.Path == clicked), scope);

        Assert.Equal(navigatesTo, target is null ? null : PathOf(target));
        if (target is not null)
        {
            // 跳转成功之前当前页签仍在。
            Assert.Contains(active, Paths(manager));
            Go(manager, target);
        }

        Assert.Equal(remaining.Split(','), Paths(manager));
        Assert.NotNull(manager.Active);
    }

    [Fact]
    public async Task Close_all_needs_a_home_to_return_to()
    {
        var manager = await CreateEnabledAsync("/a", "/b");
        var tab = manager.Active!;

        Assert.False(manager.CanClose(tab, TabPageCloseScope.All));
        Assert.False(manager.CanClose(tab, TabPageCloseScope.Right));
        Assert.True(manager.CanClose(tab, TabPageCloseScope.Others));
        Assert.Null(manager.Close(tab, TabPageCloseScope.All));
        Assert.Equal(["/a", "/b"], Paths(manager));
    }

    [Fact]
    public async Task Last_tab_cannot_be_closed()
    {
        var manager = await CreateEnabledAsync("/a");

        Assert.Null(manager.Close("/a"));
        Assert.Equal(["/a"], Paths(manager));
    }

    [Fact]
    public async Task Only_the_home_and_the_last_tab_cannot_be_closed()
    {
        var manager = await CreateEnabledAsync("/a");
        Assert.False(manager.CanClose(manager.Tabs[0]));

        SetMenu(manager, ("/", "Home"));

        Assert.False(manager.CanClose(manager.Tabs[0]));
        Assert.True(manager.CanClose(manager.Tabs[1]));
    }

    [Fact]
    public async Task Login_page_clears_the_tabs_and_the_same_circuit_can_start_again()
    {
        var manager = await CreateEnabledAsync("/a", "/b");

        // LoginLayout 的做法。
        await manager.InitializeAsync(string.Empty, false, false);

        Assert.False(manager.IsEnabled);
        Assert.Empty(manager.Tabs);
        Assert.Null(Storage.Index);

        manager.Activate("/c", UrlOf("/c"), true);
        await manager.InitializeAsync(Owner, true, false);

        Assert.True(manager.IsEnabled);
        Assert.Equal(["/c"], Paths(manager));
        Assert.Equal(Owner, Storage.Index!.Owner);
    }

    [Fact]
    public async Task Login_page_reached_while_loading_still_ends_up_empty()
    {
        await CreateEnabledAsync("/a");
        var loading = new TaskCompletionSource();
        Storage.BeforeLoad = loading.Task;
        var manager = CreateManager();

        var first = manager.InitializeAsync(Owner, true, false);
        var login = manager.InitializeAsync(string.Empty, false, false);
        loading.SetResult();
        await Task.WhenAll(first, login);

        Assert.False(manager.IsEnabled);
        Assert.Empty(manager.Tabs);
        Assert.Null(Storage.Index);
    }

    [Fact]
    public async Task Home_is_leftmost_and_cannot_be_closed()
    {
        var manager = await CreateEnabledAsync("/a");
        SetMenu(manager, ("/", "Home"), ("/a", "A"));

        Assert.Equal(["/", "/a"], Paths(manager));
        Assert.True(manager.Tabs[0].IsHome);
        Assert.Null(manager.Close("/"));

        Go(manager, "/");
        Assert.Null(manager.Close("/"));
        Assert.Equal(["/", "/a"], Paths(manager));
    }

    [Fact]
    public async Task Exceeding_the_limit_evicts_the_least_recently_used()
    {
        var manager = CreateManager();
        SetMenu(manager, ("/", "Home"));
        await manager.InitializeAsync(Owner, true, false);
        for (var i = 1; i <= 19; i++)
        {
            Go(manager, $"/p{i}");
            Track(manager, "x", i);
        }

        Go(manager, "/p1");
        Assert.Equal(20, manager.Tabs.Count);
        Go(manager, "/new");

        Assert.Equal(20, manager.Tabs.Count);
        Assert.Contains("/", Paths(manager));
        Assert.Contains("/p1", Paths(manager));
        Assert.DoesNotContain("/p2", Paths(manager));
        Assert.DoesNotContain("/p2", Storage.Pages.Keys);
    }

    [Fact]
    public async Task Title_prefers_menu_then_custom_then_last_segment()
    {
        var manager = await CreateEnabledAsync("/orders/1001");
        Assert.Equal("1001", manager.Active!.Title);

        manager.Context.SetTitle("Order 1001");
        Assert.Equal("Order 1001", manager.Active.Title);

        SetMenu(manager, ("/orders/1001", "Menu"), ("/orders", "Orders"));
        Assert.Equal("Menu", manager.Active.Title);
        Assert.Equal("Order 1001", Storage.Index!.Tabs.Single().CustomTitle);

        SetMenu(manager, ("/orders", "Orders"));
        Assert.Equal("Order 1001", manager.Active.Title);
    }

    [Fact]
    public async Task Pages_without_a_tab_leave_nothing_active()
    {
        var manager = await CreateEnabledAsync("/a");

        Go(manager, "/404", createsTab: false);
        Track(manager, "x", 1);
        manager.Context.NotifyGridChanged();

        Assert.Null(manager.Active);
        Assert.NotNull(manager.Context);
        Assert.Equal(["/a"], Paths(manager));
        Assert.Empty(Storage.Pages);
    }

    [Fact]
    public async Task Menu_click_is_redirected_only_when_the_tab_has_a_query()
    {
        var manager = await CreateEnabledAsync("/products?code=A", "/orders", "/other");
        SetMenu(manager, ("/products", "Products"), ("/orders", "Orders"), ("/new", "New"));

        Assert.Equal("./products?code=A", manager.GetMenuRedirect("/products", "./products"));
        Assert.Null(manager.GetMenuRedirect("/products", "./products?code=B"));
        Assert.Null(manager.GetMenuRedirect("/orders", "./orders"));
        Assert.Null(manager.GetMenuRedirect("/new", "./new"));
    }

    [Fact]
    public async Task Menu_click_on_the_current_page_is_not_redirected()
    {
        var manager = await CreateEnabledAsync("/products?code=A");
        SetMenu(manager, ("/products", "Products"));

        Assert.Null(manager.GetMenuRedirect("/products", "./products"));
    }

    [Theory]
    [InlineData("/base/orders?status=Paid&theme=dark#x", "./orders?status=Paid")]
    [InlineData("?status=Paid", "./orders?status=Paid")]
    [InlineData("/base/orders", "./orders")]
    public async Task Page_can_change_the_url_of_its_tab(string url, string expected)
    {
        var manager = await CreateEnabledAsync("/orders?status=New");
        var filter = Track(manager, "filter", "");
        filter.Value = "x";

        manager.Context.SetUrl(url);
        Go(manager, "/other");

        Assert.Equal(expected, manager.Tabs[0].Url);
        Assert.Equal(expected, Storage.Index!.Tabs[0].Url);

        // 回到这个地址时，其余状态照常恢复。
        Go(manager, expected);
        Assert.Equal("x", Track(manager, "filter", "").Value);
    }

    [Fact]
    public async Task Changed_url_survives_rendering_the_same_address_again()
    {
        var manager = await CreateEnabledAsync("/orders");
        manager.Context.SetUrl("/orders?status=Paid");

        manager.Activate("/orders", "./orders", createsTab: true);

        Assert.Equal("./orders?status=Paid", manager.Active!.Url);
    }

    [Fact]
    public async Task Navigating_to_another_query_replaces_the_changed_url()
    {
        var manager = await CreateEnabledAsync("/orders");
        manager.Context.SetUrl("/orders?status=Paid");

        Go(manager, "/orders?status=New");
        manager.SetSuspended(true);
        manager.SetSuspended(false);

        Assert.Equal("./orders?status=New", manager.Active!.Url);
    }

    [Fact]
    public async Task Left_page_cannot_change_the_url_of_the_next_tab()
    {
        var manager = await CreateEnabledAsync("/orders");
        var left = manager.Context;
        Go(manager, "/other");

        left.SetUrl("/orders?status=Paid");

        Assert.Equal(["./orders", "./other"], manager.Tabs.Select(x => x.Url));
    }

    [Fact]
    public async Task Url_changed_while_tab_pages_are_off_is_used_when_they_are_turned_on()
    {
        var manager = CreateManager();
        await manager.InitializeAsync(Owner, enabled: false, suspended: false);
        Go(manager, "/orders");
        manager.Context.SetUrl("/orders?status=Paid");

        await manager.SetEnabledAsync(true);
        Assert.Equal("./orders?status=Paid", manager.Active!.Url);

        await manager.SetEnabledAsync(false);
        Go(manager, "/other");
        await manager.SetEnabledAsync(true);
        Assert.Equal("./other", manager.Active!.Url);
    }

    [Fact]
    public async Task Overlong_url_is_stored_as_path_only()
    {
        var manager = await CreateEnabledAsync("/a?x=" + new string('1', 600));

        Assert.Equal("./a", manager.Active!.Url);
        Assert.Equal("./a", Storage.Index!.Tabs.Single().Url);
    }

    [Fact]
    public async Task Disabled_keeps_page_key_and_context_and_touches_no_storage()
    {
        var manager = CreateManager();
        await manager.InitializeAsync(Owner, false, false);
        var (key, context) = (manager.PageKey, manager.Context);

        Go(manager, "/a");
        context.ClaimGrid("G", () => "1");
        context.NotifyGridChanged();
        Go(manager, "/b");

        Assert.Same(key, manager.PageKey);
        Assert.Same(context, manager.Context);
        Assert.False(context.IsGridClaimed("G"));
        Assert.Empty(manager.Tabs);
        Assert.Empty(Storage.Calls);
    }

    [Fact]
    public async Task Toggling_keeps_the_page_and_clears_the_storage()
    {
        var manager = CreateManager();
        SetMenu(manager, ("/", "Home"));
        await manager.InitializeAsync(Owner, false, false);
        Go(manager, "/a");
        var (key, context) = (manager.PageKey, manager.Context);

        await manager.SetEnabledAsync(true);
        Assert.Equal(["/", "/a"], Paths(manager));
        Assert.Equal("/a", manager.Active!.Path);
        Assert.Equal(2, Storage.Index!.Tabs.Count);

        await manager.SetEnabledAsync(false);
        Assert.Empty(manager.Tabs);
        Assert.Null(Storage.IndexJson);
        Assert.Same(key, manager.PageKey);
        Assert.Same(context, manager.Context);
    }

    [Fact]
    public async Task Suspending_records_nothing_and_resuming_adopts_the_current_page()
    {
        var manager = await CreateEnabledAsync("/a");
        var a = Track(manager, "x", 1);
        Go(manager, "/b");

        manager.SetSuspended(true);
        var calls = Storage.Calls.Count;
        Go(manager, "/a");
        a = Track(manager, "x", 5);
        manager.Context.NotifyGridChanged();
        Assert.Equal(5, a.Value);
        Assert.Equal(calls, Storage.Calls.Count);
        Assert.Equal(["/a", "/b"], Paths(manager));

        var (key, context) = (manager.PageKey, manager.Context);
        manager.SetSuspended(false);
        Assert.Same(key, manager.PageKey);
        Assert.Same(context, manager.Context);
        Assert.Equal("/a", manager.Active!.Path);
        Assert.Equal("5", Storage.Page("/a").Fields["x"]);
    }

    [Fact]
    public async Task Storage_is_loaded_once_per_connection()
    {
        var manager = await CreateEnabledAsync("/a");

        Go(manager, "/missing", createsTab: false);
        await manager.InitializeAsync(Owner, true, false);

        Assert.Single(Storage.Calls, "load");
        Assert.Equal(["/a"], Paths(manager));
    }

    [Fact]
    public async Task Refresh_restores_tabs_whether_activated_before_or_after_loading()
    {
        var first = await CreateEnabledAsync("/a", "/b?x=1");
        Track(first, "x", 7);
        first.Context.NotifyGridChanged();

        var activatedFirst = CreateManager();
        activatedFirst.Activate("/b", "./b?x=1", true);
        await activatedFirst.InitializeAsync(Owner, true, false);
        var activatedLater = await CreateEnabledAsync("/b?x=1");

        foreach (var manager in new[] { activatedFirst, activatedLater })
        {
            Assert.Equal(["/a", "/b"], Paths(manager));
            Assert.Equal("/b", manager.Active!.Path);
            Assert.Equal(7, Track(manager, "x", 0).Value);
        }
    }
}
