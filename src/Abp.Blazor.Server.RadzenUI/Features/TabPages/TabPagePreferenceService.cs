using Abp.RadzenUI.Infrastructure.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;

namespace Abp.RadzenUI.Features.TabPages;

/// <summary>当前连接内的标签页开关。</summary>
public sealed class TabPagePreferenceService(
    IHttpContextAccessor httpContextAccessor,
    IOptions<AbpRadzenUIOptions> options,
    IJSRuntime js
)
{
    private bool? _isEnabled;

    // HttpContext 里的 Cookie 停留在连接建立时，切换后要以本服务的值为准。
    public bool IsEnabled =>
        _isEnabled
        ?? AbpRadzenUICookieHelper.GetTabPagesCookie(httpContextAccessor.HttpContext)
        ?? options.Value.EnableTabPagesByDefault;

    /// <summary>设置用户的选择并写入 Cookie。</summary>
    public async Task SetEnabledAsync(bool enabled)
    {
        _isEnabled = enabled;

        try
        {
            await js.InvokeVoidAsync(
                "abpRadzenCookie.set",
                AbpRadzenUICookieHelper.TabPagesKey,
                enabled ? "true" : "false",
                3650
            );
        }
        catch (JSDisconnectedException)
        {
            // 浏览器已经不在，无处可写。
        }
    }
}
