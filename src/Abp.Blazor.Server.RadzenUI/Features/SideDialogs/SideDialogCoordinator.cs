using Microsoft.AspNetCore.Components;
using Radzen;

namespace Abp.RadzenUI;

public sealed class SideDialogCoordinator<T>
    : IDisposable
    where T : class
{
    private readonly AbpDialogService _dialogService;
    private readonly SideDialogState<T> _dialogState;

    public SideDialogCoordinator(AbpDialogService dialogService, SideDialogState<T> dialogState)
    {
        _dialogService = dialogService;
        _dialogState = dialogState;
    }

    public async Task OpenIfClosedAsync<TComponent>(
        T value,
        string title,
        Dictionary<string, object?> parameters,
        SideDialogOptions options
    )
        where TComponent : ComponentBase
    {
        await _dialogState.SetSelectedAsync(value);

        // 侧栏是否开着以 AbpDialogService 为准；关闭动画中仍要重开，好让动画结束后显示的是最新这条。
        // 兜底：没有详情在跟随选中项，说明侧栏实际已不在（无论什么原因），也要重开，避免整页点不动
        if (_dialogService.SideComponentType == typeof(TComponent)
            && !_dialogService.IsSideClosing
            && _dialogState.HasListeners)
        {
            return;
        }

        await _dialogService.OpenSideAsync<TComponent>(title, parameters, options);
    }

    // 已不订阅事件，保留以兼容调用方的释放代码
    public void Dispose()
    {
    }
}
