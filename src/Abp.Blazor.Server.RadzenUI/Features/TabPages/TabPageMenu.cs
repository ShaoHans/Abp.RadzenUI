using Abp.RadzenUI.Infrastructure.Navigation;
using Volo.Abp.UI.Navigation;

namespace Abp.RadzenUI.Features.TabPages;

/// <summary>页签从菜单取得的显示内容。</summary>
public sealed record TabPageMenuItem(string Title, string? Icon = null, string? IconColor = null);

/// <summary>从菜单取得页签标题和图标。</summary>
public static class TabPageMenu
{
    /// <summary>规范化路径 → 菜单项。同一路径出现多次时取第一个。</summary>
    public static IReadOnlyDictionary<string, TabPageMenuItem> GetItems(ApplicationMenu menu, string baseUri)
    {
        var result = new Dictionary<string, TabPageMenuItem>(TabPagePath.Comparer);
        AddItems(menu.Items);
        return result;

        void AddItems(IEnumerable<ApplicationMenuItem> items)
        {
            foreach (var item in items)
            {
                // 分组常用空地址或 "#"，它们会被解析成首页。
                if (!string.IsNullOrWhiteSpace(item.Url) && !item.Url.StartsWith('#'))
                {
                    result.TryAdd(
                        TabPagePath.Normalize(item.Url, baseUri),
                        new TabPageMenuItem(item.DisplayName, item.Icon, item.GetIconColor())
                    );
                }

                AddItems(item.Items);
            }
        }
    }
}
