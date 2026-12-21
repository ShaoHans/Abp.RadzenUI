using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.Uow;

namespace Abp.RadzenUI.Features.ActiveUser;

public interface IActiveUserChecker
{
    /// <summary>读取动态声明缓存判断用户是否仍启用；读不到声明时按启用处理。</summary>
    Task<bool> IsActiveAsync(Guid userId, Guid? tenantId);
}

public class ActiveUserChecker(
    IdentityDynamicClaimsPrincipalContributorCache cache,
    IUnitOfWorkManager unitOfWorkManager
) : IActiveUserChecker, ITransientDependency
{
    public virtual async Task<bool> IsActiveAsync(Guid userId, Guid? tenantId)
    {
        // 不在请求管线里，没有现成的工作单元；缓存未命中时需要查库重建。
        using var uow = unitOfWorkManager.Begin(requiresNew: true);
        var item = await cache.GetAsync(userId, tenantId);
        await uow.CompleteAsync();

        var claim = item.Claims.FirstOrDefault(x => x.Type == ActiveUserClaimTypes.IsActive);
        return !string.Equals(claim?.Value, "false", StringComparison.OrdinalIgnoreCase);
    }
}
