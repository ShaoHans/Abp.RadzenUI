# 标签页执行计划

依据：[设计文档](tab-pages.md)。行为以设计文档为准，本文只规定分工、接口和验收。

## 约定

- 任务按顺序执行，后一个依赖前一个，不并行。
- 每个任务完成时：解决方案可编译、无新增警告、已有测试全部通过。
- **不提交**，改动留在工作区。不单独 review，全部完成后统一做一次。
- 遇到设计与代码不符时停下来报告，不自行改设计，不增加设计之外的功能。
- 代码注释风格随所在文件，只写必要的“为什么”。

## 共用接口

代码位于 `src/Abp.Blazor.Server.RadzenUI/Features/TabPages`，命名空间 `Abp.RadzenUI.Features.TabPages`。成员签名供各任务对接，私有实现自定。

```csharp
public sealed class TabPageContext
{
    public void Track<T>(string name, Func<T> getter, Action<T> setter);
    public void SetTitle(string title);

    // 供表格和 AbpCrudPageBase 使用
    public bool HasGridSnapshot(string key);          // 有尚未使用的快照
    public bool IsGridClaimed(string key);
    public string? ClaimGrid(string key, Func<string?> capture); // 返回快照 JSON；capture 返回 null 表示沿用原快照
    public void DiscardGridSnapshot(string key);
    public void NotifyGridChanged();                  // 立即采集并保存
}

public sealed class TabPageManager                    // Scoped
{
    public IReadOnlyList<TabPage> Tabs { get; }
    public TabPage? Active { get; }
    public TabPageContext Context { get; }            // 始终非空
    public object PageKey { get; }                    // 仅启用时随路径变化
    public bool IsEnabled { get; }
    public bool IsSuspended { get; }                  // 手机端
    public event Action? Changed;

    public Task InitializeAsync(string owner, bool enabled, bool suspended); // 每条连接只加载一次
    public void SetMenu(IReadOnlyDictionary<string, string> titlesByPath);   // 键为规范化路径；含 "/" 时生成首页
    public void Activate(string path, string pathAndQuery, bool createsTab); // 幂等
    public string? GetMenuRedirect(string path, string pathAndQuery);        // 点菜单例外规则
    public void CaptureBeforeLeaving(string targetPath);
    public string? Close(string path);                // 需要跳转时返回目标 URL，否则为 null
    public Task SetEnabledAsync(bool enabled);
    public void SetSuspended(bool suspended);
}

public interface ITabPageStorage
{
    Task<TabPageStoredState?> LoadAsync(string owner);
    Task SaveIndexAsync(TabPageIndex index);
    Task SavePageAsync(string path, TabPageSnapshot snapshot);
    Task DeletePageAsync(string path);
    Task ClearAsync();
}
```

`TabPageSnapshot` 含所有者、`Fields`（名称 → JSON）、`Grids`（键 → JSON）。路径规范化放在静态类 `TabPagePath`。

---

## 任务 1：页签核心逻辑（Opus 5.6）

设计：第 3 节、5.1、5.3、6.1、6.3、6.5。

- 新增 `TabPage`、`TabPageManager`、`TabPageContext`、`TabPagePath`、`ITabPageStorage` 及快照模型。
- 写入为“立即发起、不等待”：异常由管理器吞掉并记日志，不得产生未观察的异常。同一键的写入按发起顺序生效。
- 大小限制（8 KB、URL 512 字符、20 个页签）在管理器内执行，用内存里的假存储即可测试。
- 新建 `tests/Abp.RadzenUI.TabPages.Tests`，加入 `.slnx` 和 `.sln`。

验收：设计第 10 节“单元测试”各条均有对应测试且通过。

## 任务 2：存储、开关与文案（Sonnet 5.6）

设计：第 4 节、6.1、6.2、6.4。

