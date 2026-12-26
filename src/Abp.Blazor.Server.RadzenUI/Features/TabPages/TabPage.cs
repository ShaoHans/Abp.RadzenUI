namespace Abp.RadzenUI.Features.TabPages;

/// <summary>一次关闭多个页签的范围，均不含首页。</summary>
public enum TabPageCloseScope
{
    /// <summary>指定页签以外的页签。</summary>
    Others,

    /// <summary>排在指定页签之后的页签。</summary>
    Right,

    /// <summary>全部页签。没有首页时不可用，因为至少要保留一个页签。</summary>
    All,
}

/// <summary>一个已打开的页签。</summary>
public sealed class TabPage
{
    internal TabPage(string path, string url)
    {
        Path = path;
        Url = url;
        Title = TabPagePath.GetLastSegment(path);
    }

    /// <summary>规范化路径，页签的唯一标识。</summary>
    public string Path { get; }

    /// <summary>最后访问的地址，含查询参数。</summary>
    public string Url { get; internal set; }

    /// <summary>显示的标题：菜单名 → 自定义标题 → 路径最后一段。</summary>
    public string Title { get; internal set; }

    /// <summary>菜单的图标，不在菜单里的页面没有。</summary>
    public string? Icon { get; internal set; }

    public string? IconColor { get; internal set; }

    /// <summary>首页固定在最左，不可关闭。</summary>
    public bool IsHome { get; internal set; }

    internal string? CustomTitle { get; set; }

    internal long LastUsed { get; set; }
}
