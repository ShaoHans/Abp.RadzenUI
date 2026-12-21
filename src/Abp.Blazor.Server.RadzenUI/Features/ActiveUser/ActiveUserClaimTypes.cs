namespace Abp.RadzenUI.Features.ActiveUser;

public static class ActiveUserClaimTypes
{
    /// <summary>用户是否启用，值为 "true" / "false"。作为 ABP 动态声明随缓存刷新，不依赖令牌或 Cookie 里的旧值。</summary>
    public const string IsActive = "abp_radzen_is_active";
}
