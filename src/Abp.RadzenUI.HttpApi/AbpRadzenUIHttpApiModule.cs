using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Modularity;

namespace Abp.RadzenUI;

/// <summary>
/// 按需引用：控制器逐个手写、只路由审查过的方法。不要对 RadzenUI 应用程序集开 ConventionalControllers——
/// 其中有服务自身不做授权，只是因为从未暴露才安全。
/// </summary>
[DependsOn(typeof(AbpRadzenUIApplicationContractsModule), typeof(AbpAspNetCoreMvcModule))]
public class AbpRadzenUIHttpApiModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        PreConfigure<IMvcBuilder>(mvcBuilder =>
            mvcBuilder.AddApplicationPartIfNotExists(typeof(AbpRadzenUIHttpApiModule).Assembly)
        );
    }
}
