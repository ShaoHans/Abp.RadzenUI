using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;

namespace Abp.RadzenUI.Features.ActiveUser;

/// <summary>登记某个用户当前在线的 Blazor 连接，用户被停用时逐个通知它们强制下线。</summary>
public interface IActiveUserSessionRegistry
{
    /// <summary>登记一个连接；释放返回值即取消登记。</summary>
    IDisposable Register(Guid userId, Func<Task> onDeactivated);

    /// <summary>通知该用户所有在线连接。单个回调失败不影响其他回调。</summary>
    Task NotifyDeactivatedAsync(Guid userId);
}

public class ActiveUserSessionRegistry(ILogger<ActiveUserSessionRegistry> logger) : IActiveUserSessionRegistry, ISingletonDependency
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, Func<Task>>> _sessions = new();

    public IDisposable Register(Guid userId, Func<Task> onDeactivated)
    {
        var key = Guid.NewGuid();
        _sessions.GetOrAdd(userId, _ => new()).TryAdd(key, onDeactivated);
        return new Registration(() =>
        {
            if (_sessions.TryGetValue(userId, out var set))
            {
                set.TryRemove(key, out _);
            }
        });
    }

    public async Task NotifyDeactivatedAsync(Guid userId)
    {
        if (!_sessions.TryGetValue(userId, out var set))
        {
            return;
        }

        foreach (var callback in set.Values.ToArray())
        {
            try
            {
                await callback();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to sign out a circuit of the deactivated user {UserId}.", userId);
            }
        }
    }

    private sealed class Registration(Action onDispose) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                onDispose();
            }
        }
    }
}
