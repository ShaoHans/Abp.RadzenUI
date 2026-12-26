namespace Abp.RadzenUI.Features.TabPages;

/// <summary>页签地址的规范化。</summary>
public static class TabPagePath
{
    public const string Home = "/";

    // QueryStringThemeService 会给每个地址补上这些外观参数，它们不属于页面。
    private static readonly HashSet<string> AppearanceParameters = new(StringComparer.OrdinalIgnoreCase) { "theme", "wcag", "rtl" };

    public static StringComparer Comparer { get; } = StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// 去掉 PathBase、查询参数、<c>#</c> 和尾部 <c>/</c>，得到以 <c>/</c> 开头的路径，用于识别页签。
    /// 可传绝对地址、相对地址和菜单的 <c>~/</c> 地址；站外地址返回其绝对地址，不会与站内路径相等。
    /// </summary>
    public static string Normalize(string uri, string baseUri)
    {
        if (!TryGetRelative(uri, baseUri, out var absolute, out var relative))
        {
            return absolute?.GetLeftPart(UriPartial.Path) ?? uri;
        }

        return "/" + relative.Trim('/');
    }

    /// <summary>
    /// 得到用于跳转的地址，保留查询参数，去掉 <c>#</c> 和外观参数。
    /// 结果以 <c>./</c> 开头，相对于 PathBase，因此部署在子路径下也能直接跳转。
    /// </summary>
    public static string GetPathAndQuery(string uri, string baseUri)
    {
        return TryGetRelative(uri, baseUri, out var absolute, out var relative)
            ? "./" + relative + RemoveAppearance(absolute!.Query)
            : absolute?.AbsoluteUri ?? uri;
    }

    /// <summary>把 <paramref name="url"/> 的查询参数接到路径上，去掉 <c>#</c> 和外观参数。</summary>
    internal static string WithQueryOf(string path, string url) => ToUrl(path) + RemoveAppearance(GetQuery(url.Split('#')[0]));

    internal static string ToUrl(string path) => "./" + path.TrimStart('/');

    /// <summary>不含 <c>?</c>；没有参数时为空字符串。</summary>
    internal static string GetQuery(string pathAndQuery)
    {
        var index = pathAndQuery.IndexOf('?');
        return index < 0 ? string.Empty : pathAndQuery[(index + 1)..];
    }

    internal static string GetLastSegment(string path)
    {
        var segment = path[(path.LastIndexOf('/') + 1)..];
        return segment.Length == 0 ? path : Uri.UnescapeDataString(segment);
    }

    private static string RemoveAppearance(string query)
    {
        var kept = query
            .TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(parameter => !AppearanceParameters.Contains(parameter.Split('=')[0]));
        var result = string.Join('&', kept);
        return result.Length == 0 ? string.Empty : "?" + result;
    }

    private static bool TryGetRelative(string uri, string baseUri, out Uri? absolute, out string relative)
    {
        relative = string.Empty;
        var root = new Uri(baseUri);

        if (uri.StartsWith("~/", StringComparison.Ordinal))
        {
            uri = "./" + uri[2..];
        }
        else if (uri.StartsWith('/') && !uri.StartsWith("//", StringComparison.Ordinal))
        {
            // Linux 上以 / 开头的字符串会被当成文件路径，这里直接拼出绝对地址。
            uri = root.GetLeftPart(UriPartial.Authority) + uri;
        }

        if (!Uri.TryCreate(root, uri, out absolute)
            || Uri.Compare(absolute, root, UriComponents.SchemeAndServer, UriFormat.UriEscaped, StringComparison.OrdinalIgnoreCase) != 0)
        {
            return false;
        }

        var path = absolute.AbsolutePath;
        var basePath = root.AbsolutePath[..(root.AbsolutePath.LastIndexOf('/') + 1)];
        if (path.StartsWith(basePath, StringComparison.OrdinalIgnoreCase))
        {
            relative = path[basePath.Length..];
        }
        else if (!string.Equals(path + "/", basePath, StringComparison.OrdinalIgnoreCase))
        {
            relative = path.TrimStart('/');
        }

        return true;
    }
}
