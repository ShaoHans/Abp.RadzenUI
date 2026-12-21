namespace Abp.RadzenUI.Features.ActiveUser;

public class AbpRadzenUIActiveUserOptions
{
    /// <summary>
    /// 已打开的页面每隔多久复查一次用户是否仍启用（兜底多实例部署收不到本机事件的情况）。
    /// 设为 <see cref="TimeSpan.Zero"/> 关闭定时复查，只依赖停用时的即时通知。
    /// </summary>
    public TimeSpan RecheckInterval { get; set; } = TimeSpan.FromMinutes(1);
}
