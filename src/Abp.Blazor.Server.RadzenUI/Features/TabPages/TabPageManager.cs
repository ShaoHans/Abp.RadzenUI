using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Abp.RadzenUI.Features.TabPages;

/// <summary>
/// 页签的打开、激活、关闭、淘汰和状态采集规则。每条连接一个实例，只在该连接的同步上下文中使用。
/// 参数中的 path 均为 <see cref="TabPagePath.Normalize"/> 的结果，pathAndQuery 均为 <see cref="TabPagePath.GetPathAndQuery"/> 的结果。
/// </summary>
public sealed class TabPageManager
{
    public const int MaxTabs = 20;
    public const int MaxUrlLength = 512;
    public const int MaxTitleLength = 50;

    /// <summary>单个快照序列化后的上限。SignalR 单条消息默认上限 32 KB，超限会断开连接。</summary>
    public const int MaxSnapshotBytes = 8 * 1024;

    private const string IndexKey = "";

    private readonly ITabPageStorage _storage;
    private readonly ILogger<TabPageManager> _logger;
    private readonly List<TabPage> _tabs = [];
    private readonly Dictionary<string, TabPageSnapshot> _snapshots = new(TabPagePath.Comparer);
    private Dictionary<string, TabPageMenuItem> _menuItems = new(TabPagePath.Comparer);

    // 每个键最后一次写入；同一键的后一次写入等前一次结束。
    private readonly Dictionary<string, Task> _writes = new(TabPagePath.Comparer);
    private Task _lastClear = Task.CompletedTask;

    private string? _owner;
    private Task _initialization = Task.CompletedTask;
    private string? _currentPath;
    private string _currentUrl = string.Empty;
    private bool _currentCreatesTab;
    private PendingClose? _pendingClose;
    private long _lastUsed;

    public TabPageManager(ITabPageStorage storage, ILogger<TabPageManager> logger)
    {
        _storage = storage;
        _logger = logger;
        Tabs = _tabs.AsReadOnly();
        Context = new TabPageContext(this, logger, null);
    }

    public IReadOnlyList<TabPage> Tabs { get; }

    /// <summary>当前页对应的页签；404 等不产生页签的页面为 <c>null</c>。</summary>
    public TabPage? Active { get; private set; }

    public TabPageContext Context { get; private set; }

    /// <summary>页面键。启用时随路径变化，使页面必定重建；切换开关不改变它。</summary>
    public object PageKey { get; private set; } = new();

    public bool IsEnabled { get; private set; }

    /// <summary>手机端暂停：不保存也不恢复，已有页签保留。</summary>
    public bool IsSuspended { get; private set; }

    public event Action? Changed;

    private bool IsRecording => IsEnabled && !IsSuspended;

    /// <summary>布局渲染页面之前调用。每条连接只从存储加载一次，布局重建后再次调用不会覆盖内存。</summary>
    public async Task InitializeAsync(string owner, bool enabled, bool suspended)
    {
        if (_owner != owner)
        {
            var ownerChanged = _owner is not null;
            _owner = owner;
            _initialization = InitializeCoreAsync(_initialization, owner, enabled, suspended, ownerChanged);
            await _initialization;
            return;
        }

        await _initialization;
        SetSuspended(suspended);
        await SetEnabledAsync(enabled);
    }

    /// <param name="itemsByPath">规范化路径 → 菜单项；含 <c>/</c> 时生成固定的首页页签。</param>
    public void SetMenu(IReadOnlyDictionary<string, TabPageMenuItem> itemsByPath)
    {
        _menuItems = new Dictionary<string, TabPageMenuItem>(itemsByPath, TabPagePath.Comparer);

        if (IsRecording)
        {
            EnsureHome();
            EvictExcess();
            SaveIndex();
        }

        foreach (var tab in _tabs)
        {
            UpdateDisplay(tab);
        }

        Changed?.Invoke();
    }

