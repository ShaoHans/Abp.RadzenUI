using Volo.Abp.Localization;

namespace Abp.RadzenUI.ObjectExtending;

/// <summary>
/// 宿主追加到账户页（/account/manage）的 tab，排在内置 tab 之后。
/// <see cref="Name"/> 用作 URL 片段（#Name），不能与内置的 ChangePassword / PersonalInfo / Avatar 重名。
/// <see cref="ComponentType"/> 必须是 Blazor 组件（IComponent）。
/// </summary>
public class AbpRadzenUIProfileTab
{
    public AbpRadzenUIProfileTab(string name, ILocalizableString displayName, Type componentType)
    {
        Name = name;
        DisplayName = displayName;
        ComponentType = componentType;
    }

    public string Name { get; }

    public ILocalizableString DisplayName { get; }

    public Type ComponentType { get; }
}
