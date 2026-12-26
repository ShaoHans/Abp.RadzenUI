using System.Text.RegularExpressions;
using Abp.RadzenUI.Components.Layout;
using Abp.RadzenUI.Features.TabPages;
using Abp.RadzenUI.Localization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Moq;
using Radzen;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class TabPageBarTests : TabPageTestBase
{
    [Fact]
    public async Task Marks_the_active_tab_and_offers_close_where_allowed()
    {
        var manager = await CreateEnabledAsync("/a", "/b?x=1");
        SetMenu(manager, ("/", "Home"), ("/a", "Page <A>"));

        var html = await RenderAsync(manager);

        Assert.Equal(["./", "./a", "./b?x=1"], Regex.Matches(html, "href=\"([^\"]*)\"").Select(x => x.Groups[1].Value));
        Assert.Equal(2, Regex.Matches(html, "<button").Count);
        Assert.Contains("title=\"Page &lt;A&gt;\"", html);
        Assert.Contains("href=\"./b?x=1\" title=\"b\" aria-current=\"page\"", html);
        Assert.Single(Regex.Matches(html, "aria-current"));
    }

    [Fact]
    public async Task Shows_the_menu_icon_only_where_there_is_one()
    {
        var manager = await CreateEnabledAsync("/a", "/b");
        manager.SetMenu(new Dictionary<string, TabPageMenuItem> { ["/a"] = new("A", "group", "red"), ["/b"] = new("B") });

        var html = await RenderAsync(manager);

        var icon = Assert.Single(Regex.Matches(html, "<i[^>]*app-tab__icon[^>]*>([^<]*)</i>"));
        Assert.Contains("red", icon.Value);
        Assert.Equal("group", icon.Groups[1].Value.Trim());
    }

    private static async Task<string> RenderAsync(TabPageManager manager)
    {
        var localizer = new Mock<IStringLocalizer<AbpRadzenUIResource>>();
        localizer.Setup(x => x[It.IsAny<string>()]).Returns((string name) => new LocalizedString(name, name));

        await using var services = new ServiceCollection()
            .AddSingleton(manager)
            .AddSingleton(localizer.Object)
            .AddSingleton(Mock.Of<IJSRuntime>())
            .AddSingleton<ContextMenuService>()
            .AddSingleton<NavigationManager, FakeNavigationManager>()
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<TabPageBar>()).ToHtmlString());
    }

    private sealed class FakeNavigationManager : NavigationManager
    {
        public FakeNavigationManager() => Initialize("https://localhost/", "https://localhost/");
    }
}
