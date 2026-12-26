<h1 align="center">Abp RadzenUI</h1>

<div align="center">

Abp RadzenUI 是一个基于 [ABP](https://github.com/abpframework/abp) 框架、使用 [Radzen Blazor](https://github.com/radzenhq/radzen-blazor) 组件库构建的 Blazor Server UI 主题。

![build](https://github.com/ShaoHans/Abp.RadzenUI/actions/workflows/publish-nuget.yml/badge.svg)
[![AbpRadzen.Blazor.Server.UI](https://img.shields.io/nuget/v/AbpRadzen.Blazor.Server.UI.svg?color=red)](https://www.nuget.org/packages/AbpRadzen.Blazor.Server.UI/)
[![AbpRadzen.Blazor.Server.UI](https://img.shields.io/nuget/dt/AbpRadzen.Blazor.Server.UI.svg?color=yellow)](https://www.nuget.org/packages/AbpRadzen.Blazor.Server.UI/)
[![Abp.RadzenUI](https://img.shields.io/badge/License-MIT-blue)](https://github.com/shaohans/Abp.RadzenUI/blob/master/LICENSE)

</div>

[English](README.md) | 简体中文

## 目录

- [在线体验](#-在线体验)
- [快速开始](#-快速开始)
- [使用 dotnet new 模板快速接入](#使用-dotnet-new-模板快速接入)
- [使用关联账户模块](#-使用关联账户模块)
- [使用数据字典模块](#-使用数据字典模块)
- [使用消息模块](#-使用消息模块)
- [使用全局搜索 / 命令面板（Ctrl+K）](#-使用全局搜索--命令面板ctrlk)
- [使用标签页](#-使用标签页)
- [列表页布局](#-列表页布局)
- [使用数据导出（Excel）](#-使用数据导出excel)
- [界面预览](#-界面预览)

## ❤️ 在线体验
[http://111.230.87.81:20103/](http://111.230.87.81:20103/)

用户名:  **test**

密码:  **1q2w#E***

## 🌱 快速开始

### 已发布的 NuGet 包

- `AbpRadzen.Blazor.Server.UI`：完整的 Blazor Server UI 主题包，包含内置页面、菜单、本地化和宿主集成能力。
- `AbpRadzen.LinkAccounts`：独立的关联账户应用层包。
- `AbpRadzen.HttpApi`：按需引用的内置模块 HTTP 接口包（目前只有当前用户消息，路由 `api/abp-radzen/messages`），在宿主 Web 模块上加 `[DependsOn(typeof(AbpRadzenUIHttpApiModule))]` 即可。
- `AbpRadzen.EntityFrameworkCore`：统一的 EF Core 包，内置数据字典和消息模块的实体映射。
- `AbpRadzen.Application.Contracts`、`AbpRadzen.Application`、`AbpRadzen.Domain`、`AbpRadzen.Domain.Shared`：用于自定义组合的分层基础包。

### 使用 dotnet new 模板快速接入

仓库内置了一个 `dotnet new` item template，可以为已有 ABP Blazor Server Web 项目生成常用接入文件，包括 RadzenUI 配置扩展、菜单贡献器、最小首页和接入清单。

在本仓库根目录安装模板：

```shell
dotnet new install .\templates\AbpRadzenUI.Integration
```

进入你的 Blazor Server Web 项目目录，例如 `src\MyCompany.MyProject.Blazor`，执行：

```shell
dotnet new abp-radzenui-integration -n MyProject --rootNamespace MyCompany.MyProject.Blazor --title "My Project"
```

如果要启用 Radzen 高级主题：

```shell
dotnet new abp-radzenui-integration -n MyProject --rootNamespace MyCompany.MyProject.Blazor --title "My Project" --premiumTheme true
```

参数说明：

- `-n`：用于生成 C# 类型名的项目短名，建议不要包含点号。
- `--rootNamespace`：目标 Blazor Server Web 项目的真实根命名空间。
- `--title`：标题栏和登录页显示的系统名称。
- `--premiumTheme`：是否启用 Radzen 高级主题。

模板会生成：

- `RadzenUI/<ProjectName>RadzenUIIntegrationExtensions.cs`
- `Menus/<ProjectName>Menus.cs`
- `Menus/<ProjectName>MenuContributor.cs`
- `Components/Pages/Home.razor`
- `RadzenUI/RADZENUI-INTEGRATION.md`

生成文件后，还需要按清单完成几处手工接入：

```shell
dotnet add package AbpRadzen.Blazor.Server.UI
```

在 Web Module 的 `[DependsOn]` 中加入：

```csharp
typeof(AbpRadzenUIModule)
```

在 `ConfigureServices` 中调用生成的扩展方法：

```csharp
context.Services.AddRadzenUIIntegration<Home, MyProjectResource, MyProjectMenuContributor>();
```

最后在 `OnApplicationInitialization` 管线末尾调用：

```csharp
app.UseRadzenUI();
```

更完整的说明见 [docs/getting-started-template.md](docs/getting-started-template.md)。

### 集成步骤

#### 1. 使用 ABP CLI 创建一个新的 Blazor Server 应用，例如项目名称为 CRM
```shell
abp new CRM -u blazor-server -dbms PostgreSQL -m none --theme leptonx-lite -csf
```

#### 2. 在 `CRM.Blazor` 项目中安装 `AbpRadzen.Blazor.Server.UI` 包
```shell
dotnet add package AbpRadzen.Blazor.Server.UI
```

#### 3. 移除 `CRM.Blazor` 项目中与 `leptonx-lite` 主题相关的 NuGet 包和代码
主要包括清理 `CRMBlazorModule` 类中的相关配置，并删除 `Pages` 目录中默认生成的 Razor 页面文件。

#### 4. 配置 Abp RadzenUI
在 `ConfigService` 方法中添加 `ConfigureAbpRadzenUI`：
```csharp
private void ConfigureAbpRadzenUI()
{
    // Configure AbpRadzenUI
    Configure<AbpRadzenUIOptions>(options =>
    {
        // 这句代码非常重要。它会将当前 Blazor Web 项目中的 Razor 页面组件
        // 注册到 AbpRadzenUI 的 Router 中，从而使这些页面可以被正常访问。
        options.RouterAdditionalAssemblies = [typeof(Home).Assembly];

        // 其他可选配置
        //options.TitleBar = new TitleBarSettings
        //{
        //    ShowLanguageMenu = false, // 是否显示多语言菜单
        //    Title = "CRM", // 标题栏名称，通常为系统名称
        //    ShowBreadcrumb = true, // 是否在标题栏显示面包屑导航（默认值：true）
        //};
        //options.LoginPage = new LoginPageSettings
        //{
        //    LogoPath = "xxx/xx.png" // 登录页 Logo 图片路径
        //};
        //options.Theme = new ThemeSettings
        //{
        //    Default = "material",
        //    EnablePremiumTheme = true,
        //};

        // 配置第三方登录服务商图标
        options.ExternalLogin.Providers.Add(new ExternalLoginProvider("AzureOpenId", "images/microsoft-logo.svg"));
    });

    // 多租户配置，这会影响登录页是否显示租户切换信息
    Configure<AbpMultiTenancyOptions>(options =>
    {
        options.IsEnabled = MultiTenancyConsts.IsEnabled;
    });

    // Configure AbpLocalizationOptions
    Configure<AbpLocalizationOptions>(options =>
    {
        // 配置多语言资源。你的资源类型需要继承 AbpRadzenUIResource，
        // 以便复用当前 UI 包内置的本地化文本。
        var crmResource = options.Resources.Get<CRMResource>();
        crmResource.AddBaseTypes(typeof(AbpRadzenUIResource));

        // 自定义语言列表
        options.Languages.Clear();
        options.Languages.Add(new LanguageInfo("en", "en", "English"));
        options.Languages.Add(new LanguageInfo("fr", "fr", "Français"));
        options.Languages.Add(new LanguageInfo("zh-Hans", "zh-Hans", "简体中文"));
    });

    // 配置侧边栏菜单
    Configure<AbpNavigationOptions>(options =>
    {
        options.MenuContributors.Add(new CRMMenuContributor());
    });
}
```

最后在 `OnApplicationInitialization` 方法末尾加入以下代码，以启用 RadzenUI：
```csharp
app.UseRadzenUI();
```

更多配置方式可以参考本项目示例中的 [CRMBlazorWebModule](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/samples/CRM.Blazor.Web/CRMBlazorWebModule.cs)。

#### 5. 配置侧边栏菜单
当你新增 Razor 页面组件后，需要在 [CRMMenuContributor](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/samples/CRM.Blazor.Web/Menus/CRMMenuContributor.cs) 中完成菜单配置，这样页面才会显示在左侧导航菜单中。

#### 6. 配置第三方登录
如果你希望集成第三方登录，例如 Azure AD，整体配置并不复杂。只需先在配置文件中加入以下内容，再在 Web 项目的 Module 中完成认证注册，即可启用第三方登录能力。你也可以在 sample 示例中查看完整用法。
```json
"AzureAd": {
  "Instance": "https://login.microsoftonline.com/",
  "TenantId": "<your-tenant-id>",
  "ClientId": "<your-client-id>",
  "ClientSecret": "<your-client-secret>",
  "CallbackPath": "/signin-azuread-oidc"
}
```

```csharp
private void ConfigureOidcAuthentication(
    ServiceConfigurationContext context,
    IConfiguration configuration
)
{
    if (configuration.GetSection("AzureAd").Exists())
    {
        context
            .Services.AddAuthentication()
            .AddOpenIdConnect(
                "AzureOpenId",
                "Azure Active Directory",
                options =>
                {
                    options.Authority =
                        $"{configuration["AzureAd:Instance"]}{configuration["AzureAd:TenantId"]}/v2.0/";
                    options.ClientId = configuration["AzureAd:ClientId"];
                    options.ClientSecret = configuration["AzureAd:ClientSecret"];
                    options.ResponseType = OpenIdConnectResponseType.Code;
                    options.CallbackPath = configuration["AzureAd:CallbackPath"];
                    options.RequireHttpsMetadata = false;
                    options.SaveTokens = true;
                    options.GetClaimsFromUserInfoEndpoint = true;
                    options.SignInScheme = IdentityConstants.ExternalScheme;

                    options.Scope.Add("email");
                }
            );
    }
}
```

#### 7. 配置参数设置页面
在系统开发过程中，我们经常需要维护一些系统级或业务级参数，例如邮件服务、短信服务等。ABP 框架提供了 [Settings](https://abp.io/docs/latest/framework/infrastructure/settings?_redirected=B8ABF606AA1BDF5C629883DF1061649A) 机制，用于便捷地保存和读取这些配置。在此基础上，本 UI 组件进一步提供了统一的设置页承载能力。按照下面的步骤操作后，你自定义的配置组件会自动以 Tab 的形式出现在设置页面中：

##### （1）创建参数配置服务，例如：[AccountSettingsAppService](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/src/Abp.RadzenUI.Application/AccountSettingsAppService.cs)
##### （2）创建参数配置 Blazor 组件，例如：[AccountSettingComponent](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/src/Abp.Blazor.Server.RadzenUI/Components/Pages/Setting/AccountSettingComponent.razor)
##### （3）定义参数配置 Contributor，实现接口 `ISettingComponentContributor`。该 Contributor 负责注册你的配置组件，例如：[AccountPageContributor](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/src/Abp.Blazor.Server.RadzenUI/Features/Settings/AccountPageContributor.cs)
##### （4）最后将 Contributor 添加到 Module 配置中
```chsarp
Configure<SettingManagementComponentOptions>(options =>
{
    options.Contributors.Add(new EmailingPageContributor());
    options.Contributors.Add(new TimeZonePageContributor());
    options.Contributors.Add(new AccountPageContributor());
});
```

#### 8. 第一次运行示例程序前，请不要忘记执行数据库迁移

## 🔗 使用关联账户模块

Linked Accounts 功能现在已经内置在完整 UI 包中，同时也可以作为独立的应用层类库单独集成。

### 功能说明

- 在当前已登录会话下发起关联另一个本地或跨租户账号。
- 在直接关联和间接可达的关联账号之间切换，无需手动退出登录。
- 维护可回退的会话栈，允许用户返回上一个账号。
- 复用 ABP 内置的 `IdentityLinkUser` 和 `IdentityLinkUserManager`，不额外引入自定义关联表。

### 通过完整 UI 包使用

如果你安装的是 `AbpRadzen.Blazor.Server.UI`，那么关联账户页面、本地化文案、控制器和菜单入口都已经集成在主题模块中，不需要额外安装其他包。

内置管理页路由为 `/account/linked-accounts`。

### 作为独立包单独集成

如果你只希望在自己的模块中复用关联和切换服务，可以安装下面这个独立包：

```shell
dotnet add package AbpRadzen.LinkAccounts
```

然后在你的应用模块中添加模块依赖：

```csharp
[DependsOn(typeof(AbpRadzenUILinkAccountsModule))]
public class MyApplicationModule : AbpModule
{
}
```

独立包会自动注册以下服务：

- `ILinkedAccountAppService`
- `ILinkedAccountFlowStateStore`

### 认证流程说明

- 第一次建立关联时，目标账号仍然需要完成一次真实登录。
- 建链成功后，后续切换依赖已建立的关联关系和短时有效的 flow token 来重新签发认证票据。
- Flow token 和关联会话状态会存放在分布式缓存中，并统一使用 host 作用域共享，以保证跨租户切换可以正常完成。

## 🧱 数据字典与消息模块共用的 EF Core 集成说明

数据字典模块和消息模块现在共用同一个独立 EF Core 包，也共用同一个 DbContext 配置入口。

### 安装包

如果你使用的是完整 UI 包，则不需要额外安装：

```shell
dotnet add package AbpRadzen.Blazor.Server.UI
```

如果你只需要这两个内置模块的实体定义和 EF Core 映射能力，请安装统一的包：

```shell
dotnet add package AbpRadzen.EntityFrameworkCore
```

### 注册 DbContext

完整 UI 包已经依赖 `AbpRadzen.EntityFrameworkCore`，并自动接入统一的 EF 模块。如果你仅在自己的项目中集成 EF Core 包，则需要在业务 DbContext 中补充所需的 `DbSet`，并调用 `ConfigureAbpRadzenUI()`。

```csharp
public class MyProjectDbContext : AbpDbContext<MyProjectDbContext>
{
    public DbSet<DataDictionaryType> DataDictionaryTypes { get; set; }

    public DbSet<DataDictionaryItem> DataDictionaryItems { get; set; }

    public DbSet<UserMessage> UserMessages { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ConfigureAbpRadzenUI();
    }
}
```

## 📚 使用数据字典模块

数据字典模块已集成在 UI 包中，提供开箱即用的字典类型与字典项管理页面。

### 模块说明

#### 1. 菜单和多语言
数据字典页面的路由为 `/data-dictionary`。使用完整 UI 包时，菜单贡献者与多语言资源均已配置完成；如果你是在自己的应用模块中按需组合使用，请确保本地化资源继承自 `AbpRadzenUIResource`。

#### 2. 执行数据库变更
数据字典模块会创建以下两张表：

- `DataDictionaryTypes`
- `DataDictionaryItems`

接入模块后，按照常规流程创建并执行 EF Core Migration 即可。

#### 3. 使用说明

- 字典项通过 `DataDictionaryTypeId` 与字典类型关联，但 EF Core 映射不会创建数据库级外键。
- 删除字典类型时，应用服务会同步删除其下的字典项。
- 内置页面采用主从 DataGrid 布局，选中字典类型后，右侧字典项列表会自动刷新。

## ✉️ 使用消息模块

消息模块已经集成在完整 UI 包中，提供开箱即用的站内消息能力，包括 Header 未读角标、右侧消息侧栏、消息中心列表页，以及富文本消息详情展示。

### 模块说明

#### 1. 内置界面能力

- 内置消息中心页面路由为 `/messages`。
- Header 内置未读角标和右侧消息侧栏，便于快速查看最新消息。
- 用户可以将单条消息标记为已读，也可以将当前消息全部标记为已读，并可从侧栏或列表页进入详情。
- 消息中心页面支持按标题、已读状态和消息类型筛选。
- 消息详情支持按 HTML 富文本渲染内容。

#### 2. 执行数据库变更
消息模块会创建 `UserMessages` 表以及围绕租户、用户、已读状态、消息类型和创建时间的相关索引。接入模块后，按照常规流程创建并执行 EF Core Migration 即可。

#### 3. 使用说明

- 消息按当前租户和当前登录用户隔离。
- 打开消息详情时会自动将消息标记为已读。
- `MessageType` 采用字符串而不是枚举建模，便于业务系统在不修改共享模块的前提下扩展消息类型。
- 消息类型下拉由可 override 的查询服务提供，接入方可以按需替换可选项来源。

## 🔍 使用全局搜索 / 命令面板（Ctrl+K）

完整 UI 包内置了全局搜索 / 命令面板。在应用内任意位置按 **Ctrl+K**（macOS 为 **⌘+K**），或点击 Header 上的搜索图标，即可打开一个 Spotlight 风格的对话框，无需鼠标即可在应用内快速跳转。

### 内置行为

- 应用内任意位置按 Ctrl/⌘+K 打开；Header 上也有一个搜索按钮作为可发现入口。
- 面板以 **tab** 组织——每个搜索来源是一个 tab，任一时刻只执行当前 tab 的来源查询，既没有多余查询，也没有并发争用。
- 内置的 **页面** tab 搜索导航菜单。它复用了已按权限过滤的主菜单，因此结果会自动限定为当前用户有权访问的页面。
- 键盘优先：`↑`/`↓` 移动，`Enter` 打开，`Esc` 关闭。

### 扩展你自己的搜索来源

面板通过 `ICommandPaletteContributor` 扩展点开放扩展。每个贡献器会成为一个新的 tab，面板 UI 无需任何改动，非常适合做实体搜索（产品、客户、订单……）。

##### （1）实现一个贡献器

`GroupKey` 是稳定标识（相同 key 的贡献器会归并到同一个 tab），`GroupDisplayName` 是贡献器自行本地化的 tab 标题，`GroupIcon` 是可选的 tab 图标。无匹配或用户无权限时返回空列表即可。

```csharp
public class ProductCommandPaletteContributor(
    IProductAppService productAppService,
    IAuthorizationService authorizationService,
    IStringLocalizer<CRMResource> l)
    : ICommandPaletteContributor, ITransientDependency
{
    public string GroupKey => "CommandPalette:Group.Products";
    public string GroupDisplayName => l["CommandPalette:Group.Products"];
    public string? GroupIcon => "inventory_2";
    public int Order => 10;

    public async Task<IReadOnlyList<CommandPaletteItem>> SearchAsync(
        CommandPaletteSearchContext context)
    {
        // 用户无权查看产品时静默返回空，不产生噪声日志
        if (!await authorizationService.IsGrantedAsync(CRMPermissions.Products.Default))
        {
            return [];
        }

        var products = await productAppService.SearchAsync(
            context.Keyword, context.MaxResultsPerGroup);

        return products
            .Select(p => new CommandPaletteItem
            {
                Title = p.Name,
                Description = $"{l["DisplayName:Code"]}: {p.Code}",
                Icon = "inventory_2",
                Url = $"/products?code={Uri.EscapeDataString(p.Code)}",
                Score = /* 分值越高越靠前 */ 50,
            })
            .ToList();
    }
}
```

##### （2）在 Web 模块中注册贡献器

```csharp
Configure<CommandPaletteOptions>(options =>
{
    options.AddContributor<ProductCommandPaletteContributor>();
});
```

这样面板里就会多出一个"产品"tab。完整示例见 [ProductCommandPaletteContributor](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/samples/CRM.Blazor.Web/Search/ProductCommandPaletteContributor.cs)。

`CommandPaletteOptions` 还提供 `Enabled`、`MinKeywordLength`、`MaxResultsPerGroup` 等配置项。

## 📑 使用标签页

标签页在内容区上方增加一排页签，用于在已打开的页面之间切换。服务器只渲染当前页面；页签以及每个页签的筛选、排序和页码存在浏览器的 `sessionStorage` 中，切回页签时重建页面并重新查询数据。

### 开启

标签页默认关闭。可以为尚未自行选择的用户设置默认值：

```csharp
Configure<AbpRadzenUIOptions>(options =>
{
    options.EnableTabPagesByDefault = true;
});
```

用户在主题侧边栏中开启或关闭。选择保存在 Cookie 里，因此跟随浏览器而不是账号。

右键页签可以关闭它、关闭其他、关闭右侧或关闭全部；鼠标中键关闭单个页签。页签放不下时，用滚轮横向滚动。

### 页面需要做什么

`LocalizedDataGrid` 会自动保存和恢复筛选、排序和页码。原生 `RadzenDataGrid`，以及页面自己绑定了 `Settings`、`SettingsChanged` 或 `LoadSettings` 的表格不会恢复。其他状态（例如搜索框）在 `OnInitialized` 中用 `Track` 登记，有已保存的值时会立即写回：

```csharp
@using Abp.RadzenUI.Features.TabPages

@code {
    private string? _keyword;

    [CascadingParameter]
    private TabPageContext? TabPage { get; set; }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        TabPage?.Track("keyword", () => _keyword, value => _keyword = value);

        // 只用于不在菜单里的页面：菜单名优先。
        TabPage?.SetTitle("订单 1001");
    }
}
```

`AbpCrudPageBase` 的子类已经有 `TabPage` 属性。不要登记密码、密钥等敏感内容。

- **`TabStateKey`**：表格默认以 `TItem` 的类型名作为保存状态的键。同一页面上两个相同 `TItem` 的表格要指定不同的键。设为 `TabStateKey=""` 表示不参与，例如行内容依赖其他选中项的明细表格。
- **`AbpCrudPageBase`**：如果修改了列表表格的 `TabStateKey`，页面要同时重写 `TabStateKey` 属性为相同的值。恢复列表期间由表格执行首次查询，因此不能假定 `await base.OnInitializedAsync()` 之后 `_entities` 已有数据。
- **页面自己的首次加载**：如果页面在初始化时 `await` 之后再加载表格，应调用 `_grid.Reload()`，不要调用 `_grid.FirstPage(true)`，后者可能丢掉恢复出来的页码。
- **页面自己查询第一页**：不继承 `AbpCrudPageBase`、又在 `OnInitializedAsync` 里直接查询的页面不用改。它的结果盖住恢复出来的那一页时，表格会再查一次。想省掉多余的查询，就把首次查询交给表格。
- **自己改写地址栏的页面**：用 `history.replaceState` 等方式把筛选条件写进地址栏时，Blazor 不知道地址变了。改写后调用 `TabPage?.SetUrl(url)`，切回页签时才会回到这个地址；只使用其中的查询参数。改写时第一个参数要传 `history.state` 而不是 `null`，否则浏览器的后退会失灵，与是否启用标签页无关。
- **查询条件**：`AbpCrudPageBase` 的子类如果要异步准备查询条件，应在 `UpdateGetListInputAsync` 中设置。写在 `await base.OnInitializedAsync()` 之前的异步代码，可能在表格恢复查询之后才执行完。
- **不用 `LoadData` 的表格**：`Data` 要在表格首次渲染前赋值，例如用 `@if (_items is not null)` 包住表格。之后再更换 `Data`，Radzen 会重置筛选、排序和页码。

### 限制

- 不恢复滚动位置、展开行、弹框中未保存的内容，以及列宽、列显隐、列顺序和分组。
- 同一路径只有一个页签（查询参数不计入），最多 20 个。单个页签的状态超过 8 KB 时不保存。
- 查询参数 `theme`、`wcag`、`rtl` 属于 Radzen 的主题服务，不会保留在页签地址里。
- 点击当前页面自己的菜单会重新打开该页面，与不启用标签页时相同。
- 宽度不超过 768px 时不显示页签栏，也不保存状态。退出登录后页签清空。
- 存储内容由 ASP.NET Core Data Protection 加密。**多实例部署必须共享 Data Protection 密钥**，否则浏览器访问到另一个实例时页签会丢失，且不会报错。

## 📐 列表页布局

列表页不需要写高度。当 DataGrid 是页面的直接子元素、并且是最后一个元素时，它会自动占满顶部栏和上方内容以下的剩余高度，只有表格内部滚动。筛选栏换行、展开都不用再算像素：

```razor
<RadzenCard class="rz-mb-3">
    @* 筛选条件 *@
</RadzenCard>

<LocalizedDataGrid Data="@_entities" AllowPaging="true">
    @* 列定义 *@
</LocalizedDataGrid>
```

以下情况不会自动铺满：

- 表格写了内联 `height`、`min-height` 或 `max-height`（想自动铺满就删掉 `Style="height:calc(100vh - Npx)"`）；
- 表格后面还有别的元素，或者页面里并列放了多个表格；
- 表格被包在别的元素里；
- 表格带有 `class="app-grid-no-fill"`（用于希望随行数增高、或者高度由自己的 CSS 决定的表格）。

其它布局使用以下 class：

| Class | 加在哪里 | 效果 |
|-------|----------|------|
| `app-fill-page` | 页面外层容器 | 内容区高度的纵向 flex。直接放在里面的表格占满剩余高度，表格后面有内容时也可以。 |
| `app-fill-row` | 分栏的 `RadzenRow` | 各栏等高。卡片写 `height:100%; display:flex; flex-direction:column`，表格写 `flex:1; min-height:0`。 |
| `app-fill-tabs` | fill page 内、或 fill row 中纵向 flex 卡片内的 `RadzenTabs` | Tabs 占满剩余高度。 |
| `app-fill-tab-panel` | 包住 tab 内容的原生 `div` | tab 内的表格占满剩余高度。 |

这些 class 只在宽度不小于 768px、高度不小于 30rem 时限高。多栏的 `app-fill-row` 需要 1024px（`SizeMD` 的列从这个宽度起才并排）。更小时页面正常滚动。

自动铺满时页面是纵向 flex，与表格同级的行内元素（例如单独一个按钮）会被拉成整行宽，请用 `RadzenStack` 包一下。

## 📤 使用数据导出（Excel）

列表页可以把数据导出为 `.xlsx` 文件。整条管线是**流式、内存有界**的：数据按页拉取，逐行直接写入临时文件，再分块回传浏览器——无论导出多少行，服务端峰值内存大约只有一页。Excel 引擎使用 [MiniExcel](https://github.com/mini-software/MiniExcel)（MIT 许可、低内存），且被接口封装，可随时替换而不改动任何页面。

### 内置行为

- 整个特性位于 `Features/Export`，**不绑定 `AbpCrudPageBase`**——任意列表页（包括自定义页、两栏式页面）只需注入 `IDataExportManager` 即可使用。
- 三层结构，每层都可通过 `Services.Replace(...)` 替换：
  - `IExcelExporter`（默认 `MiniExcelExporter`）——将行序列化为文件/字节。
  - `IFileDownloadService`——把文件流式推送到浏览器并清理临时文件。
  - `IDataExportManager` + `ExcelExportOptions<T>`——编排流程：权限 → **导出前门禁** → 分页取数 → 行整形 → 流式写盘 → 下载 → 通知。
- **导出前门禁**（`BeforeExportAsync`）在取数之前执行，返回 `false` 即静默中止。这是"导出前需先验证"（验证码、二次确认对话框等）场景的钩子。

### 在 CRUD 页面上使用

继承 `AbpCrudPageBase` 的页面开箱即用——基类会把自己的分页 `GetListAsync` 接入编排器。把共享组件 `ExportButton` 放进表格工具栏即可：

```razor
<ExportButton Visible="HasExportPermission" Busy="IsExporting" OnClick="ExportAsync" />
```

按需重写钩子（都是可选的）：

```csharp
// 本地化列头 + 精选列（逐页调用，各页形状须一致）
protected override object MapToExportRows(IReadOnlyList<ProductDto> data) =>
    data.Select(p => new Dictionary<string, object?>
    {
        [L["DisplayName:Code"]] = p.Code,
        [L["DisplayName:Name"]] = p.Name,
        [L["DisplayName:Price"]] = p.Price,
    }).ToList();

// “导出前验证”门禁：弹出验证码/确认对话框，验证通过才返回 true
protected override async Task<bool> OnBeforeExportAsync()
{
    var ok = await DialogService.OpenAsync<CaptchaDialog>(L["Export:Verify"]);
    return ok == true;
}

// 生成文件的呈现方式：宽表冻结住标识列，列宽按内容自适应
protected override ExcelWriteOptions ExportWriteOptions =>
    new() { FreezeColumnCount = 3, AutoFitColumns = true };
```

其他可重写成员：`GetExportPageAsync(skip, take)`、`GetExportFileName()`、`ExportPageSize`、`ExportMaxCount`、`ExportSheetName`、`ExportPolicyName`（未设置时 `HasExportPermission` 默认为 `true`，靠页面级 `[Authorize]` 兜底）。

### 工作表呈现（`ExcelWriteOptions`）

`ExcelWriteOptions` 描述工作表**怎么写**，且不暴露任何引擎类型——所以替换 `IExcelExporter` 时页面不用改。它既可以作为 `ExcelExportOptions<T>.WriteOptions` 传入，也可以在 CRUD 页面上重写 `ExportWriteOptions`。每一项默认值都等于加入该类型之前的行为，因此只有显式设置才会改变产物：

| 成员 | 默认值 | 作用 |
|---|---|---|
| `SheetName` | null | 工作表名；为空时回落到 `ExcelExportOptions<T>.SheetName` |
| `SheetStyle` | `Plain` | `Plain` = 无单元格边框、无表头底色；`Tabular` = 表头带底色 + 所有单元格细边框 |
| `FreezeRowCount` | 1 | 顶部冻结行数（表头始终可见） |
| `FreezeColumnCount` | 0 | 左侧冻结列数——设为开头那几列标识列的数量 |
| `AutoFitColumns` | false | 列宽按内容自适应，受 `MinColumnWidth` / `MaxColumnWidth` 约束 |
| `HeaderBackgroundColor` | null | 表头底色，`#RRGGBB`。设置它等于同时选了 `Tabular` |
| `HeaderWrapText` | false | 表头文字换行。同样等于选了 `Tabular` |

> **2.10.0 行为变更**——导出默认改为 `Plain`。此前每个单元格都会带细边框、表头带蓝色底纹；要保留旧观感请传 `SheetStyle = ExcelSheetStyle.Tabular`。

边框和表头底色在 MiniExcel 里由同一个开关控制，只能同时开或同时关——做不到「无边框但表头有底色」；而且 `Plain` 下表头样式会被引擎直接忽略，所以设置表头样式等于选了 `Tabular`。

无论传什么，MiniExcel 引擎都**做不到**：逐行样式（斑马线）、表头加粗、合并单元格。需要这些的工作表得换一个 `IExcelExporter` 实现。

### 在任意页面上使用（无需基类）

注入 `IDataExportManager`，用你自己的分页查询调用它。由于取数是委托传入的，机制与取数方式彻底解耦：

```csharp
await ExportManager.ExportToExcelAsync(new ExcelExportOptions<ItemDto>
{
    // 带着递增的 skip 反复调用，直到返回空页
    PageDataProvider = async (skip, take, ct) =>
        (await ItemAppService.GetListAsync(
            new() { SkipCount = skip, MaxResultCount = take })).Items,
    RowSelector = page => page.Select(x => new Dictionary<string, object?>
    {
        [L["Code"]] = x.Code,
        [L["Name"]] = x.Name,
    }).ToList(),
    FileName = "items.xlsx",
    PageSize = 1000,
    BeforeExportAsync = () => VerifyCaptchaAsync(), // 可选门禁
});
```

CRUD 页面完整示例见 [Products/List.razor(.cs)](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/samples/CRM.Blazor.Web/Components/Pages/Products/List.razor)。

## 🎨 界面预览

### 1. 登录页面
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/login.png)

### 2. 列表页面
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/list.png)

### 3. 带筛选器的列表页面
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/list-with-filter.png)

### 4. 主题切换
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/switch-theme.png)

### 5. 组织机构
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/ou.png)