    /// <summary>按当前地址激活页签。须早于新页面的初始化；同一地址可重复调用。</summary>
    public void Activate(string path, string pathAndQuery, bool createsTab)
    {
        var isSamePage = IsCurrent(path) && createsTab == _currentCreatesTab;
        if (isSamePage && IsSameUrl(pathAndQuery, _currentUrl))
        {
            return;
        }

        _currentPath = path;
        _currentUrl = pathAndQuery;
        _currentCreatesTab = createsTab;

        if (isSamePage)
        {
            ChangeCurrentUrl();
            return;
        }

        if (!IsEnabled)
        {
            Context.ClearRegistrations();
            return;
        }

        if (_pendingClose is { } closing)
        {
            _pendingClose = null;
            Remove(closing.Tab);
        }

        EnterNewPage();
        Changed?.Invoke();
    }

    /// <summary>
    /// 布局实例新建时调用：它渲染的一定是新页面。使用其他布局的页面不调用 <see cref="Activate"/>，
    /// 从那里返回时路径看起来没有变化。
    /// </summary>
    public void ForgetCurrentPage() => _currentPath = null;

    /// <summary>
    /// 又跳转到当前地址时调用，如点当前页面自己的菜单。此时 <see cref="Activate"/> 看不出变化，
    /// 而页面通过 <see cref="TabPageContext.SetUrl"/> 设置的地址已经不再是地址栏里的。
    /// </summary>
    public void ReturnToCurrentUrl()
    {
        if (Context.Url is null)
        {
            return;
        }

        Context.ClearUrl();
        if (IsRecording && Active is { } tab)
        {
            ChangeUrl(tab, _currentUrl);
        }
    }

    /// <summary>从别的页面点击不带参数的菜单链接时，返回已有页签带参数的地址；无需改道时为 <c>null</c>。</summary>
    public string? GetMenuRedirect(string path, string pathAndQuery)
    {
        if (!IsRecording
            || IsCurrent(path)
            || !_menuItems.ContainsKey(path)
            || TabPagePath.GetQuery(pathAndQuery).Length > 0
            || Find(path) is not { } tab
            || TabPagePath.GetQuery(tab.Url).Length == 0)
        {
            return null;
        }

        return tab.Url;
    }

    /// <summary>即将跳转时调用。同一路径内的跳转不算离开。</summary>
    public void CaptureBeforeLeaving(string targetPath)
    {
        if (_pendingClose is { } closing)
        {
            if (!closing.NavigationSeen && TabPagePath.Comparer.Equals(targetPath, closing.TargetPath))
            {
                closing.NavigationSeen = true;
                return;
            }

            // 又来了一次跳转而页签仍在，说明关闭时的跳转被页面阻止或取代了，页签保留。
            _pendingClose = null;
        }

        if (!IsCurrent(targetPath))
        {
            CaptureCurrent();
        }
    }

    /// <summary>首页和最后一个页签不可关闭。</summary>
    public bool CanClose(TabPage tab) => !tab.IsHome && _tabs.Count > 1;

    /// <summary>
    /// 关闭页签。关闭当前页时返回应跳转的地址，跳转成功后才真正移除；否则返回 <c>null</c>。
    /// </summary>
    public string? Close(string path)
    {
        if (!IsRecording || Find(path) is not { } tab || !CanClose(tab))
        {
            return null;
        }

        if (tab == Active)
        {
            var index = _tabs.IndexOf(tab);
            var target = _tabs[index + 1 < _tabs.Count ? index + 1 : index - 1];
            _pendingClose = new PendingClose(tab, target.Path);
            return target.Url;
        }

        Remove(tab);
        SaveIndex();
        Changed?.Invoke();
        return null;
    }

    public bool CanClose(TabPage tab, TabPageCloseScope scope) => GetClosing(tab, scope).Count > 0;

