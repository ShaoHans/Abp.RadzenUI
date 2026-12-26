using System.Globalization;
using Abp.RadzenUI.Application.Contracts.LocalizationTexts;
using Abp.RadzenUI.Components.Shared;
using Abp.RadzenUI.Features.TabPages;
using Abp.RadzenUI.Localization;
using Abp.RadzenUI.Permissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Radzen;
using Radzen.Blazor;
using Volo.Abp.AspNetCore.Components.Notifications;

namespace Abp.RadzenUI.Components.Pages.Localization;

public partial class List
{
    [CascadingParameter]
    private TabPageContext? TabPage { get; set; }

    [Inject]
    protected ILocalizationTextAppService LocalizationTextAppService { get; set; } = default!;

    [Inject]
    protected DialogService DialogService { get; set; } = default!;

    [Inject]
    protected new IUiNotificationService Notify { get; set; } = default!;

    [Inject]
    public IStringLocalizer<AbpRadzenUIResource> UL { get; set; } = default!;

    private RadzenDataGrid<LocalizationTextItemDto> _grid = default!;
    private IReadOnlyList<LocalizationTextItemDto> _items = [];
    private int _totalCount;
    private bool _isLoading;
    private bool _hasTriggeredInitialLoad;

    private IReadOnlyList<LocalizationResourceInfoDto> _resources = [];
    private IReadOnlyList<LocalizationCultureDto> _cultures = [];
    private string? _selectedResource;
    private string? _selectedCulture;
    private string? _filter;
    private bool _onlyOverridden;

    private IReadOnlyList<RowAction> RowActions =>
        HasEditPermission ? [new RowAction("edit", UL["Edit"], string.Empty, IsPrimary: true)] : [];

    public bool HasEditPermission { get; set; }
    public bool HasDeletePermission { get; set; }
    public bool CanQuery => !string.IsNullOrEmpty(_selectedResource) && !string.IsNullOrEmpty(_selectedCulture);

    public List()
    {
        LocalizationResource = typeof(AbpRadzenUIResource);
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        TabPage?.Track("resource", () => _selectedResource, v => _selectedResource = v);
        TabPage?.Track("culture", () => _selectedCulture, v => _selectedCulture = v);
        TabPage?.Track("onlyOverridden", () => _onlyOverridden, v => _onlyOverridden = v);
        TabPage?.Track("filter", () => _filter, v => _filter = v);
    }

    protected override async Task OnInitializedAsync()
    {
        await SetPermissionsAsync();

        _resources = (await LocalizationTextAppService.GetResourcesAsync()).Items;
        _cultures = (await LocalizationTextAppService.GetCulturesAsync()).Items;

        // Keep what the tab page restored, as long as it is still offered.
        if (!_resources.Any(r => r.Name == _selectedResource))
        {
            _selectedResource = _resources.FirstOrDefault()?.Name;
        }

        if (!_cultures.Any(c => c.CultureName == _selectedCulture))
        {
            _selectedCulture = ResolveDefaultCulture();
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The initial resource/culture come from an async load in OnInitializedAsync, so the very
        // first render can happen before CanQuery is true. Trigger the initial load on whichever
        // render CanQuery first becomes true (not only firstRender).
        if (!_hasTriggeredInitialLoad && _grid is not null && CanQuery)
        {
            _hasTriggeredInitialLoad = true;
            // Not FirstPage(true): this can be after the first render, and would drop the page the tab page restored.
            await _grid.Reload();
        }
    }

    private string? ResolveDefaultCulture()
    {
        var current = CultureInfo.CurrentUICulture.Name;
        return _cultures.Any(c => c.CultureName == current)
            ? current
            : _cultures.FirstOrDefault()?.CultureName;
    }

    private async Task SetPermissionsAsync()
    {
        HasEditPermission = await AuthorizationService.IsGrantedAsync(RadzenUIPermissions.Localization.Edit);
        HasDeletePermission = await AuthorizationService.IsGrantedAsync(RadzenUIPermissions.Localization.Delete);
    }

    private async Task ReloadAsync()
    {
        if (_grid is not null && CanQuery)
        {
            await _grid.FirstPage(true);
        }
    }

    private async Task LoadDataAsync(LoadDataArgs args)
    {
        if (!CanQuery)
        {
            _items = [];
            _totalCount = 0;
            return;
        }

        _isLoading = true;
        try
        {
            var result = await LocalizationTextAppService.GetListAsync(
                new GetLocalizationTextsInput
                {
                    ResourceName = _selectedResource!,
                    CultureName = _selectedCulture!,
                    Filter = _filter,
                    OnlyOverridden = _onlyOverridden,
                    Sorting = args.OrderBy,
                    SkipCount = args.Skip ?? 0,
                    MaxResultCount = args.Top ?? LocalizedDataGrid.DefaultPageSize,
                });

            _items = result.Items;
            _totalCount = (int)result.TotalCount;
        }
        finally
        {
            _isLoading = false;
        }
    }

    private async Task OpenEditDialogAsync(LocalizationTextItemDto item)
    {
        var parameters = new Dictionary<string, object?>
        {
            { nameof(EditLocalizationTextDialog.Item), item },
            { nameof(EditLocalizationTextDialog.CanReset), HasDeletePermission && item.IsOverridden },
        };

        var result = await DialogService.OpenAsync<EditLocalizationTextDialog>(
            L["Localization:EditText"],
            parameters,
            new DialogOptions { Draggable = true, Width = "600px" });

        if (result is not EditLocalizationTextDialog.EditResult editResult)
        {
            return;
        }

        try
        {
            if (editResult.Reset)
            {
                await LocalizationTextAppService.ResetAsync(new ResetLocalizationTextDto
                {
                    ResourceName = item.ResourceName,
                    CultureName = item.CultureName,
                    Key = item.Key,
                });
                await Notify.Success(UL["Localization:ResetSuccessfully"]);
            }
            else
            {
                await LocalizationTextAppService.SaveAsync(new SaveLocalizationTextDto
                {
                    ResourceName = item.ResourceName,
                    CultureName = item.CultureName,
                    Key = item.Key,
                    Value = editResult.Value ?? string.Empty,
                });
                await Notify.Success(UL["SavedSuccessfully"]);
            }

            await _grid.Reload();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }
}
