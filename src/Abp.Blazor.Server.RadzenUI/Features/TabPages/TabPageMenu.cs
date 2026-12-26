using Volo.Abp.UI.Navigation;

namespace Abp.RadzenUI.Features.TabPages;

/// <summary>从菜单取得页签标题。</summary>
public static class TabPageMenu
{
    /// <summary>规范化路径 → 菜单显示名。同一路径出现多次时取第一个。</summary>
    public static IReadOnlyDictionary<string, string> GetTitles(ApplicationMenu menu, string baseUri)
    {
        var titles = new Dictionary<string, string>(TabPagePath.Comparer);
        AddTitles(menu.Items);
        return titles;

        void AddTitles(IEnumerable<ApplicationMenuItem> items)
        {
            foreach (var item in items)
            {
                // 分组常用空地址或 "#"，它们会被解析成首页。
                if (!string.IsNullOrWhiteSpace(item.Url) && !item.Url.StartsWith('#'))
                {
                    titles.TryAdd(TabPagePath.Normalize(item.Url, baseUri), item.DisplayName);
                }

                AddTitles(item.Items);
            }
        }
    }
}