    /// <summary>
    /// 以 <paramref name="tab"/> 为基准关闭多个页签。当前页也在其中时返回应跳转的地址，它在跳转成功后才移除，其余立即移除。
    /// </summary>
    public string? Close(TabPage tab, TabPageCloseScope scope)
    {
        var closing = GetClosing(tab, scope);
        if (!IsRecording || closing.Count == 0)
        {
            return null;
        }

        foreach (var item in closing.Where(x => x != Active))
        {
            Remove(item);
        }

        SaveIndex();
        Changed?.Invoke();

        if (Active is null || !closing.Contains(Active))
        {
            return null;
        }

        var target = scope == TabPageCloseScope.All ? Find(TabPagePath.Home)! : tab;
        _pendingClose = new PendingClose(Active, target.Path);
        return target.Url;
    }

    private List<TabPage> GetClosing(TabPage tab, TabPageCloseScope scope)
    {
        var index = _tabs.IndexOf(tab);
        if (index < 0 || (scope == TabPageCloseScope.All && !_tabs.Any(x => x.IsHome)))
        {
            return [];
        }

        return _tabs
            .Where((x, i) => !x.IsHome && scope switch
            {
                TabPageCloseScope.Others => x != tab,
                TabPageCloseScope.Right => i > index,
                _ => true,
            })
            .ToList();
    }

    /// <summary>切换开关。两个方向都清空已保存的内容，且不重建当前页。</summary>
    public async Task SetEnabledAsync(bool enabled)
    {
        if (IsEnabled == enabled)
        {
            return;
        }

        if (_owner is null)
        {
            throw new InvalidOperationException($"Call {nameof(InitializeAsync)} first.");
        }

        IsEnabled = enabled;
        ClearMemory();
        // 开启时也清空：之前可能在别的窗口关闭，本窗口仍留有旧内容。
        var clearing = ClearStorage();
        AdoptCurrentPage();
        Changed?.Invoke();
        await clearing;
    }

    public void SetSuspended(bool suspended)
    {
        if (IsSuspended == suspended)
        {
            return;
        }

        IsSuspended = suspended;
        _pendingClose = null;
        AdoptCurrentPage();
        Changed?.Invoke();
    }

    internal void CaptureCurrent()
    {
        if (!IsRecording || Active is not { } tab)
        {
            return;
        }

        var snapshot = Context.Capture(_owner!, _snapshots.GetValueOrDefault(tab.Path));
        if (snapshot.Fields.Count == 0 && snapshot.Grids.Count == 0)
        {
            return;
        }

        var size = JsonSerializer.SerializeToUtf8Bytes(snapshot).Length;
        if (size > MaxSnapshotBytes)
        {
            _logger.LogWarning("The state of tab page {Path} is {Size} bytes, over the {Limit} bytes limit, and is not saved.", tab.Path, size, MaxSnapshotBytes);
            RemoveSnapshot(tab.Path);
            return;
        }

        _snapshots[tab.Path] = snapshot;
        Write(tab.Path, () => _storage.SavePageAsync(tab.Path, snapshot));
    }

    internal void DiscardGridSnapshot(string key)
    {
        if (!IsRecording || Active is not { } tab || !_snapshots.TryGetValue(tab.Path, out var snapshot))
        {
            return;
        }

        var grids = new Dictionary<string, string>(snapshot.Grids);
        if (grids.Remove(key))
        {
            _snapshots[tab.Path] = new TabPageSnapshot { Owner = snapshot.Owner, Fields = snapshot.Fields, Grids = grids };
        }
    }

    internal void ApplyContextTitle()
    {
        if (!IsRecording || Active is not { } tab || Context.Title is not { } title || tab.CustomTitle == title)
        {
            return;
        }

        tab.CustomTitle = title;
        UpdateDisplay(tab);
        SaveIndex();
        Changed?.Invoke();
    }

    internal void ApplyContextUrl()
    {
        if (IsRecording && Active is { } tab && Context.Url is { } url)
        {
            ChangeUrl(tab, TabPagePath.WithQueryOf(tab.Path, url));
        }
    }

