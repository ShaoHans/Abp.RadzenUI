using Abp.RadzenUI.Features.TabPages;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class TabPageSnapshotTests : TabPageTestBase
{
    [Fact]
    public async Task Entering_with_another_url_discards_the_snapshot()
    {
        var manager = await CreateEnabledAsync("/products?code=A");
        Track(manager, "x", 1);
        Go(manager, "/b");
        Assert.True(Storage.Pages.ContainsKey("/products"));

        Go(manager, "/products?code=B");

        Assert.Equal(0, Track(manager, "x", 0).Value);
        Assert.False(Storage.Pages.ContainsKey("/products"));
    }

    [Fact]
    public async Task Changing_only_the_query_discards_the_old_snapshot()
    {
        var manager = await CreateEnabledAsync("/a");
        manager.Context.ClaimGrid("G", () => "1");
        Go(manager, "/b");
        Go(manager, "/a");
        Go(manager, "/a?x=1");

        Assert.False(manager.Context.HasGridSnapshot("G"));
        Assert.False(Storage.Pages.ContainsKey("/a"));
        Assert.Equal("./a?x=1", Storage.Index!.Tabs.Single(x => x.Path == "/a").Url);
    }

    [Fact]
    public async Task Reopened_tab_starts_fresh()
    {
        var manager = await CreateEnabledAsync("/a", "/b");
        Track(manager, "x", 1);
        manager.Context.NotifyGridChanged();

        Go(manager, manager.Close("/b")!);
        Assert.Empty(Storage.Pages);

        Go(manager, "/b");
        Assert.Equal(0, Track(manager, "x", 0).Value);
    }

    [Theory]
    [InlineData("/a")]
    [InlineData("/c")]
    public async Task Prevented_close_keeps_the_tab_and_its_state(string next)
    {
        var manager = await CreateEnabledAsync("/c", "/a", "/b");
        var state = Track(manager, "x", 1);

        // 到达跳转处理函数，但被页面阻止，没有 Activate。
        manager.CaptureBeforeLeaving(PathOf(manager.Close("/b")!));
        Assert.Empty(Storage.Pages);
        state.Value = 2;
        manager.Context.NotifyGridChanged();
        Assert.Equal("2", Storage.Page("/b").Fields["x"]);

        state.Value = 3;
        Go(manager, next);
        Assert.Contains("/b", Paths(manager));
        Go(manager, "/b");
        Assert.Equal(3, Track(manager, "x", 0).Value);
    }

    [Fact]
    public async Task Left_context_writes_nothing()
    {
        var manager = await CreateEnabledAsync("/a");
        var left = manager.Context;
        var grid = "1";
        left.ClaimGrid("G", () => grid);
        Go(manager, "/b");
        var calls = Storage.Calls.Count;

        grid = "2";
        left.NotifyGridChanged();
        left.SetTitle("late");
        left.DiscardGridSnapshot("G");
        left.Track("x", () => 1, _ => Assert.Fail("must not restore"));

        Assert.Equal(calls, Storage.Calls.Count);
        Assert.Equal("1", Storage.Page("/a").Grids["G"]);
        Assert.Equal("b", manager.Active!.Title);
    }

    [Fact]
    public async Task Oversized_snapshot_deletes_the_old_one()
    {
        var manager = await CreateEnabledAsync("/a");
        var state = Track(manager, "x", "small");
        manager.Context.NotifyGridChanged();
        Assert.True(Storage.Pages.ContainsKey("/a"));

        state.Value = new string('x', TabPageManager.MaxSnapshotBytes);
        Go(manager, "/b");
        Assert.False(Storage.Pages.ContainsKey("/a"));

        Go(manager, "/a");
        Assert.Equal("default", Track(manager, "x", "default").Value);
    }

    [Theory]
    [InlineData("other", Owner)]
    [InlineData(Owner, "other")]
    public async Task Owner_mismatch_clears_everything(string indexOwner, string pageOwner)
    {
        await Storage.SaveIndexAsync(new TabPageIndex { Owner = indexOwner, Tabs = [new() { Path = "/a", Url = "./a" }] });
        await Storage.SavePageAsync("/a", new TabPageSnapshot { Owner = pageOwner, Fields = { ["x"] = "1" } });

        var manager = await CreateEnabledAsync();

        Assert.Empty(manager.Tabs);
        Assert.Null(Storage.IndexJson);
        Assert.Empty(Storage.Pages);
    }

    [Fact]
    public async Task Unclaimed_or_restoring_grid_keeps_its_previous_json()
    {
        var manager = await CreateEnabledAsync("/a");
        manager.Context.ClaimGrid("restoring", () => "1");
        manager.Context.ClaimGrid("unclaimed", () => "2");
        Go(manager, "/b");
        Go(manager, "/a");

        Assert.Equal("1", manager.Context.ClaimGrid("restoring", () => null));
        Go(manager, "/b");

        Assert.Equal("1", Storage.Page("/a").Grids["restoring"]);
        Assert.Equal("2", Storage.Page("/a").Grids["unclaimed"]);
        Go(manager, "/a");
        Assert.True(manager.Context.HasGridSnapshot("restoring"));
    }

    [Fact]
    public async Task Snapshot_is_used_once_per_page_instance()
    {
        var manager = await CreateEnabledAsync("/a");
        manager.Context.ClaimGrid("G", () => "1");
        Go(manager, "/b");
        Go(manager, "/a");

        Assert.True(manager.Context.HasGridSnapshot("G"));
        Assert.False(manager.Context.IsGridClaimed("G"));
        Assert.Equal("1", manager.Context.ClaimGrid("G", () => "2"));
        Assert.True(manager.Context.IsGridClaimed("G"));

        manager.Context.NotifyGridChanged();
        Assert.False(manager.Context.HasGridSnapshot("G"));
        Assert.Null(manager.Context.ClaimGrid("G", () => "3"));

        Go(manager, "/b");
        Go(manager, "/a");
        Assert.Equal("3", manager.Context.ClaimGrid("G", () => null));
    }

    [Fact]
    public async Task Discarded_grid_snapshot_is_not_kept()
    {
        var manager = await CreateEnabledAsync("/a");
        manager.Context.ClaimGrid("G", () => "bad");
        Go(manager, "/b");
        Go(manager, "/a");

        manager.Context.DiscardGridSnapshot("G");
        Go(manager, "/b");
        Go(manager, "/a");

        Assert.False(manager.Context.HasGridSnapshot("G"));
    }

    [Fact]
    public async Task Writes_of_one_key_keep_their_order_and_failures_are_swallowed()
    {
        var manager = await CreateEnabledAsync("/a");
        var first = new TaskCompletionSource();
        var saves = 0;
        Storage.BeforeWrite = call => call == "save /a" && saves++ == 0 ? first.Task : Task.CompletedTask;
        var state = Track(manager, "x", 1);

        manager.Context.NotifyGridChanged();
        state.Value = 2;
        manager.Context.NotifyGridChanged();
        Assert.Equal(1, saves);
        // 其他键不受影响。
        manager.Context.SetTitle("title");
        Assert.Equal("title", Storage.Index!.Tabs.Single().CustomTitle);

        var clearing = manager.SetEnabledAsync(false);
        Assert.False(clearing.IsCompleted);
        first.SetException(new InvalidOperationException("disconnected"));
        await clearing;

        Assert.Equal(2, saves);
        Assert.Equal("clear", Storage.Calls[^1]);
        Assert.Empty(Storage.Pages);
    }
}