- `ProtectedSessionTabPageStorage`：索引与各页签分别读取；解密失败或所有者不符时清空并返回 `null`。
- `wwwroot/js/tab-pages.js`：按前缀清空；把激活页签滚入可见区。在 `App.razor` 用 `WithFileVersion` 引用。
- `AbpRadzenUIOptions.EnableTabPagesByDefault`、`AbpRadzenUICookieHelper` 的键与读取方法、`TabPagePreferenceService`。
- `AbpRadzenUIModule` 注册三个 Scoped 服务。
- 本地化：`TabPages:Enable`、`TabPages:Close`、`TabPages:Label`，写入 `Localization/UI` 下全部 27 个语言文件。

验收：编译通过；所有语言文件是合法 JSON 且含新键，原有内容和编码不变。

## 任务 3：表格恢复（Opus 5.6）

设计：第 7 节全部（7.6 中页面改动除外）。**这是可行性关口。**

- 修改 `LocalizedDataGrid` 与 `AbpCrudPageBase`，新增 `TabStateKey` 参数和表格快照模型。
- 在测试项目中写最小的测试 `Renderer` 和假 JS 运行时，真实渲染表格。
- 不使用反射访问 Radzen 的更多私有成员（现有的 `pageSize` 除外）。

验收：设计第 10 节“表格组件测试”各条通过，另加 `AbpCrudPageBase` 的两条：有表格认领时只查一次，无表格认领时照旧查询。若无法做到只查询一次，停下来报告。

## 任务 4：布局、页签栏与开关界面（Opus 5.6）

设计：第 3 节、5、6.2、6.3、6.4、第 9 节。

- `TabPageBar.razor`；`MainLayout` 接入加载、激活、跳转处理、手机端暂停和页面键；`Routes.razor` 标记 `<NotFound>`；`LoginLayout` 清空存储。
- 页签标题取自 `IMenuManager.GetMainMenuAsync()`，按规范化路径建表。
- `ThemeSiderbar` 增加开关；切换时更新 Scoped 服务、写 Cookie、调用 `SetEnabledAsync`。
- `site.css` 增加页签栏样式和高度变量。
- 开始前阅读 `tasks/lessons.md`。

验收：编译通过；关闭状态下 DOM 与改动前一致（允许不产生元素的包装组件）；布局释放时注销全部订阅和处理函数。

## 任务 5：页面接入（Sonnet 5.6）

设计：7.6 与第 8 节两张表，逐行落实。

- 登记写在页面的 `OnInitialized` 中，保留原有调用。
- `User/List.razor.cs` 的 `OnInitialized` 未调用 `base`，保持原样，只加登记。
- 不改动表中未列出的页面。

验收：编译通过；两张表每一行都有对应改动或确认为“无需改动”。

## 任务 6：文档（Sonnet 5.6）

- `README.md`、`README_zh-CN.md`：如何开启、`Track` 用法、`TabStateKey`、多实例密钥、对 `AbpCrudPageBase` 子类的影响。
- `AGENTS.md`、`CLAUDE.md`：各加一条扩展点说明。
- `tasks/lessons.md`：追加 Radzen 表格恢复的几个陷阱。

验收：文档中的类型名、参数名与代码一致。

## 任务 7：实测（主会话）

按设计第 10 节“在示例应用里验证”逐条执行。发现的问题在此修复。

## 任务 8：最终 review（Opus 5.6，仅一次）

对全部未提交改动对照设计文档审查。主会话修复确认的问题后，重跑编译和全部测试，再在 VS 中启动示例。

---

## 自查：设计覆盖

| 设计章节 | 任务 |
|---|---|
| 3 用户行为 | 1（规则）、4（界面） |
| 4 开关 | 2、4 |
| 5 结构 | 1、4 |
| 6 保存与恢复 | 1（规则）、2（存储）、4（时机） |
| 7 表格恢复 | 3、5（7.6） |
| 8 接入清单 | 5 |
| 9 样式 | 4 |
| 10 测试 | 1、3、7 |
