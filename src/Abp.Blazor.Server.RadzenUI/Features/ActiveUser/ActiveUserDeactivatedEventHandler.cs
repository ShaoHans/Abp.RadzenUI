using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities.Events;
using Volo.Abp.EventBus;
using Volo.Abp.Identity;

namespace Abp.RadzenUI.Features.ActiveUser;

/// <summary>
/// 用户被改成停用时，立刻通知本实例上该用户的在线连接。
/// 多实例部署时其他实例上的连接由 <c>ActiveUserWatcher</c> 的定时复查兜底。
/// </summary>
public class ActiveUserDeactivatedEventHandler(IActiveUserSessionRegistry registry)
    : ILocalEventHandler<EntityUpdatedEventData<IdentityUser>>, ITransientDependency
{
    public virtual async Task HandleEventAsync(EntityUpdatedEventData<IdentityUser> eventData)
    {
        if (!eventData.Entity.IsActive)
        {
            await registry.NotifyDeactivatedAsync(eventData.Entity.Id);
        }
    }
}
