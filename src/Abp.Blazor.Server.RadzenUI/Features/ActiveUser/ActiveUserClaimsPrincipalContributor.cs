using System.Security.Principal;
using System.Security.Claims;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;

namespace Abp.RadzenUI.Features.ActiveUser;

/// <summary>
/// 生成用户声明时写入 <see cref="ActiveUserClaimTypes.IsActive"/>。
/// ABP 动态声明缓存按「用户声明工厂」的结果填充，所以这条声明会随缓存一起被用户修改事件清掉并重建。
/// </summary>
public class ActiveUserClaimsPrincipalContributor : IAbpClaimsPrincipalContributor, ITransientDependency
{
    public virtual async Task ContributeAsync(AbpClaimsPrincipalContributorContext context)
    {
        var identity = context.ClaimsPrincipal.Identities.FirstOrDefault();
        var userId = identity?.FindUserId();
        if (identity == null || userId == null)
        {
            return;
        }

        var user = await context.GetRequiredService<IIdentityUserRepository>().FindAsync(userId.Value, includeDetails: false);
        if (user == null)
        {
            return;
        }

        identity.RemoveAll(ActiveUserClaimTypes.IsActive);
        identity.AddClaim(new Claim(ActiveUserClaimTypes.IsActive, user.IsActive ? "true" : "false"));
    }
}
