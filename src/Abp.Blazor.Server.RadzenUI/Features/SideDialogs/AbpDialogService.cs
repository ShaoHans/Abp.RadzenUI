using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Radzen;

namespace Abp.RadzenUI;

/// <summary>
/// 修复 RadzenDialog 的侧栏竞争：关闭要等 300ms 动画，动画结束时不检查期间是否又打开过，
/// 直接把侧栏藏掉。这里在动画结束后把期间最后一次打开重新发出去。
/// </summary>
public class AbpDialogService : DialogService
{
    // 动画结束信号丢失（如 JS 异常）时的兜底等待
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    private Task? _closing;
    private PendingOpen? _pending;
    private bool _forwarding;
    private bool _reopening;

    public AbpDialogService(NavigationManager? uriHelper, IJSRuntime? jsRuntime)
        : base(uriHelper, jsRuntime)
    {
        Subscribe();
    }

    public AbpDialogService(NavigationManager? uriHelper, IJSRuntime? jsRuntime, IServiceProvider? serviceProvider)
        : base(uriHelper, jsRuntime, serviceProvider)
    {
        Subscribe();
    }

    /// <summary>用户看到（或动画结束后会看到）的侧栏组件类型；没有侧栏时为 null。</summary>
    public Type? SideComponentType { get; private set; }

    /// <summary>侧栏正在播放关闭动画。</summary>
    public bool IsSideClosing => _closing is not null;

    public override void CloseSide(dynamic? result = null)
    {
        if (_forwarding)
        {
            base.CloseSide((object?)result);
            return;
        }

        _pending = null;

        // 没开着或已在关闭：RadzenDialog 不会另起需要等待的动画，直接转发
        if (SideComponentType is null || _closing is not null)
        {
            base.CloseSide((object?)result);
            return;
        }

        Task closing;
        _forwarding = true;
        try
        {
            // CloseSideAsync 会在 RadzenDialog 动画结束时完成；它内部同步调回本方法
            closing = base.CloseSideAsync((object?)result);
        }
        finally
        {
            _forwarding = false;
        }

        _closing = closing;
        _ = ReopenAfterCloseAsync(closing);
    }

    private async Task ReopenAfterCloseAsync(Task closing)
    {
        await Task.WhenAny(closing, Task.Delay(CloseTimeout));
        if (_closing != closing)
        {
            return;
        }

        _closing = null;
        if (_pending is not { } pending)
        {
            return;
        }

        _pending = null;
        _reopening = true;
        try
        {
            // 原调用方拿到的结果任务会以 null 结束，库内与业务方都不依赖侧栏结果
            _ = OpenSideAsync(pending.Options.Title, pending.ComponentType, pending.Parameters, pending.Options);
        }
        finally
        {
            _reopening = false;
        }
    }

    private void Subscribe()
    {
        OnSideOpen += OnSideOpened;
        OnSideClose += OnSideClosed;
    }

    private void OnSideOpened(Type componentType, Dictionary<string, object?> parameters, SideDialogOptions options)
    {
        SideComponentType = componentType;
        if (_closing is not null && !_reopening)
        {
            _pending = new PendingOpen(componentType, parameters, options);
        }
    }

    private void OnSideClosed(dynamic _)
    {
        SideComponentType = null;
    }

    private sealed record PendingOpen(Type ComponentType, Dictionary<string, object?> Parameters, SideDialogOptions Options);
}
