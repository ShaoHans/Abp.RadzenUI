using System.Security.Claims;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Claims;

namespace Abp.RadzenUI.Features.ActiveUser;

/// <summary>
/// 每个请求在 <c>UseDynamicClaims</c> 里执行（须排在 ABP 的 Identity 动态声明贡献者之后，才能读到刷新后的值）。
/// 用户已停用时把身份换成未认证：Cookie 方案会被注销，令牌请求会收到 401。
/// 不会多读一次缓存：声明就在动态声明缓存里。
/// </summary>
public class ActiveUserDynamicClaimsPrincipalContributor : IAbpDynamicClaimsPrincipalContributor, ITransientDependency
{
    public virtual Task ContributeAsync(AbpClaimsPrincipalContributorContext context)
    {
        if (!IsDeactivated(context.ClaimsPrincipal))
        {
            return Task.CompletedTask;
        }

        context.ClaimsPrincipal = new ClaimsPrincipal(new ClaimsIdentity());
        return Task.CompletedTask;
    }

    public static bool IsDeactivated(ClaimsPrincipal principal)
    {
        // 没有这条声明（旧令牌、关闭了动态声明等）一律按启用处理，避免误拒。
        var value = principal.FindFirst(ActiveUserClaimTypes.IsActive)?.Value;
        return string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
    }
}