    private void ChangeUrl(TabPage tab, string url)
    {
        var previous = tab.Url;
        SetUrl(tab, url);
        if (tab.Url != previous)
        {
            SaveIndex();
            Changed?.Invoke();
        }
    }

    private async Task InitializeCoreAsync(Task previous, string owner, bool enabled, bool suspended, bool ownerChanged)
    {
        // 上一个所有者可能还在加载，等它结束，否则它会覆盖这一次的结果。
        await previous;
        ClearMemory();
        if (ownerChanged)
        {
            _ = ClearStorage();
        }
        else if (enabled)
        {
            await LoadAsync(owner);
        }

        IsEnabled = enabled;
        IsSuspended = suspended;

        if (enabled)
        {
            if (IsRecording)
            {
                EnsureHome();
            }

            // 页面尚未渲染，换成带快照的上下文。
            if (_currentPath is not null)
            {
                EnterNewPage();
            }
        }

        Changed?.Invoke();
    }

    private async Task LoadAsync(string owner)
    {
        TabPageStoredState? state;
        try
        {
            state = await _storage.LoadAsync(owner);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load the tab pages.");
            return;
        }

        if (state is null)
        {
            return;
        }

        if (state.Index.Owner != owner || state.Pages.Values.Any(x => x.Owner != owner))
        {
            _ = ClearStorage();
            return;
        }

        foreach (var item in state.Index.Tabs)
        {
            if (item.Path.Length == 0 || Find(item.Path) is not null)
            {
                continue;
            }

            var tab = new TabPage(item.Path, item.Url) { CustomTitle = item.CustomTitle, LastUsed = item.LastUsed };
            UpdateDisplay(tab);
            _tabs.Add(tab);
            _lastUsed = Math.Max(_lastUsed, item.LastUsed);
        }

        foreach (var (path, snapshot) in state.Pages)
        {
            if (Find(path) is not null)
            {
                _snapshots[path] = snapshot;
            }
        }
    }

    /// <summary>进入新的页面实例：更换页面键和上下文。</summary>
    private void EnterNewPage()
    {
        Context.Leave();
        OpenCurrentTab();
        PageKey = new object();
        Context = new TabPageContext(this, _logger, Active is null ? null : _snapshots.GetValueOrDefault(Active.Path));
        if (IsRecording)
        {
            SaveIndex();
        }
    }

    /// <summary>开启或结束暂停后，为正在显示的页面建立页签，不重建页面。</summary>
    private void AdoptCurrentPage()
    {
        // 正在显示的页面不能再套用旧快照。
        Context.DropSnapshot();
        if (!IsRecording)
        {
            return;
        }

        EnsureHome();
        OpenCurrentTab();
        SaveIndex();
        ApplyContextTitle();
        ApplyContextUrl();
        CaptureCurrent();
    }

    private void OpenCurrentTab()
    {
        Active = null;
        if (!IsRecording || !_currentCreatesTab || _currentPath is null)
        {
            return;
        }

        var tab = Find(_currentPath);
        if (tab is null)
        {
            tab = new TabPage(_currentPath, _currentUrl);
            UpdateDisplay(tab);
            _tabs.Add(tab);
        }
        else if (!IsSameUrl(tab.Url, _currentUrl))
        {
            RemoveSnapshot(tab.Path);
        }

        SetUrl(tab, _currentUrl);
        // 保证递增，时钟精度不足时仍能分出先后。
        tab.LastUsed = _lastUsed = Math.Max(DateTime.UtcNow.Ticks, _lastUsed + 1);
        Active = tab;
        EvictExcess();
    }

    /// <summary>同一路径内只变参数：页面不重建，旧快照作废。</summary>
    private void ChangeCurrentUrl()
    {
        _pendingClose = null;
        Context.ClearUrl();
        if (!IsRecording || Active is not { } tab)
        {
            return;
        }

        Context.DropSnapshot();
        RemoveSnapshot(tab.Path);
        SetUrl(tab, _currentUrl);
        SaveIndex();
        Changed?.Invoke();
    }

