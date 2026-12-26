using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;

namespace Abp.RadzenUI.Features.TabPages;

/// <summary>
/// 用 <see cref="ProtectedSessionStorage"/> 把页签存在浏览器的 <c>sessionStorage</c> 中。
/// 索引和各页签分键读写，避免单条 SignalR 消息超限。连接断开时各方法静默结束。
/// </summary>
public sealed class ProtectedSessionTabPageStorage(ProtectedSessionStorage storage, IJSRuntime js) : ITabPageStorage
{
    private const string Prefix = "AbpRadzenUI.Tabs.";
    private const string IndexKey = Prefix + "Index";
    private const string PageKeyPrefix = Prefix + "Page.";

    public async Task<TabPageStoredState?> LoadAsync(string owner)
    {
        try
        {
            var index = await storage.GetAsync<TabPageIndex>(IndexKey);
            if (!index.Success)
            {
                return null;
            }

            if (index.Value?.Owner != owner)
            {
                await ClearAsync();
                return null;
            }

            var pages = new Dictionary<string, TabPageSnapshot>(TabPagePath.Comparer);
            // 并行读取，否则页签多时首屏要等很多次往返。
            var results = await Task.WhenAll(index.Value.Tabs.Select(async tab =>
                (tab.Path, Page: await storage.GetAsync<TabPageSnapshot>(PageKeyPrefix + tab.Path))));
            foreach (var (path, page) in results)
            {
                if (!page.Success)
                {
                    continue;
                }

                if (page.Value?.Owner != owner)
                {
                    await ClearAsync();
                    return null;
                }

                pages[path] = page.Value;
            }

            return new TabPageStoredState { Index = index.Value, Pages = pages };
        }
        // 密钥轮换或多实例未共享密钥时解密失败。
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            await ClearAsync();
            return null;
        }
        catch (Exception ex) when (IsDisconnected(ex))
        {
            return null;
        }
    }

    public Task SaveIndexAsync(TabPageIndex index) => IgnoreDisconnectAsync(() => storage.SetAsync(IndexKey, index));

    public Task SavePageAsync(string path, TabPageSnapshot snapshot) =>
        IgnoreDisconnectAsync(() => storage.SetAsync(PageKeyPrefix + path, snapshot));

    public Task DeletePageAsync(string path) => IgnoreDisconnectAsync(() => storage.DeleteAsync(PageKeyPrefix + path));

    // ProtectedSessionStorage 不能枚举键，按前缀清空要靠 JS。
    public async Task ClearAsync()
    {
        try
        {
            await js.InvokeVoidAsync("abpRadzenTabPages.clear", Prefix);
        }
        catch (Exception ex) when (IsDisconnected(ex))
        {
            // 浏览器已经不在，无处可清。
        }
    }

    private static async Task IgnoreDisconnectAsync(Func<ValueTask> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex) when (IsDisconnected(ex))
        {
            // 浏览器已经不在，无处可写。
        }
    }

    // 断线时，新发起的调用抛 JSDisconnectedException，进行中的调用被取消。
    private static bool IsDisconnected(Exception ex) => ex is JSDisconnectedException or OperationCanceledException;
}
