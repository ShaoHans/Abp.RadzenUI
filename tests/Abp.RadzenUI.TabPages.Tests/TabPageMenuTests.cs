using Abp.RadzenUI.Features.TabPages;
using Abp.RadzenUI.Infrastructure.Navigation;
using Volo.Abp.UI.Navigation;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class TabPageMenuTests
{
    [Fact]
    public void Items_are_collected_from_all_levels_by_normalized_path()
    {
        var menu = new ApplicationMenu("Main");
        menu.AddItem(new ApplicationMenuItem("Admin", "Administration", "#")
            .AddItem(new ApplicationMenuItem("Users", "Users", "~/Identity/Users/", icon: "group").WithIconColor("red")));
        menu.AddItem(new ApplicationMenuItem("Group", "Group"));
        menu.AddItem(new ApplicationMenuItem("Orders", "Orders", "/app/orders?status=1"));
        menu.AddItem(new ApplicationMenuItem("Closed", "Closed orders", "/app/orders?status=2"));

        var items = TabPageMenu.GetItems(menu, "https://localhost/app/");

        Assert.Equal(2, items.Count);
        Assert.Equal(new TabPageMenuItem("Users", "group", "red"), items["/identity/users"]);
        Assert.Equal(new TabPageMenuItem("Orders"), items["/orders"]);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("~/")]
    public void Home_is_recognized(string url)
    {
        var menu = new ApplicationMenu("Main");
        menu.AddItem(new ApplicationMenuItem("Home", "Home", url));

        Assert.Equal("Home", TabPageMenu.GetItems(menu, "https://localhost/")[TabPagePath.Home].Title);
    }
}
