using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Abp.RadzenUI.Features.TabPages;

/// <summary>
/// 当前页面使用标签页的入口：登记状态、设置标题、表格认领。
/// 标签页关闭时登记照常保留，这样中途开启也能保存当前页；启用时每个页面实例各有一个，离开后失效。
/// </summary>
public sealed class TabPageContext
{
    private readonly TabPageManager _manager;
    private readonly ILogger _logger;
    private readonly Dictionary<string, Func<string?>> _fields = [];
    private readonly Dictionary<string, Func<string?>> _grids = [];

    // 尚未使用的快照，每项只能取用一次。
    private readonly Dictionary<string, string> _pendingFields;
    private readonly Dictionary<string, string> _pendingGrids;
    private readonly HashSet<string> _restoredGrids = [];
    private bool _isLeft;

    internal TabPageContext(TabPageManager manager, ILogger logger, TabPageSnapshot? snapshot)
    {
        _manager = manager;
        _logger = logger;
        _pendingFields = snapshot is null ? [] : new(snapshot.Fields);
        _pendingGrids = snapshot is null ? [] : new(snapshot.Grids);
    }

    internal string? Title { get; private set; }

    internal string? Url { get; private set; }

    /// <summary>
    /// 登记需要保存的状态，在页面的 <c>OnInitialized</c> 中调用。有快照时立即写回；同名重复登记以后者为准。
    /// 不要登记密码、密钥等敏感内容。
    /// </summary>
    public void Track<T>(string name, Func<T> getter, Action<T> setter)
    {
        if (_isLeft)
        {
            return;
        }

        _fields[name] = () => JsonSerializer.Serialize(getter());

        if (!_pendingFields.Remove(name, out var json))
        {
            return;
        }

        try
        {
            setter(JsonSerializer.Deserialize<T>(json)!);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to restore the tab page field {Name}.", name);
        }
    }

    /// <summary>设置页签标题，用于不在菜单里的页面。</summary>
    public void SetTitle(string title)
    {
        // 标题进索引，过长会让索引超过 SignalR 的消息上限。不从代理项对中间截断。
        if (title.Length > TabPageManager.MaxTitleLength)
        {
            var length = TabPageManager.MaxTitleLength;
            title = title[..(char.IsHighSurrogate(title[length - 1]) ? length - 1 : length)];
        }

        if (_isLeft || Title == title)
        {
            return;
        }

        Title = title;
        _manager.ApplyContextTitle();
    }

    /// <summary>是否有尚未使用的表格快照。</summary>
    public bool HasGridSnapshot(string key) => !_isLeft && _pendingGrids.ContainsKey(key);

    public bool IsGridClaimed(string key) => _grids.ContainsKey(key);

    /// <summary>
    /// 表格认领自己的键，返回快照 JSON，没有则为 <c>null</c>。
    /// <paramref name="capture"/> 返回 <c>null</c> 表示尚未恢复完，沿用原快照。
    /// </summary>
    public string? ClaimGrid(string key, Func<string?> capture)
    {
        if (_isLeft)
        {
            return null;
        }

        _grids[key] = capture;
        if (!_pendingGrids.Remove(key, out var json))
        {
            // 同一地址重新渲染时页面可能重建，上下文不变；上一个实例的标记不能留给它。
            _restoredGrids.Remove(key);
            return null;
        }

        _restoredGrids.Add(key);
        return json;
    }

    /// <summary>
    /// 是否有表格认领了该键的快照，此时首次查询由表格负责。
    /// 只回答一次：之后在同一上下文中重建的页面要自己查询。
    /// </summary>
    internal bool TakeGridRestored(string key) => _restoredGrids.Remove(key);

    /// <summary>丢弃损坏的表格快照。</summary>
    public void DiscardGridSnapshot(string key)
    {
        if (_isLeft)
        {
            return;
        }

        _pendingGrids.Remove(key);
        _manager.DiscardGridSnapshot(key);
    }

    /// <summary>表格查询后调用，立即采集并保存当前页。</summary>
    public void NotifyGridChanged()
    {
        if (!_isLeft)
        {
            _manager.CaptureCurrent();
        }
    }

    /// <summary>
    /// 页面不经过 <c>NavigationManager</c> 改写地址栏（如 <c>history.replaceState</c>）后调用，
    /// 切回页签时回到这个地址。只使用其中的查询参数，路径不能改变。
    /// 改写时要保留 <c>history.state</c>，否则浏览器的后退会失灵。
    /// </summary>
    public void SetUrl(string url)
    {
        if (_isLeft || Url == url)
        {
            return;
        }

        Url = url;
        _manager.ApplyContextUrl();
    }

    /// <summary>又跳转了一次，地址以跳转的为准。</summary>
    internal void ClearUrl() => Url = null;

    internal void Leave() => _isLeft = true;

    /// <summary>标签页关闭时上下文跨页面复用，换页时清掉上一个页面的登记。</summary>
    internal void ClearRegistrations()
    {
        _fields.Clear();
        _grids.Clear();
        _restoredGrids.Clear();
        Title = null;
        Url = null;
        DropSnapshot();
    }

    internal void DropSnapshot()
    {
        _pendingFields.Clear();
        _pendingGrids.Clear();
    }

    /// <summary>尚未登记的字段、未渲染或未恢复完的表格沿用 <paramref name="previous"/> 中的值。</summary>
    internal TabPageSnapshot Capture(string owner, TabPageSnapshot? previous)
    {
        var snapshot = new TabPageSnapshot
        {
            Owner = owner,
            Fields = previous is null ? [] : new(previous.Fields),
            Grids = previous is null ? [] : new(previous.Grids),
        };

        CaptureInto(snapshot.Fields, _fields);
        CaptureInto(snapshot.Grids, _grids);
        return snapshot;
    }

    private void CaptureInto(Dictionary<string, string> target, IEnumerable<KeyValuePair<string, Func<string?>>> sources)
    {
        foreach (var (key, capture) in sources)
        {
            try
            {
                if (capture() is { } json)
                {
                    target[key] = json;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to capture the tab page state {Key}.", key);
            }
        }
    }
}
