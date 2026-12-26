using Abp.RadzenUI.Features.TabPages;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class TabPageTrackTests : TabPageTestBase
{
    private enum Status
    {
        Open,
        Closed,
    }

    [Fact]
    public async Task A_title_set_by_the_page_is_truncated()
    {
        var manager = await CreateEnabledAsync("/a");

        manager.Context.SetTitle(new string('x', TabPageManager.MaxTitleLength + 1));
        Assert.Equal(new string('x', TabPageManager.MaxTitleLength), manager.Active!.Title);
        Assert.Equal(new string('x', TabPageManager.MaxTitleLength), Storage.Index!.Tabs[0].CustomTitle);

        // 不把代理项对截成两半
        manager.Context.SetTitle(new string('x', TabPageManager.MaxTitleLength - 1) + "\U0001F600");
        Assert.Equal(new string('x', TabPageManager.MaxTitleLength - 1), manager.Active.Title);
    }

    [Fact]
    public async Task Values_survive_switching_and_refreshing()
    {
        var local = new DateTime(2026, 12, 26, 8, 30, 0, DateTimeKind.Local);
        var unspecified = new DateTime(2026, 12, 1);
        var manager = await CreateEnabledAsync("/a");
        Track<Status?>(manager, "status", null).Value = Status.Closed;
        Track<Status?>(manager, "empty", null);
        Track<DateTime?>(manager, "local", null).Value = local;
        Track<DateTime?>(manager, "unspecified", null).Value = unspecified;
        Track(manager, "text", "").Value = "关键字";
        Go(manager, "/b");

        var refreshed = await CreateEnabledAsync("/a");
        Go(manager, "/a");

        foreach (var x in new[] { manager, refreshed })
        {
            Assert.Equal(Status.Closed, Track<Status?>(x, "status", null).Value);
            Assert.Null(Track<Status?>(x, "empty", Status.Open).Value);
            var restoredLocal = Track<DateTime?>(x, "local", null).Value;
            Assert.Equal(local, restoredLocal);
            Assert.Equal(DateTimeKind.Local, restoredLocal!.Value.Kind);
            var restoredUnspecified = Track<DateTime?>(x, "unspecified", null).Value;
            Assert.Equal(unspecified, restoredUnspecified);
            Assert.Equal(DateTimeKind.Unspecified, restoredUnspecified!.Value.Kind);
            Assert.Equal("关键字", Track(x, "text", "").Value);
        }
    }

    [Fact]
    public async Task Corrupted_field_is_skipped()
    {
        var manager = await CreateEnabledAsync("/a");
        Track(manager, "bad", "text");
        Track(manager, "good", 1);
        Go(manager, "/b");
        Go(manager, "/a");

        Assert.Equal(9, Track(manager, "bad", 9).Value);
        Assert.Equal(1, Track(manager, "good", 0).Value);
    }

    [Fact]
    public async Task Later_registration_replaces_the_earlier_one()
    {
        var manager = await CreateEnabledAsync("/a");
        Track(manager, "x", 1);
        Track(manager, "x", 2);
        Go(manager, "/b");

        Assert.Equal("2", Storage.Page("/a").Fields["x"]);
    }

    [Fact]
    public async Task Registered_while_disabled_is_captured_after_enabling()
    {
        var manager = CreateManager();
        await manager.InitializeAsync(Owner, false, false);
        Go(manager, "/a");
        var state = Track(manager, "x", 1);
        manager.Context.ClaimGrid("G", () => "g");
        manager.Context.SetTitle("title");

        await manager.SetEnabledAsync(true);
        Assert.Equal("title", manager.Active!.Title);
        state.Value = 2;
        Go(manager, "/b");
        Go(manager, "/a");

        Assert.Equal(2, Track(manager, "x", 0).Value);
        Assert.Equal("g", manager.Context.ClaimGrid("G", () => null));
    }

    [Fact]
    public async Task Failing_getter_does_not_block_other_fields()
    {
        var manager = await CreateEnabledAsync("/a");
        manager.Context.Track<int>("bad", () => throw new InvalidOperationException(), _ => { });
        Track(manager, "good", 1);

        Go(manager, "/b");

        Assert.Equal(["good"], Storage.Page("/a").Fields.Keys);
    }
}
