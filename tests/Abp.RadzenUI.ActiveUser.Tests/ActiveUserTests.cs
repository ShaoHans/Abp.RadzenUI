using System.Security.Claims;
using Abp.RadzenUI.Features.ActiveUser;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Volo.Abp.Domain.Entities.Events;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace Abp.RadzenUI.ActiveUser.Tests;

public class ActiveUserDynamicClaimsPrincipalContributorTests
{
    private static async Task<ClaimsPrincipal> RunAsync(params Claim[] claims)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var context = new AbpClaimsPrincipalContributorContext(principal, Mock.Of<IServiceProvider>());
        await new ActiveUserDynamicClaimsPrincipalContributor().ContributeAsync(context);
        return context.ClaimsPrincipal;
    }

    [Fact]
    public async Task Deactivated_user_becomes_unauthenticated()
    {
        var result = await RunAsync(new Claim(ActiveUserClaimTypes.IsActive, "false"));

        Assert.False(result.Identity?.IsAuthenticated ?? false);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("anything-else")]
    public async Task Active_user_is_left_alone(string value)
    {
        var result = await RunAsync(new Claim(ActiveUserClaimTypes.IsActive, value));

        Assert.True(result.Identity?.IsAuthenticated);
    }

    [Fact]
    public async Task Missing_claim_is_treated_as_active()
    {
        var result = await RunAsync(new Claim(ClaimTypes.Name, "legacy-token-user"));

        Assert.True(result.Identity?.IsAuthenticated);
    }
}

public class ActiveUserSessionRegistryTests
{
    private static ActiveUserSessionRegistry Create() => new(NullLogger<ActiveUserSessionRegistry>.Instance);

    [Fact]
    public async Task Notifies_only_sessions_of_that_user()
    {
        var registry = Create();
        var user = Guid.NewGuid();
        int mine = 0, other = 0;
        registry.Register(user, () => { mine++; return Task.CompletedTask; });
        registry.Register(user, () => { mine++; return Task.CompletedTask; });
        registry.Register(Guid.NewGuid(), () => { other++; return Task.CompletedTask; });

        await registry.NotifyDeactivatedAsync(user);

        Assert.Equal(2, mine);
        Assert.Equal(0, other);
    }

    [Fact]
    public async Task Disposed_registration_is_not_notified()
    {
        var registry = Create();
        var user = Guid.NewGuid();
        var called = 0;
        var registration = registry.Register(user, () => { called++; return Task.CompletedTask; });

        registration.Dispose();
        registration.Dispose();
        await registry.NotifyDeactivatedAsync(user);

        Assert.Equal(0, called);
    }

    [Fact]
    public async Task One_failing_session_does_not_block_the_others()
    {
        var registry = Create();
        var user = Guid.NewGuid();
        var called = 0;
        registry.Register(user, () => throw new InvalidOperationException("circuit gone"));
        registry.Register(user, () => { called++; return Task.CompletedTask; });

        await registry.NotifyDeactivatedAsync(user);

        Assert.Equal(1, called);
    }

    [Fact]
    public async Task Notifying_a_user_without_sessions_is_a_no_op()
    {
        await Create().NotifyDeactivatedAsync(Guid.NewGuid());
    }
}

public class ActiveUserDeactivatedEventHandlerTests
{
    private static IdentityUser NewUser(bool isActive)
    {
        var user = new IdentityUser(Guid.NewGuid(), "u", "u@example.com");
        user.SetIsActive(isActive);
        return user;
    }

    [Fact]
    public async Task Deactivating_a_user_notifies_their_sessions()
    {
        var registry = new Mock<IActiveUserSessionRegistry>();
        var user = NewUser(false);

        await new ActiveUserDeactivatedEventHandler(registry.Object)
            .HandleEventAsync(new EntityUpdatedEventData<IdentityUser>(user));

        registry.Verify(x => x.NotifyDeactivatedAsync(user.Id), Times.Once);
    }

    [Fact]
    public async Task Updating_an_active_user_does_nothing()
    {
        var registry = new Mock<IActiveUserSessionRegistry>();

        await new ActiveUserDeactivatedEventHandler(registry.Object)
            .HandleEventAsync(new EntityUpdatedEventData<IdentityUser>(NewUser(true)));

        registry.Verify(x => x.NotifyDeactivatedAsync(It.IsAny<Guid>()), Times.Never);
    }
}
