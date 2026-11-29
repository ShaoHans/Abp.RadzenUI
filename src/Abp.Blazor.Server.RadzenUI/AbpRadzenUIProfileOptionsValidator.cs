using Abp.RadzenUI.ObjectExtending;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;

namespace Abp.RadzenUI;

/// <summary>
/// 启动时校验宿主追加的账户页 tab：组件类型、名称非空/URL 安全/不重复。
/// 放在 Blazor 层是因为 Domain.Shared 引用不到 IComponent；配错时启动即失败，而不是等到渲染时整个账户页打不开。
/// </summary>
public class AbpRadzenUIProfileOptionsValidator : IValidateOptions<AbpRadzenUIProfileOptions>
{
    /// <summary>内置 tab 的 URL 片段名，顺序即 tab 顺序。</summary>
    public static readonly string[] BuiltInTabNames = ["ChangePassword", "PersonalInfo", "Avatar"];

    public ValidateOptionsResult Validate(string? name, AbpRadzenUIProfileOptions options)
    {
        List<string> errors = [];
        HashSet<string> names = new(BuiltInTabNames, StringComparer.OrdinalIgnoreCase);
        foreach (var tab in options.Tabs)
        {
            if (string.IsNullOrWhiteSpace(tab.Name) || Uri.EscapeDataString(tab.Name) != tab.Name)
            {
                errors.Add($"Profile tab name '{tab.Name}' must be non-empty and URL-safe (it is used as the #fragment).");
            }
            else if (!names.Add(tab.Name))
            {
                errors.Add($"Profile tab name '{tab.Name}' is duplicated or conflicts with a built-in tab ({string.Join(", ", BuiltInTabNames)}).");
            }

            if (tab.ComponentType == null || !typeof(IComponent).IsAssignableFrom(tab.ComponentType))
            {
                errors.Add($"Profile tab '{tab.Name}': {tab.ComponentType?.FullName ?? "null"} is not a Blazor component (IComponent).");
            }

            if (tab.DisplayName == null)
            {
                errors.Add($"Profile tab '{tab.Name}' must have a DisplayName.");
            }
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
