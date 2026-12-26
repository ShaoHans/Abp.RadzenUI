<h1 align="center">Abp RadzenUI</h1>

<div align="center">

Abp RadzenUI is a Blazor Server UI theme built on top of the [ABP](https://github.com/abpframework/abp) framework and crafted with the [Radzen Blazor](https://github.com/radzenhq/radzen-blazor) component library.

![build](https://github.com/ShaoHans/Abp.RadzenUI/actions/workflows/publish-nuget.yml/badge.svg)
[![AbpRadzen.Blazor.Server.UI](https://img.shields.io/nuget/v/AbpRadzen.Blazor.Server.UI.svg?color=red)](https://www.nuget.org/packages/AbpRadzen.Blazor.Server.UI/)
[![AbpRadzen.Blazor.Server.UI](https://img.shields.io/nuget/dt/AbpRadzen.Blazor.Server.UI.svg?color=yellow)](https://www.nuget.org/packages/AbpRadzen.Blazor.Server.UI/)
[![Abp.RadzenUI](https://img.shields.io/badge/License-MIT-blue)](https://github.com/shaohans/Abp.RadzenUI/blob/master/LICENSE)

</div>

English | [简体中文](README_zh-CN.md)

## Contents

- [Try the Demo](#-try-the-demo)
- [Get Started](#-get-started)
- [Use the dotnet new Template](#use-the-dotnet-new-template)
- [Use the Linked Accounts Module](#-use-the-linked-accounts-module)
- [Use the Data Dictionary Module](#-use-the-data-dictionary-module)
- [Use the Messages Module](#-use-the-messages-module)
- [Use the Command Palette (Ctrl+K)](#-use-the-command-palette-ctrlk)
- [Use Tab Pages](#-use-tab-pages)
- [Lay Out List Pages](#-lay-out-list-pages)
- [Use Data Export (Excel)](#-use-data-export-excel)
- [Preview the Interface](#-preview-the-interface)

## ❤️ Try the Demo
[http://111.230.87.81:20103/](http://111.230.87.81:20103/)

UserName:  **test**

Password:  **1q2w#E***

## 🌱 Get Started

### Published Packages

- `AbpRadzen.Blazor.Server.UI`: the full Blazor Server UI theme package with built-in pages, menus, localization, and host-side integration.
- `AbpRadzen.LinkAccounts`: the standalone linked-accounts application package.
- `AbpRadzen.HttpApi`: opt-in HTTP API controllers for built-in modules (currently the current user's messages under `api/abp-radzen/messages`). Add `[DependsOn(typeof(AbpRadzenUIHttpApiModule))]` to your web module.
- `AbpRadzen.EntityFrameworkCore`: the unified EF Core package for the built-in Data Dictionary and Messages modules.
- `AbpRadzen.Application.Contracts`, `AbpRadzen.Application`, `AbpRadzen.Domain`, `AbpRadzen.Domain.Shared`: layered building blocks for custom composition outside the full UI package.

### Use the dotnet new Template

This repository includes a `dotnet new` item template that generates the common integration files for an existing ABP Blazor Server web project, including the RadzenUI integration helper, menu contributor, minimal home page, and an integration checklist.

Install the template from the repository root:

```shell
dotnet new install .\templates\AbpRadzenUI.Integration
```

Go to your Blazor Server web project directory, for example `src\MyCompany.MyProject.Blazor`, and run:

```shell
dotnet new abp-radzenui-integration -n MyProject --rootNamespace MyCompany.MyProject.Blazor --title "My Project"
```

To enable Radzen premium themes:

```shell
dotnet new abp-radzenui-integration -n MyProject --rootNamespace MyCompany.MyProject.Blazor --title "My Project" --premiumTheme true
```

Parameters:

- `-n`: the short project name used for generated C# type names. Avoid dots.
- `--rootNamespace`: the real root namespace of the target Blazor Server web project.
- `--title`: the system title shown in the title bar and login page.
- `--premiumTheme`: enables Radzen premium themes.

The template generates:

- `RadzenUI/<ProjectName>RadzenUIIntegrationExtensions.cs`
- `Menus/<ProjectName>Menus.cs`
- `Menus/<ProjectName>MenuContributor.cs`
- `Components/Pages/Home.razor`
- `RadzenUI/RADZENUI-INTEGRATION.md`

After generation, complete the manual integration checklist:

```shell
dotnet add package AbpRadzen.Blazor.Server.UI
```

Add the module dependency to your web module:

```csharp
typeof(AbpRadzenUIModule)
```

Call the generated extension method in `ConfigureServices`:

```csharp
context.Services.AddRadzenUIIntegration<Home, MyProjectResource, MyProjectMenuContributor>();
```

Finally, call RadzenUI at the end of `OnApplicationInitialization`:

```csharp
app.UseRadzenUI();
```

See [docs/getting-started-template.md](docs/getting-started-template.md) for the full guide.

### Integration Steps

#### 1. Create a new solution with the ABP CLI
```shell
abp new CRM -u blazor-server -dbms PostgreSQL -m none --theme leptonx-lite -csf
```

#### 2. Install `AbpRadzen.Blazor.Server.UI` in your `CRM.Blazor` project
```shell
dotnet add package AbpRadzen.Blazor.Server.UI
```

#### 3. Remove the NuGet packages and code related to the `leptonx-lite` theme
In practice, this mainly means cleaning up the code in `CRMBlazorModule` and removing the default Razor pages under the `Pages` directory.

#### 4. Configure Abp RadzenUI
Add a `ConfigureAbpRadzenUI` method inside your `ConfigService` method:
```csharp
private void ConfigureAbpRadzenUI()
{
    // Configure AbpRadzenUI
    Configure<AbpRadzenUIOptions>(options =>
    {
        // This is important. It registers the Razor pages from your current web application
        // so that they can be discovered by the router inside the AbpRadzenUI module.
        options.RouterAdditionalAssemblies = [typeof(Home).Assembly];

        // Other optional settings
        //options.TitleBar = new TitleBarSettings
        //{
        //    ShowLanguageMenu = false,
        //    Title = "CRM",
        //    ShowBreadcrumb = true, // Show breadcrumb navigation in the title bar (default: true)
        //};
        //options.LoginPage = new LoginPageSettings
        //{
        //    LogoPath = "xxx/xx.png"
        //};
        //options.Theme = new ThemeSettings
        //{
        //    Default = "material",
        //    EnablePremiumTheme = true,
        //};

        // Configure the icon for external login providers
        options.ExternalLogin.Providers.Add(new ExternalLoginProvider("AzureOpenId", "images/microsoft-logo.svg"));
    });

    // Configure AbpMultiTenancyOptions. This controls whether tenant switching
    // is shown on the login page.
    Configure<AbpMultiTenancyOptions>(options =>
    {
        options.IsEnabled = MultiTenancyConsts.IsEnabled;
    });

    // Configure AbpLocalizationOptions
    Configure<AbpLocalizationOptions>(options =>
    {
        // Inherit from AbpRadzenUIResource so your application can reuse
        // the built-in localization texts provided by this UI package.
        var crmResource = options.Resources.Get<CRMResource>();
        crmResource.AddBaseTypes(typeof(AbpRadzenUIResource));

        // If you prefer a custom language list, clear the default set and add your own.
        options.Languages.Clear();
        options.Languages.Add(new LanguageInfo("en", "en", "English"));
        options.Languages.Add(new LanguageInfo("fr", "fr", "Français"));
        options.Languages.Add(new LanguageInfo("zh-Hans", "zh-Hans", "简体中文"));
    });

    // Configure your application's navigation menu
    Configure<AbpNavigationOptions>(options =>
    {
        options.MenuContributors.Add(new CRMMenuContributor());
    });
}
```

Then add the following line at the end of your `OnApplicationInitialization` method:
```csharp
app.UseRadzenUI();
```

For a complete example, refer to [CRMBlazorWebModule](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/samples/CRM.Blazor.Web/CRMBlazorWebModule.cs).

#### 5. Configure the menu
Whenever you add a new Razor page and want it to appear in the sidebar, update the [CRMMenuContributor](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/samples/CRM.Blazor.Web/Menus/CRMMenuContributor.cs) class accordingly.

#### 6. Configure external login
If you want to integrate a third-party identity provider such as Azure AD, the setup is straightforward. Add the following configuration to your settings file, then register the authentication handler in your web module. You can also refer to the sample project for a working implementation.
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
#### 7. Configure the settings page
In real-world projects, it is common to manage system-level or business-level settings such as email providers, SMS providers, and similar options. ABP provides a convenient [Settings](https://abp.io/docs/latest/framework/infrastructure/settings?_redirected=B8ABF606AA1BDF5C629883DF1061649A) infrastructure for persisting and retrieving these values. Based on that mechanism, this UI package makes it easy to surface configuration components as tabs on a unified settings page.

Follow the steps below to add your own settings component:

##### (1) Create an application service for your settings, for example: [AccountSettingsAppService](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/src/Abp.RadzenUI.Application/AccountSettingsAppService.cs)

##### (2) Create a Blazor component for the settings UI, for example: [AccountSettingComponent](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/src/Abp.Blazor.Server.RadzenUI/Components/Pages/Setting/AccountSettingComponent.razor)

##### (3) Create a contributor by implementing `ISettingComponentContributor`. The contributor is responsible for registering your settings component, for example: [AccountPageContributor](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/src/Abp.Blazor.Server.RadzenUI/Features/Settings/AccountPageContributor.cs)

##### (4) Finally, register the contributor in your module configuration

```csharp
Configure<SettingManagementComponentOptions>(options =>
{
    options.Contributors.Add(new EmailingPageContributor());
    options.Contributors.Add(new TimeZonePageContributor());
    options.Contributors.Add(new AccountPageContributor());
});
```

#### 8. Apply database migrations before the first run

## 🔗 Use the Linked Accounts Module

The Linked Accounts capability is now built into the full UI package and can also be consumed as a standalone application-layer package.

### What it provides

- Link another local or cross-tenant account from the current signed-in session.
- Switch between directly linked and indirectly reachable accounts without logging out manually.
- Keep a reversible session stack so the user can return to the previous account.
- Reuse ABP's built-in `IdentityLinkUser` and `IdentityLinkUserManager` instead of introducing a custom link table.

### Use it through the full UI package

If you install `AbpRadzen.Blazor.Server.UI`, the Linked Accounts pages, localization texts, controllers, and menu entry are already wired into the theme module. No extra package installation is required.

The built-in management page route is `/account/linked-accounts`.

### Use it as a standalone package

If you only need the linking and switching services in your own module, install the standalone package below:

```shell
dotnet add package AbpRadzen.LinkAccounts
```

Then depend on the module in your application module:

```csharp
[DependsOn(typeof(AbpRadzenUILinkAccountsModule))]
public class MyApplicationModule : AbpModule
{
}
```

The standalone package registers the following services for you:

- `ILinkedAccountAppService`
- `ILinkedAccountFlowStateStore`

### Notes about the authentication flow

- The first link operation still requires a real login for the target account.
- After the relationship is established, account switching relies on the existing link relationship plus a short-lived flow token to re-issue the authentication ticket.
- Flow tokens and linked-account sessions are stored in distributed cache and are shared in the host tenant scope so cross-tenant switching can complete correctly.

## 🧱 Shared EF Core Integration

The Data Dictionary and Messages modules now share the same standalone EF Core package and the same DbContext configuration entry.

### Install the package

If you use the full UI package, no extra installation is required:

```shell
dotnet add package AbpRadzen.Blazor.Server.UI
```

If you only need the entity definitions and EF Core mappings for these built-in modules, install the unified package below:

```shell
dotnet add package AbpRadzen.EntityFrameworkCore
```

### Register the DbContext

The full UI package already depends on `AbpRadzen.EntityFrameworkCore` and wires the unified EF module for you. If you integrate only the EF Core package into your own solution, add the required DbSets and call `ConfigureAbpRadzenUI()` inside your application's DbContext.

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

## 📚 Use the Data Dictionary Module

The data dictionary module is included in the UI package and provides an out-of-the-box page for managing dictionary types and dictionary items.

### Module Guide

#### 1. Add localization and menu support
The built-in page route is `/data-dictionary`. When you use the full UI package, menu contributions and localization resources are already wired up. If you are composing your own application module, make sure your localization resource inherits from `AbpRadzenUIResource`.

#### 2. Apply database changes
The data dictionary module creates the following two tables:

- `DataDictionaryTypes`
- `DataDictionaryItems`

After integrating the module, create and apply your EF Core migrations in the usual way.

#### 3. Usage notes

- Dictionary items are associated with dictionary types through `DataDictionaryTypeId`, but the EF Core mapping does not create a database-level foreign key.
- Deleting a dictionary type will also remove its child dictionary items at the application-service level.
- The built-in page uses a master-detail DataGrid layout. Selecting a dictionary type automatically refreshes the item grid on the right.

## ✉️ Use the Messages Module

The messages module is included in the full UI package and provides a built-in in-app messaging experience with a header unread badge, a right-side inbox panel, a message center list page, and rich-text message details.

### Module Guide

#### 1. Built-in UI capabilities

- The built-in message center page route is `/messages`.
- The header includes an unread badge and a right-side inbox sidebar for quick access.
- Users can mark a single message or all current messages as read, and open full message details from the sidebar or the list page.
- The message center page supports filtering by title, read status, and message type.
- Message content supports HTML rendering in the detail view.

#### 2. Apply database changes
The message module creates a `UserMessages` table and related indexes for tenant, user, read status, message type, and creation time. After integrating the module, create and apply your EF Core migrations in the usual way.

#### 3. Usage notes

- Messages are isolated by current tenant and current user.
- Opening a message detail marks the message as read automatically.
- `MessageType` is modeled as a string instead of an enum so consuming applications can extend it without changing the shared module.
- The message type dropdown is provided through an overridable lookup service, so applications can replace the available options if needed.

## 🔍 Use the Command Palette (Ctrl+K)

The full UI package ships a global search / command palette. Press **Ctrl+K** (or **⌘+K** on macOS), or click the search icon in the header, to open a spotlight-style dialog for jumping around the app without touching the mouse.

### Built-in behavior

- Opens on Ctrl/⌘+K anywhere in the app; the header also has a search button as a discoverable entry point.
- The palette is organized into **tabs** — each search source is one tab, and only the active tab's source runs for a query, so there is no wasted work and no concurrency contention.
- The built-in **Pages** tab searches your navigation menu. It reuses the permission-filtered main menu, so results are automatically limited to pages the current user can access.
- Keyboard first: `↑`/`↓` to move, `Enter` to open, `Esc` to close.

### Add your own search source

The palette is extensible through the `ICommandPaletteContributor` extension point. Each contributor becomes a new tab — the palette UI needs no changes. This is ideal for entity search (products, customers, orders, ...).

##### (1) Implement a contributor

`GroupKey` is a stable id (contributors sharing a key merge into one tab), `GroupDisplayName` is the localized tab label the contributor resolves itself, and `GroupIcon` is an optional tab icon. Return an empty list when there is no match or the user is not authorized.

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
                Score = /* higher ranks first */ 50,
            })
            .ToList();
    }
}
```

##### (2) Register the contributor in your web module

```csharp
Configure<CommandPaletteOptions>(options =>
{
    options.AddContributor<ProductCommandPaletteContributor>();
});
```

That is all — a "Products" tab now appears in the palette. See [ProductCommandPaletteContributor](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/samples/CRM.Blazor.Web/Search/ProductCommandPaletteContributor.cs) for the complete sample.

`CommandPaletteOptions` also exposes `Enabled`, `MinKeywordLength`, and `MaxResultsPerGroup`.

## 📑 Use Tab Pages

Tab pages add a tab bar above the content for switching between opened pages. The server renders only the current page. The tabs, and the filters, sorting and page number of each one, live in the browser's `sessionStorage`; returning to a tab rebuilds the page and queries the data again.

### Enable it

Tab pages are off by default. Set the default for users who have not chosen themselves:

```csharp
Configure<AbpRadzenUIOptions>(options =>
{
    options.EnableTabPagesByDefault = true;
});
```

Users switch it on or off in the theme sidebar. The choice is stored in a cookie, so it follows the browser, not the account.

Right-click a tab to close it, the others, the ones to its right, or all of them; a middle click closes one. The mouse wheel scrolls a full bar.

### What a page has to do

A `LocalizedDataGrid` saves and restores its filters, sorting and page number by itself. A plain `RadzenDataGrid`, or a grid on which the page binds `Settings`, `SettingsChanged` or `LoadSettings`, is not restored. Register other state, such as a search box, with `Track` in `OnInitialized`; a saved value is written back immediately:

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

        // Only for pages that are not in the menu: the menu name takes precedence.
        TabPage?.SetTitle("Order 1001");
    }
}
```

Pages derived from `AbpCrudPageBase` already have the `TabPage` property. Do not track passwords, keys or other secrets.

- **`TabStateKey`**: a grid saves its state under the type name of `TItem`. Give two grids of the same `TItem` on one page different keys. Set `TabStateKey=""` to opt a grid out, for example a detail grid whose rows depend on another selection.
- **`AbpCrudPageBase`**: if you change `TabStateKey` on the list grid, override the `TabStateKey` property of the page with the same value. While a list is being restored the grid runs the first query, so do not assume that `_entities` is filled after `await base.OnInitializedAsync()`.
- **Pages that query the first page themselves**: a page that does not inherit `AbpCrudPageBase` and queries in `OnInitializedAsync` needs no change. When its result covers the restored page, the grid queries once more. Leave the first query to the grid to save the extra one.
- **Pages that rewrite the address bar**: Blazor does not notice when a page writes its filters to the address bar with `history.replaceState`. Call `TabPage?.SetUrl(url)` afterwards, so that returning to the tab goes to that address; only its query is used. Pass `history.state` as the first argument, not `null`, or the browser's Back button breaks, with or without tab pages.
- **Your own first load**: if a page loads its grid after an `await` during initialization, call `_grid.Reload()`, not `_grid.FirstPage(true)`, which can throw the restored page number away.
- **Query conditions**: a page derived from `AbpCrudPageBase` that prepares conditions asynchronously must set them in `UpdateGetListInputAsync`. The grid can run the restoring query before code that precedes `await base.OnInitializedAsync()` has finished.
- **Grids without `LoadData`**: assign `Data` before the grid is first rendered, for example by wrapping the grid in `@if (_items is not null)`. When `Data` changes later, Radzen resets the filters, sorting and page number.

### Limits

- Scroll position, expanded rows, unsaved dialogs, and column width, visibility, order and grouping are not restored.
- There is one tab per path (the query string is not part of it) and at most 20 tabs. The state of a tab is not saved when it exceeds 8 KB.
- The query parameters `theme`, `wcag` and `rtl` belong to Radzen's theme service and are not kept in the address of a tab.
- Clicking the menu item of the current page opens the page afresh, as without tab pages.
- The tab bar is hidden and nothing is saved on screens up to 768px wide. Signing out clears the tabs.
- The stored data is encrypted with ASP.NET Core Data Protection. **Multi-instance deployments must share the Data Protection keys**, otherwise the tabs are lost, without an error, when the browser reaches another instance.

## 📐 Lay Out List Pages

A list page needs no height. When a DataGrid is a direct child of the page and its last element, it takes whatever height is left below the header and the content above it, and only the rows scroll. Filters can wrap or expand without any pixel math:

```razor
<RadzenCard class="rz-mb-3">
    @* filters *@
</RadzenCard>

<LocalizedDataGrid Data="@_entities" AllowPaging="true">
    @* columns *@
</LocalizedDataGrid>
```

The automatic layout leaves a page alone when:

- the grid has an inline `height`, `min-height` or `max-height`, so remove `Style="height:calc(100vh - Npx)"` to get the automatic layout;
- another element follows the grid, or the page has several grids side by side in the markup;
- the grid is wrapped in another element;
- the grid has `class="app-grid-no-fill"` (use it for a grid that should grow with its rows, or that gets its height from your own CSS).

For other layouts use these classes:

| Class | Put it on | Effect |
|-------|-----------|--------|
| `app-fill-page` | a wrapper around the page | Flex column of the content height. A DataGrid directly inside takes the remaining height, even if something follows it. |
| `app-fill-row` | a `RadzenRow` of panels | Equal-height panels. Give the card `height:100%; display:flex; flex-direction:column` and its grid `flex:1; min-height:0`. |
| `app-fill-tabs` | a `RadzenTabs` inside a fill page, or inside a flex-column card of a fill row | Tabs take the remaining height. |
| `app-fill-tab-panel` | a native `div` around the content of a tab | The grid in the tab takes the remaining height. |

These classes bound the height only from 768px wide and 30rem tall. `app-fill-row` with several panels needs 1024px, which is where `SizeMD` columns stop stacking. Below that the page scrolls normally.

While a page is filled it is a flex column, so inline elements placed directly next to the grid (a lone button, for example) stretch to full width. Wrap them in a `RadzenStack`.

## 📤 Use Data Export (Excel)

List pages can export their data to an `.xlsx` file. The pipeline is **streaming and memory-bounded**: rows are pulled page by page and written straight to a temporary file, then streamed back to the browser in chunks — peak server memory stays at roughly one page regardless of how many rows are exported. The Excel engine is [MiniExcel](https://github.com/mini-software/MiniExcel) (MIT-licensed, low memory) and lives behind an interface, so you can swap it without touching any page.

### Built-in behavior

- The whole feature lives under `Features/Export` and is **not tied to `AbpCrudPageBase`** — any list page (including custom / two-panel pages) can use it by injecting `IDataExportManager`.
- Three layers, each replaceable via `Services.Replace(...)`:
  - `IExcelExporter` (default `MiniExcelExporter`) — serializes rows to a file/bytes.
  - `IFileDownloadService` — streams a file to the browser and cleans up the temp file.
  - `IDataExportManager` + `ExcelExportOptions<T>` — orchestrates: permission → **before-export gate** → paged fetch → row shaping → stream to disk → download → notify.
- The **before-export gate** (`BeforeExportAsync`) runs before any data is fetched; return `false` to abort silently. This is the hook for "verify before export" scenarios such as a captcha or confirmation dialog.

### Use it on a CRUD page

Pages that inherit `AbpCrudPageBase` get export for free — the base class wires its paged `GetListAsync` into the manager. Drop the shared `ExportButton` into your grid toolbar:

```razor
<ExportButton Visible="HasExportPermission" Busy="IsExporting" OnClick="ExportAsync" />
```

Override the hooks you need (all optional):

```csharp
// Localized headers + a curated column set (applied per page; keep the shape consistent)
protected override object MapToExportRows(IReadOnlyList<ProductDto> data) =>
    data.Select(p => new Dictionary<string, object?>
    {
        [L["DisplayName:Code"]] = p.Code,
        [L["DisplayName:Name"]] = p.Name,
        [L["DisplayName:Price"]] = p.Price,
    }).ToList();

// "Verify before export" gate: open a captcha/confirm dialog, return true only if it passes
protected override async Task<bool> OnBeforeExportAsync()
{
    var ok = await DialogService.OpenAsync<CaptchaDialog>(L["Export:Verify"]);
    return ok == true;
}

// Presentation of the produced sheet: pin the identity columns on a wide export, size columns to content
protected override ExcelWriteOptions ExportWriteOptions =>
    new() { FreezeColumnCount = 3, AutoFitColumns = true };
```

Other overridable members: `GetExportPageAsync(skip, take)`, `GetExportFileName()`, `ExportPageSize`, `ExportMaxCount`, `ExportSheetName`, and `ExportPolicyName` (when unset, `HasExportPermission` defaults to `true` and relies on the page-level `[Authorize]`).

### Sheet presentation (`ExcelWriteOptions`)

`ExcelWriteOptions` describes **how** the sheet is written, without naming an engine — so replacing `IExcelExporter` leaves pages untouched. Pass it as `ExcelExportOptions<T>.WriteOptions`, or override `ExportWriteOptions` on a CRUD page. Every default reproduces the previous behaviour, so adding it changes nothing until you set something:

| Member | Default | Effect |
|---|---|---|
| `SheetName` | null | Worksheet name; falls back to `ExcelExportOptions<T>.SheetName` |
| `SheetStyle` | `Plain` | `Plain` = no cell borders, no header fill; `Tabular` = tinted header + thin borders everywhere |
| `FreezeRowCount` | 1 | Rows frozen at the top (header stays visible) |
| `FreezeColumnCount` | 0 | Columns frozen at the left — set it to the number of leading identity columns |
| `AutoFitColumns` | false | Size columns to content, clamped by `MinColumnWidth` / `MaxColumnWidth` |
| `HeaderBackgroundColor` | null | Header fill as `#RRGGBB`. Implies `Tabular` |
| `HeaderWrapText` | false | Wrap long header captions. Implies `Tabular` |

> **Behaviour change in 2.10.0** — exports are now `Plain`. Previously every cell got a thin border and the header a blue fill; pass `SheetStyle = ExcelSheetStyle.Tabular` to keep that look.

Borders and the header fill come from one switch in MiniExcel, so they are on or off together — "borderless with a coloured header" is not reachable, and header styling is ignored outright on a plain sheet (which is why setting it implies `Tabular`).

What the MiniExcel engine **cannot** do, whatever you pass: per-row styling (zebra striping), bold headers, and merged cells. A sheet that needs those needs a different `IExcelExporter` implementation.

### Use it on any page (no base class)

Inject `IDataExportManager` and call it with your own paged query. Because data comes from a delegate, the mechanism is fully decoupled from how you fetch it:

```csharp
await ExportManager.ExportToExcelAsync(new ExcelExportOptions<ItemDto>
{
    // Called with an advancing skip until it returns an empty page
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
    BeforeExportAsync = () => VerifyCaptchaAsync(), // optional gate
});
```

See [Products/List.razor(.cs)](https://github.com/ShaoHans/Abp.RadzenUI/blob/main/samples/CRM.Blazor.Web/Components/Pages/Products/List.razor) for a complete CRUD-page example.

## 🎨 Preview the Interface

### 1. Login page
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/login.png)

### 2. List page
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/list.png)

### 3. List page with DataGrid filters
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/list-with-filter.png)

### 4. Theme switching
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/switch-theme.png)

### 5. Organization units
![image](https://raw.githubusercontent.com/ShaoHans/Abp.RadzenUI/refs/heads/main/samples/CRM.Blazor.Web/wwwroot/images/ou.png)
