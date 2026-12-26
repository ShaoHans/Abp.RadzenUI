using Microsoft.JSInterop;

// 假实现只是转发，不需要 try/catch。
#pragma warning disable BL0016

namespace Abp.RadzenUI.TabPages.Tests;

/// <summary>模拟 <c>sessionStorage</c> 和本库的几个 JS 函数。</summary>
internal sealed class FakeJsRuntime : IJSRuntime
{
    public Dictionary<string, string> Items { get; } = [];

    public List<(string Identifier, object?[] Args)> Calls { get; } = [];

    /// <summary>设置后，每次调用都抛出它。</summary>
    public Exception? Failure { get; set; }

    /// <summary>设置后，调用像真实浏览器一样异步返回。</summary>
    public bool RoundTrip { get; set; }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        Handle<TValue>(identifier, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Handle<TValue>(identifier, args);

    private async ValueTask<TValue> Complete<TValue>(TValue result)
    {
        if (RoundTrip)
        {
            await Task.Yield();
        }

        return result;
    }

    private ValueTask<TValue> Handle<TValue>(string identifier, object?[]? args)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        args ??= [];
        Calls.Add((identifier, args));
        object? result = null;
        switch (identifier)
        {
            case "sessionStorage.getItem":
                result = Items.GetValueOrDefault((string)args[0]!);
                break;
            case "sessionStorage.setItem":
                Items[(string)args[0]!] = (string)args[1]!;
                break;
            case "sessionStorage.removeItem":
                Items.Remove((string)args[0]!);
                break;
            case "abpRadzenTabPages.clear":
                foreach (var key in Items.Keys.Where(x => x.StartsWith((string)args[0]!, StringComparison.Ordinal)).ToList())
                {
                    Items.Remove(key);
                }
                break;
        }

        return Complete(result is null ? default! : (TValue)result);
    }
}
