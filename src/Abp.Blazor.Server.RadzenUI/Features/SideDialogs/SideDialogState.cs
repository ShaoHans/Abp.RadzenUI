namespace Abp.RadzenUI;

public class SideDialogState<T>
    where T : class
{
    private T? _selected;

    public T? Selected => _selected;

    /// <summary>有详情组件在跟随选中项；侧栏里的详情被销毁后为 false。</summary>
    public bool HasListeners => OnChanged != null;

    public event Func<T?, Task>? OnChanged;

    public async Task SetSelectedAsync(T? value)
    {
        _selected = value;

        if (OnChanged != null)
        {
            await OnChanged.Invoke(value);
        }
    }

    public Task NotifyCloseAsync()
    {
        return SetSelectedAsync(null);
    }
}
