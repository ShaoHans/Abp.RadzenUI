using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace Abp.RadzenUI.Features.TabPages;

/// <summary>把 <see cref="NavigationManager"/> 的跳转接到 <see cref="TabPageManager"/>。每个布局实例各有一个。</summary>
public sealed class TabPageNavigator : IDisposable
{
    private static readonly HashSet<string> ExcludedPaths = new(TabPagePath.Comparer)
    {
        "/404",
        "/forbidden",
        "/account/linked-accounts/callback",
    };

    private readonly NavigationManager _navigation;
    private readonly TabPageManager _manager;
    private string _uri;
    private IDisposable? _registration;
    private bool _leavingSeen;
    private string? _closingTo;

    public TabPageNavigator(NavigationManager navigation, TabPageManager manager)
    {
        _navigation = navigation;
        _manager = manager;
        _uri = navigation.Uri;
        _navigation.LocationChanged += OnLocationChanged;
    }

    /// <summary>按当前地址激活页签。在布局的 <c>OnParametersSet</c> 中调用，早于新页面的初始化。</summary>
    public void Activate(bool isNotFound)
    {
        var path = TabPagePath.Normalize(_navigation.Uri, _navigation.BaseUri);
        _manager.Activate(
            path,
            TabPagePath.GetPathAndQuery(_navigation.Uri, _navigation.BaseUri),
            createsTab: !isNotFound && !ExcludedPaths.Contains(path)
        );
    }

    /// <summary>开始监听跳转。只在页签栏显示期间监听，因为有处理函数时浏览器的每次跳转都要先问服务器。</summary>
    public void Start() => _registration ??= _navigation.RegisterLocationChangingHandler(OnLocationChanging);

    public void Stop()
    {
        _registration?.Dispose();
        _registration = null;
    }

    public void Close(TabPage tab) => LeaveClosed(_manager.Close(tab.Path));

    public void Close(TabPage tab, TabPageCloseScope scope) => LeaveClosed(_manager.Close(tab, scope));

    private void LeaveClosed(string? url)
    {
        if (url is null)
        {
            return;
        }

        _leavingSeen = false;
        _closingTo = TabPagePath.Normalize(url, _navigation.BaseUri);
        try
        {
            _navigation.NavigateTo(url);
        }
        finally
        {
            _closingTo = null;
        }

        // 处理函数按登记顺序同步调用。中途开启标签页时，页面的处理函数排在前面，它阻止跳转后这里收不到通知；
        // 补报一次，让管理器在下一次跳转时知道这次没有成功。
        if (!_leavingSeen)
        {
            _manager.CaptureBeforeLeaving(TabPagePath.Normalize(url, _navigation.BaseUri));
        }
    }

    public void Dispose()
    {
        _navigation.LocationChanged -= OnLocationChanged;
        Stop();
    }

    // 地址变化由 Activate 处理。布局先于页面订阅，页面在自己的处理函数里再设置地址不会被清掉。
    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (e.Location == _uri)
        {
            _manager.ReturnToCurrentUrl();
        }

        _uri = e.Location;
    }

    // 只能同步采集，等待会拖慢跳转。
    private ValueTask OnLocationChanging(LocationChangingContext context)
    {
        var path = TabPagePath.Normalize(context.TargetLocation, _navigation.BaseUri);

        // QueryStringThemeService 会阻止跳转，补上外观参数后立即重跳；仍是同一次关闭，不是被页面阻止。
        if (_leavingSeen && TabPagePath.Comparer.Equals(path, _closingTo))
        {
            return ValueTask.CompletedTask;
        }

        _leavingSeen = true;

        if (context.IsNavigationIntercepted
            && _manager.GetMenuRedirect(path, TabPagePath.GetPathAndQuery(context.TargetLocation, _navigation.BaseUri)) is { } url)
        {
            context.PreventNavigation();
            _navigation.NavigateTo(url);
            return ValueTask.CompletedTask;
        }

        _manager.CaptureBeforeLeaving(path);
        return ValueTask.CompletedTask;
    }
}
