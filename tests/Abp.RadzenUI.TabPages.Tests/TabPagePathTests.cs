using Abp.RadzenUI.Features.TabPages;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class TabPagePathTests
{
    [Theory]
    [InlineData("https://host/app/orders?x=1#top", "/orders")]
    [InlineData("https://host/APP/orders/", "/orders")]
    [InlineData("https://host/app", "/")]
    [InlineData("https://host/app/", "/")]
    [InlineData("", "/")]
    [InlineData("~/", "/")]
    [InlineData("~/orders/", "/orders")]
    [InlineData("/app/orders", "/orders")]
    [InlineData("/orders", "/orders")]
    [InlineData("orders/1?x=1", "/orders/1")]
    [InlineData("https://host/application", "/application")]
    [InlineData("https://other/orders?x=1", "https://other/orders")]
    [InlineData("https://host:8443/orders", "https://host:8443/orders")]
    public void Normalizes_path(string uri, string expected)
    {
        Assert.Equal(expected, TabPagePath.Normalize(uri, "https://host/app/"));
    }

    [Theory]
    [InlineData("https://host/app/orders?x=1#top", "https://host/app/orders?x=1")]
    [InlineData("https://host/app", "https://host/app/")]
    [InlineData("~/orders?x=1", "https://host/app/orders?x=1")]
    [InlineData("https://host/app/orders?theme=dark", "https://host/app/orders")]
    [InlineData("https://host/app/orders?theme=dark&x=1&wcag=true&rtl=false&themes=2", "https://host/app/orders?x=1&themes=2")]
    public void Navigable_url_resolves_back_under_the_path_base(string uri, string expected)
    {
        var url = TabPagePath.GetPathAndQuery(uri, "https://host/app/");

        Assert.StartsWith("./", url);
        Assert.Equal(expected, new Uri(new Uri("https://host/app/"), url).AbsoluteUri);
    }
}
