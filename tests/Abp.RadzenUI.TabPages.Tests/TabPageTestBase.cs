using Abp.RadzenUI.Features.TabPages;
using Microsoft.Extensions.Logging.Abstractions;

namespace Abp.RadzenUI.TabPages.Tests;

public abstract class TabPageTestBase
{
    protected const string Owner = "tenant:user";

    private protected InMemoryTabPageStorage Storage { get; } = new();

    protected TabPageManager CreateManager() => new(Storage, NullLogger<TabPageManager>.Instance);

    protected async Task<TabPageManager> CreateEnabledAsync(params string[] urls)
    {
        var manager = CreateManager();
        await manager.InitializeAsync(Owner, enabled: true, suspended: false);
        foreach (var url in urls)
        {
            Go(manager, url);
        }

        return manager;
    }

    /// <summary>模拟一次成功的跳转。</summary>
    protected static void Go(TabPageManager manager, string url, bool createsTab = true)
    {
        var path = PathOf(url);
        manager.CaptureBeforeLeaving(path);
        manager.Activate(path, UrlOf(url), createsTab);
    }

    protected static string PathOf(string url) => TabPagePath.Normalize(url, "https://localhost/");

    protected static string UrlOf(string url) => TabPagePath.GetPathAndQuery(url, "https://localhost/");

    protected static string[] Paths(TabPageManager manager) => manager.Tabs.Select(x => x.Path).ToArray();

    protected static void SetMenu(TabPageManager manager, params (string Path, string Title)[] items) =>
        manager.SetMenu(items.ToDictionary(x => x.Path, x => new TabPageMenuItem(x.Title)));

    /// <summary>模拟页面：登记一个字段，返回可读写的状态。</summary>
    protected static Box<T> Track<T>(TabPageManager manager, string name, T initial)
    {
        var box = new Box<T> { Value = initial };
        manager.Context.Track(name, () => box.Value, v => box.Value = v);
        return box;
    }

    protected sealed class Box<T>
    {
        public required T Value { get; set; }
    }
}