    private void EnsureHome()
    {
        var home = Find(TabPagePath.Home);
        if (!_menuItems.ContainsKey(TabPagePath.Home))
        {
            if (home is not null)
            {
                home.IsHome = false;
            }

            return;
        }

        if (home is null)
        {
            home = new TabPage(TabPagePath.Home, TabPagePath.ToUrl(TabPagePath.Home));
            UpdateDisplay(home);
        }
        else
        {
            _tabs.Remove(home);
        }

        home.IsHome = true;
        _tabs.Insert(0, home);
    }

    private void EvictExcess()
    {
        while (_tabs.Count > MaxTabs)
        {
            Remove(_tabs.Where(x => x != Active && !x.IsHome).MinBy(x => x.LastUsed)!);
        }
    }

    private void Remove(TabPage tab)
    {
        _tabs.Remove(tab);
        RemoveSnapshot(tab.Path);
    }

    private void RemoveSnapshot(string path)
    {
        // 内存与存储一致，内存里没有就不必删除。
        if (_snapshots.Remove(path))
        {
            Write(path, () => _storage.DeletePageAsync(path));
        }
    }

    private void ClearMemory()
    {
        _tabs.Clear();
        _snapshots.Clear();
        _pendingClose = null;
        Active = null;
    }

    private void UpdateDisplay(TabPage tab)
    {
        var item = _menuItems.GetValueOrDefault(tab.Path);
        tab.Icon = item?.Icon;
        tab.IconColor = item?.IconColor;
        tab.Title = item?.Title
            ?? (string.IsNullOrWhiteSpace(tab.CustomTitle) ? TabPagePath.GetLastSegment(tab.Path) : tab.CustomTitle);
    }

    private static void SetUrl(TabPage tab, string url)
    {
        tab.Url = url.Length > MaxUrlLength ? TabPagePath.ToUrl(tab.Path) : url;
    }

    private TabPage? Find(string path) => _tabs.Find(x => TabPagePath.Comparer.Equals(x.Path, path));

    private bool IsCurrent(string path) => TabPagePath.Comparer.Equals(path, _currentPath);

    /// <summary>路径已确认相同，只需比较参数。</summary>
    private static bool IsSameUrl(string left, string right) => TabPagePath.GetQuery(left) == TabPagePath.GetQuery(right);

    private void SaveIndex()
    {
        var index = new TabPageIndex
        {
            Owner = _owner!,
            Tabs = _tabs.ConvertAll(x => new TabPageIndexItem
            {
                Path = x.Path,
                Url = x.Url,
                CustomTitle = x.CustomTitle,
                LastUsed = x.LastUsed,
            }),
        };
        Write(IndexKey, () => _storage.SaveIndexAsync(index));
    }

    /// <summary>立即发起、不等待；同一键按发起顺序生效。</summary>
    private void Write(string key, Func<Task> write)
    {
        var previous = _writes.GetValueOrDefault(key, _lastClear);
        foreach (var (completed, _) in _writes.Where(x => x.Value.IsCompleted).ToList())
        {
            _writes.Remove(completed);
        }

        _writes[key] = RunAsync(previous, write);
    }

    private Task ClearStorage()
    {
        // 清空涉及所有键：等已发起的写入结束，之后的写入再等它。
        var previous = Task.WhenAll([_lastClear, .. _writes.Values]);
        _writes.Clear();
        return _lastClear = RunAsync(previous, _storage.ClearAsync);
    }

    /// <summary>不会抛出异常，因此无人等待时也没有未观察的异常。</summary>
    private async Task RunAsync(Task previous, Func<Task> write)
    {
        await previous;
        try
        {
            await write();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write the tab pages to the browser storage.");
        }
    }

    private sealed class PendingClose(TabPage tab, string targetPath)
    {
        public TabPage Tab { get; } = tab;

        public string TargetPath { get; } = targetPath;

        /// <summary>关闭引发的那次跳转是否已经到达跳转处理函数。</summary>
        public bool NavigationSeen { get; set; }
    }
}
