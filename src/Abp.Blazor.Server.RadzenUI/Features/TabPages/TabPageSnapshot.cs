namespace Abp.RadzenUI.Features.TabPages;

/// <summary>一个页签的状态。只含 JSON；创建后不再修改，因为写入存储可能晚于下一次采集。</summary>
public sealed class TabPageSnapshot
{
    public string Owner { get; init; } = string.Empty;

    /// <summary>登记的字段：名称 → JSON。</summary>
    public Dictionary<string, string> Fields { get; init; } = [];

    /// <summary>表格快照：键 → JSON。</summary>
    public Dictionary<string, string> Grids { get; init; } = [];
}

/// <summary>页签列表。</summary>
public sealed class TabPageIndex
{
    public string Owner { get; init; } = string.Empty;

    public List<TabPageIndexItem> Tabs { get; init; } = [];
}

public sealed class TabPageIndexItem
{
    public string Path { get; init; } = string.Empty;

    public string Url { get; init; } = string.Empty;

    /// <summary>页面主动设置的标题。菜单标题随语言变化，不存储。</summary>
    public string? CustomTitle { get; init; }

    /// <summary>最后使用时间（UTC Ticks）。</summary>
    public long LastUsed { get; init; }
}

/// <summary>从存储中读出的全部内容。</summary>
public sealed class TabPageStoredState
{
    public TabPageIndex Index { get; init; } = new();

    /// <summary>路径 → 快照。没有快照的页签不在其中。</summary>
    public Dictionary<string, TabPageSnapshot> Pages { get; init; } = [];
}
