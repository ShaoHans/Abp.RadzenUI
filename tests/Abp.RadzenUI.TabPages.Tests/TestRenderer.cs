using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.Logging;

#pragma warning disable BL0006 // 测试渲染器只能基于这些类型

namespace Abp.RadzenUI.TabPages.Tests;

/// <summary>真实执行组件生命周期，但不输出界面。</summary>
internal sealed class TestRenderer(IServiceProvider services, ILoggerFactory loggerFactory) : Renderer(services, loggerFactory)
{
    public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

    /// <summary>设置后，像 Blazor Server 一样等客户端确认后才触发 <c>OnAfterRender</c>。</summary>
    public bool RoundTrip { get; set; }

    public List<Exception> Exceptions { get; } = [];

    public void Mount(IComponent component) => _ = RenderRootComponentAsync(AssignRootComponentId(component));

    /// <summary>
    /// 在调度器上执行并等它安静下来。测试中的异步都是 <see cref="Task.Yield"/>，按先后排在同一个队列里，
    /// 因此让出足够多次就能等完，不依赖时间。
    /// </summary>
    public async Task RunAsync(Func<Task> action)
    {
        await Dispatcher.InvokeAsync(async () =>
        {
            await action();
            for (var i = 0; i < 200; i++)
            {
                await Task.Yield();
            }
        });

        if (Exceptions.Count > 0)
        {
            throw new AggregateException(Exceptions);
        }
    }

    protected override void HandleException(Exception exception) => Exceptions.Add(exception);

    protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => RoundTrip ? AcknowledgeAsync() : Task.CompletedTask;

    private static async Task AcknowledgeAsync() => await Task.Yield();
}
