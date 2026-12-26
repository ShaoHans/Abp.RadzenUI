namespace Abp.RadzenUI.Features.TabPages;

/// <summary>读写浏览器中保存的页签。</summary>
public interface ITabPageStorage
{
    /// <summary>没有内容、无法解密或所有者不符时返回 <c>null</c>。</summary>
    Task<TabPageStoredState?> LoadAsync(string owner);

    Task SaveIndexAsync(TabPageIndex index);

    Task SavePageAsync(string path, TabPageSnapshot snapshot);

    Task DeletePageAsync(string path);

    Task ClearAsync();
}
