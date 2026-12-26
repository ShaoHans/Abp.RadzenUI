using System.Text.Json;
using Abp.RadzenUI.Features.TabPages;

namespace Abp.RadzenUI.TabPages.Tests;

/// <summary>与浏览器存储一样只保存 JSON，可跨管理器复用以模拟刷新。</summary>
internal sealed class InMemoryTabPageStorage : ITabPageStorage
{
    public string? IndexJson { get; set; }

    public Dictionary<string, string> Pages { get; } = [];

    public List<string> Calls { get; } = [];

    /// <summary>设置后，每次写入都先等待它返回的任务。</summary>
    public Func<string, Task>? BeforeWrite { get; set; }

    /// <summary>设置后，加载先等待它。</summary>
    public Task? BeforeLoad { get; set; }

    public TabPageIndex? Index => IndexJson is null ? null : JsonSerializer.Deserialize<TabPageIndex>(IndexJson);

    public TabPageSnapshot Page(string path) => JsonSerializer.Deserialize<TabPageSnapshot>(Pages[path])!;

    public async Task<TabPageStoredState?> LoadAsync(string owner)
    {
        Calls.Add("load");
        if (BeforeLoad is not null)
        {
            await BeforeLoad;
        }

        return Index is not { } index
            ? null
            : new TabPageStoredState { Index = index, Pages = Pages.Keys.ToDictionary(x => x, Page) };
    }

    public Task SaveIndexAsync(TabPageIndex index) => WriteAsync("index", () => IndexJson = JsonSerializer.Serialize(index));

    public Task SavePageAsync(string path, TabPageSnapshot snapshot) =>
        WriteAsync("save " + path, () => Pages[path] = JsonSerializer.Serialize(snapshot));

    public Task DeletePageAsync(string path) => WriteAsync("delete " + path, () => Pages.Remove(path));

    public Task ClearAsync() => WriteAsync("clear", () =>
    {
        IndexJson = null;
        Pages.Clear();
    });

    private async Task WriteAsync(string call, Action write)
    {
        Calls.Add(call);
        if (BeforeWrite is not null)
        {
            await BeforeWrite(call);
        }

        write();
    }
}
