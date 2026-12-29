using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;

namespace Abp.RadzenUI.Application.Users;

/// <summary>
/// Replaces ABP's <see cref="IdentityUserAppService"/> so that a user stored without a valid email
/// (e.g. imported straight into the table) can be edited. ABP saves the user name before the email,
/// and every save validates the whole user, so the stored email is rejected before the new one is set.
/// </summary>
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IIdentityUserAppService), typeof(IdentityUserAppService))]
public class AbpRadzenUIIdentityUserAppService(
    IdentityUserManager userManager,
    IIdentityUserRepository userRepository,
    IIdentityRoleRepository roleRepository,
    IOptions<IdentityOptions> identityOptions,
    IPermissionChecker permissionChecker
) : IdentityUserAppService(userManager, userRepository, roleRepository, identityOptions, permissionChecker)
{
    [Authorize(IdentityPermissions.Users.Update)]
    public override async Task<IdentityUserDto> UpdateAsync(Guid id, IdentityUserUpdateDto input)
    {
        await IdentityOptions.SetAsync();

        var user = await UserManager.GetByIdAsync(id);
        if (string.Equals(user.Email, input.Email, StringComparison.InvariantCultureIgnoreCase))
        {
            return await base.UpdateAsync(id, input);
        }

        var concurrencyStamp = input.ConcurrencyStamp;
        user.SetConcurrencyStampIfNotNull(concurrencyStamp);
        (await UserManager.SetEmailAsync(user, input.Email)).CheckErrors();

        // Saving the email has checked the caller's stamp and given the user a new one, so the base
        // method must not check it again. Put it back afterwards: after a failed save the edit dialog
        // submits the same input again.
        input.ConcurrencyStamp = null!;
        try
        {
            return await base.UpdateAsync(id, input);
        }
        finally
        {
            input.ConcurrencyStamp = concurrencyStamp;
        }
    }
}
