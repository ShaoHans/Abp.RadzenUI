using Xunit;
using Abp.RadzenUI.Features.TabPages;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Abp.RadzenUI.TabPages.Tests;

public class TabPagePreferenceServiceTests
{
    private readonly FakeJsRuntime _js = new();

    private TabPagePreferenceService Create(string? cookie, bool defaultValue)
    {
        var context = new DefaultHttpContext();
        if (cookie is not null)
        {
            context.Request.Headers.Cookie = ".AbpRadzenUI.TabPages=" + cookie;
        }

        return new TabPagePreferenceService(
            new HttpContextAccessor { HttpContext = context },
            Options.Create(new AbpRadzenUIOptions { EnableTabPagesByDefault = defaultValue }),
            _js
        );
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData(null, true, true)]
    [InlineData("true", false, true)]
    [InlineData("false", true, false)]
    [InlineData("broken", true, true)]
    public void The_cookie_wins_over_the_option_default(string? cookie, bool defaultValue, bool expected)
    {
        Assert.Equal(expected, Create(cookie, defaultValue).IsEnabled);
    }

    [Fact]
    public async Task The_own_value_wins_over_the_cookie_and_is_written_to_it()
    {
        var service = Create("false", defaultValue: false);

        await service.SetEnabledAsync(true);

        Assert.True(service.IsEnabled);
        var (identifier, args) = Assert.Single(_js.Calls);
        Assert.Equal("abpRadzenCookie.set", identifier);
        Assert.Equal([".AbpRadzenUI.TabPages", "true", 3650], args);
    }
}
