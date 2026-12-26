using Abp.RadzenUI.Features.TabPages;
using Volo.Abp.UI.Navigation;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class TabPageMenuTests
{
    [Fact]
    public void Titles_are_collected_from_all_levels_by_normalized_path()
    {
        var menu = new ApplicationMenu("Main");
        menu.AddItem(new ApplicationMenuItem("Admin", "Administration", "#")
            .AddItem(new ApplicationMenuItem("Users", "Users", "~/Identity/Users/")));
        menu.AddItem(new ApplicationMenuItem("Group", "Group"));
        menu.AddItem(new ApplicationMenuItem("Orders", "Orders", "/app/orders?status=1"));
        menu.AddItem(new ApplicationMenuItem("Closed", "Closed orders", "/app/orders?status=2"));

        var titles = TabPageMenu.GetTitles(menu, "https://localhost/app/");

        Assert.Equal(2, titles.Count);
        Assert.Equal("Users", titles["/identity/users"]);
        Assert.Equal("Orders", titles["/orders"]);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("~/")]
    public void Home_is_recognized(string url)
    {
        var menu = new ApplicationMenu("Main");
        menu.AddItem(new ApplicationMenuItem("Home", "Home", url));

        Assert.Equal("Home", TabPageMenu.GetTitles(menu, "https://localhost/")[TabPagePath.Home]);
    }
}
