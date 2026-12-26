using Xunit;
using Abp.RadzenUI.Features.TabPages;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Abp.RadzenUI.TabPages.Tests;

public class ProtectedSessionTabPageStorageTests
{
    private const string Owner = "tenant:user";

    private readonly FakeJsRuntime _js = new();
    private readonly EphemeralDataProtectionProvider _protection = new();

    private ProtectedSessionTabPageStorage CreateStorage(IDataProtectionProvider? protection = null) =>
        new(new ProtectedSessionStorage(_js, protection ?? _protection), _js);

    private async Task SaveAsync(string pageOwner = Owner)
    {
        var storage = CreateStorage();
        await storage.SaveIndexAsync(new TabPageIndex
        {
            Owner = Owner,
            Tabs = [new() { Path = "/a", Url = "./a?x=1" }, new() { Path = "/b", Url = "./b" }],
        });
        await storage.SavePageAsync("/a", new TabPageSnapshot { Owner = pageOwner, Fields = new() { ["f"] = "1" } });
        _js.Items["other"] = "kept";
    }

    [Fact]
    public async Task Round_trips_the_index_and_the_pages()
    {
        await SaveAsync();

        var state = await CreateStorage().LoadAsync(Owner);

        Assert.Equal(["/a", "/b"], state!.Index.Tabs.Select(x => x.Path));
        Assert.Equal("./a?x=1", state.Index.Tabs[0].Url);
        Assert.Equal("/a", Assert.Single(state.Pages).Key);
        Assert.Equal("1", state.Pages["/a"].Fields["f"]);
        Assert.Contains("AbpRadzenUI.Tabs.Index", _js.Items.Keys);
        Assert.Contains("AbpRadzenUI.Tabs.Page./a", _js.Items.Keys);

        await CreateStorage().DeletePageAsync("/a");
        Assert.DoesNotContain("AbpRadzenUI.Tabs.Page./a", _js.Items.Keys);
    }

    [Fact]
    public async Task Nothing_stored_returns_null_without_clearing()
    {
        Assert.Null(await CreateStorage().LoadAsync(Owner));
        Assert.DoesNotContain(_js.Calls, x => x.Identifier == "abpRadzenTabPages.clear");
    }

    [Fact]
    public async Task A_wrong_key_clears_everything()
    {
        await SaveAsync();

        Assert.Null(await CreateStorage(new EphemeralDataProtectionProvider()).LoadAsync(Owner));
        Assert.Equal(["other"], _js.Items.Keys);
    }

    [Theory]
    [InlineData("tenant:other", Owner)]
    [InlineData(Owner, "tenant:other")]
    public async Task An_owner_mismatch_clears_everything(string loadingOwner, string pageOwner)
    {
        await SaveAsync(pageOwner);

        Assert.Null(await CreateStorage().LoadAsync(loadingOwner));
        Assert.Equal(["other"], _js.Items.Keys);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_disconnection_is_ignored(bool cancelled)
    {
        _js.Failure = cancelled ? new TaskCanceledException() : new JSDisconnectedException("gone");
        var storage = CreateStorage();

        Assert.Null(await storage.LoadAsync(Owner));
        await storage.SaveIndexAsync(new TabPageIndex());
        await storage.SavePageAsync("/a", new TabPageSnapshot());
        await storage.DeletePageAsync("/a");
        await storage.ClearAsync();
    }

    [Fact]
    public void The_interactive_server_components_register_the_protected_session_storage()
    {
        var services = new ServiceCollection();
        services.AddRazorComponents().AddInteractiveServerComponents();

        Assert.Contains(services, x => x.ServiceType == typeof(ProtectedSessionStorage));
    }
}
