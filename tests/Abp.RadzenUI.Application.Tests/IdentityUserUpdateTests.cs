using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Identity;
using Volo.Abp.Testing;
using Xunit;

namespace Abp.RadzenUI.Application.Tests;

public class IdentityUserUpdateTests : AbpIntegratedTest<ApplicationTestModule>
{
    private readonly IIdentityUserAppService _appService;
    private readonly IIdentityUserRepository _repository;

    public IdentityUserUpdateTests()
    {
        _appService = GetRequiredService<IIdentityUserAppService>();
        _repository = GetRequiredService<IIdentityUserRepository>();
    }

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options) =>
        options.UseAutofac();

    // Imported users are written straight to the table, so their email can be empty or malformed.
    private async Task<IdentityUserUpdateDto> InsertAndEditAsync(Guid id, string userName, string email)
    {
        await _repository.InsertAsync(new IdentityUser(id, userName, email), autoSave: true);
        var dto = await _appService.GetAsync(id);
        return new IdentityUserUpdateDto
        {
            UserName = dto.UserName,
            Email = dto.Email,
            IsActive = dto.IsActive,
            LockoutEnabled = dto.LockoutEnabled,
            ConcurrencyStamp = dto.ConcurrencyStamp,
        };
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task Can_fill_in_the_email_of_a_user_stored_without_a_valid_one(string storedEmail)
    {
        var id = Guid.NewGuid();
        var input = await InsertAndEditAsync(id, "imported", storedEmail);
        input.Email = "imported@test.com";
        input.UserName = "renamed";
        input.Password = "1q2w3E*";

        await _appService.UpdateAsync(id, input);

        var user = await _repository.GetAsync(id);
        Assert.Equal("imported@test.com", user.Email);
        Assert.Equal("IMPORTED@TEST.COM", user.NormalizedEmail);
        Assert.Equal("renamed", user.UserName);
        Assert.NotNull(user.PasswordHash);
    }

    [Fact]
    public async Task Changing_the_email_still_detects_a_concurrent_edit()
    {
        var id = Guid.NewGuid();
        var input = await InsertAndEditAsync(id, "someone", "old@test.com");
        input.Email = "new@test.com";
        input.ConcurrencyStamp = "stale";

        var ex = await Assert.ThrowsAsync<AbpIdentityResultException>(() => _appService.UpdateAsync(id, input));
        Assert.Contains(ex.IdentityResult.Errors, e => e.Code == "ConcurrencyFailure");
    }

    [Fact]
    public async Task A_failed_save_can_be_corrected_and_retried_with_the_same_input()
    {
        await InsertAndEditAsync(Guid.NewGuid(), "taken", "taken@test.com");
        var id = Guid.NewGuid();
        var input = await InsertAndEditAsync(id, "someone", "old@test.com");
        input.Email = "new@test.com";
        input.UserName = "taken";

        await Assert.ThrowsAsync<AbpIdentityResultException>(() => _appService.UpdateAsync(id, input));
        Assert.Equal("old@test.com", (await _repository.GetAsync(id)).Email);

        input.UserName = "someone";
        await _appService.UpdateAsync(id, input);

        Assert.Equal("new@test.com", (await _repository.GetAsync(id)).Email);
    }
}
