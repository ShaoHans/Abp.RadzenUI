using Abp.RadzenUI.Application.Contracts.DataDictionaries;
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

namespace Abp.RadzenUI.Components.Pages.DataDictionary;

public partial class List
{
    [CascadingParameter]
    private TabPageContext? TabPage { get; set; }

    [Inject]
    protected IDataDictionaryTypeAppService TypeAppService { get; set; } = default!;

    [Inject]
    protected IDataDictionaryItemAppService ItemAppService { get; set; } = default!;

    [Inject]
    protected DialogService DialogService { get; set; } = default!;

    [Inject]
    protected new IUiNotificationService Notify { get; set; } = default!;

    [Inject]
    public IStringLocalizer<AbpRadzenUIResource> UL { get; set; } = default!;

    private RadzenDataGrid<DataDictionaryTypeDto> _typeGrid = default!;
    private IReadOnlyList<DataDictionaryTypeDto> _types = [];
    private int _typeTotalCount;
    private DataDictionaryTypeDto? _selectedType;
    private bool _isTypeLoading;
    private bool _hasTriggeredInitialTypeLoad;
    private string? _typeFilter;

    private RadzenDataGrid<DataDictionaryItemDto> _itemGrid = default!;
    private IReadOnlyList<DataDictionaryItemDto> _items = [];
    private int _itemTotalCount;
    private bool _isItemLoading;
    private bool _shouldLoadSelectedTypeItems;
    private string? _itemFilter;

    public bool HasCreatePermission { get; set; }
    public bool HasUpdatePermission { get; set; }
    public bool HasDeletePermission { get; set; }
    public bool CanManageSelectedType => _selectedType != null && CanManageType(_selectedType);
    public bool IsSelectedTypeReadOnly => _selectedType != null && !CanManageType(_selectedType);

    public List()
    {
        LocalizationResource = typeof(AbpRadzenUIResource);
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        TabPage?.Track("typeFilter", () => _typeFilter, v => _typeFilter = v);
    }

    protected override async Task OnInitializedAsync()
    {
        await SetPermissionsAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender && !_hasTriggeredInitialTypeLoad && _typeGrid is not null)
        {
            _hasTriggeredInitialTypeLoad = true;
            await _typeGrid.FirstPage(true);
            return;
        }

        if (!_shouldLoadSelectedTypeItems || _selectedType == null || _itemGrid is null)
        {
            return;
        }

        _shouldLoadSelectedTypeItems = false;
        await _itemGrid.FirstPage(true);
    }

    private async Task SetPermissionsAsync()
    {
        HasCreatePermission = await AuthorizationService.IsGrantedAsync(
            RadzenUIPermissions.DataDictionary.Create
        );
        HasUpdatePermission = await AuthorizationService.IsGrantedAsync(
            RadzenUIPermissions.DataDictionary.Update
        );
        HasDeletePermission = await AuthorizationService.IsGrantedAsync(
            RadzenUIPermissions.DataDictionary.Delete
        );
    }

    private async Task LoadTypesAsync(LoadDataArgs args)
    {
        _isTypeLoading = true;

        try
        {
            var result = await TypeAppService.GetListAsync(
                new GetDataDictionaryTypesInput
                {
                    Filter = _typeFilter,
                    Sorting = args.OrderBy,
                    SkipCount = args.Skip ?? 0,
                    MaxResultCount = args.Top ?? LocalizedDataGrid.DefaultPageSize,
                }
            );

            _types = result.Items.ToList();
            _typeTotalCount = (int)result.TotalCount;
            await SyncSelectedTypeAsync();
        }
        finally
        {
            _isTypeLoading = false;
        }
    }

    private async Task SearchTypesAsync()
    {
        if (_typeGrid is not null)
        {
            await _typeGrid.FirstPage(true);
        }
    }

    private async Task SelectTypeAsync(DataDictionaryTypeDto type)
    {
        if (_selectedType?.Id == type.Id)
        {
            return;
        }

        _selectedType = type;
        _itemFilter = null;
        _shouldLoadSelectedTypeItems = true;

        if (_itemGrid is not null)
        {
            await _itemGrid.FirstPage(true);
        }
    }

    private void OnTypeRowRender(RowRenderEventArgs<DataDictionaryTypeDto> args)
    {
        if (args.Data != null && _selectedType?.Id == args.Data.Id)
        {
            args.Attributes["style"] = "background-color: var(--rz-base-200);";
        }
    }

    private async Task SyncSelectedTypeAsync()
    {
        if (_types.Count == 0)
        {
            _selectedType = null;
            _typeTotalCount = 0;
            ClearItems();
            return;
        }

        var matchingType =
            _selectedType == null
                ? _types.FirstOrDefault()
                : _types.FirstOrDefault(x => x.Id == _selectedType.Id) ?? _types.FirstOrDefault();

        if (matchingType == null)
        {
            _selectedType = null;
            ClearItems();
            return;
        }

        var typeChanged = _selectedType?.Id != matchingType.Id;
        _selectedType = matchingType;
        _shouldLoadSelectedTypeItems = typeChanged || _items.Count == 0;

        if (_itemGrid is not null && _shouldLoadSelectedTypeItems)
        {
            _shouldLoadSelectedTypeItems = false;
            await _itemGrid.FirstPage(true);
        }
    }

    private void ClearItems()
    {
        _items = [];
        _itemTotalCount = 0;
        _isItemLoading = false;
        _shouldLoadSelectedTypeItems = false;
    }

    #region Type CRUD

    private const string EditKey = "edit";
    private const string DeleteKey = "delete";

    private IReadOnlyList<RowAction> BuildTypeRowActions(DataDictionaryTypeDto type)
    {
        return CanManageType(type) ? BuildEditDeleteActions() : [];
    }

    /// <summary>Items share their type's permissions, so one list serves every row.</summary>
    private IReadOnlyList<RowAction> ItemRowActions =>
        CanManageSelectedType ? BuildEditDeleteActions() : [];

    private List<RowAction> BuildEditDeleteActions()
    {
        var actions = new List<RowAction>();

        if (HasUpdatePermission)
        {
            actions.Add(new RowAction(EditKey, UL["Edit"], string.Empty, IsPrimary: true));
        }

        if (HasDeletePermission)
        {
            actions.Add(new RowAction(DeleteKey, UL["Delete"], "delete", Colors.Danger));
        }

        return actions;
    }

    private Task HandleTypeRowActionAsync(string key, DataDictionaryTypeDto type)
    {
        return key switch
        {
            EditKey => OpenEditTypeDialogAsync(type),
            DeleteKey => DeleteTypeAsync(type),
            _ => Task.CompletedTask,
        };
    }

    private Task HandleItemRowActionAsync(string key, DataDictionaryItemDto item)
    {
        return key switch
        {
            EditKey => OpenEditItemDialogAsync(item),
            DeleteKey => DeleteItemAsync(item),
            _ => Task.CompletedTask,
        };
    }

    private async Task OpenCreateTypeDialogAsync()
    {
        var dialogFromOption = new Models.DialogFromOption<CreateDataDictionaryTypeDto>
        {
            Model = new CreateDataDictionaryTypeDto(),
            OnSubmit = async model =>
            {
                try
                {
                    await TypeAppService.CreateAsync(model);
                    await Notify.Success(UL["SavedSuccessfully"]);
                    DialogService.Close(true);
                }
                catch (Exception ex)
                {
                    await HandleErrorAsync(ex);
                }
            },
            OnCancel = () => DialogService.Close(false),
        };

        var parameters = new Dictionary<string, object?>
        {
            { "DialogFromOption", dialogFromOption },
            { "CanEditShared", !CurrentTenant.IsAvailable },
        };

        var result = await DialogService.OpenAsync<CreateType>(
            L["DataDictionary:CreateType"],
            parameters,
            new DialogOptions { Draggable = true, Width = "600px" }
        );

        if (result is true)
        {
            await _typeGrid.Reload();
        }
    }

    private async Task OpenEditTypeDialogAsync(DataDictionaryTypeDto type)
    {
        var dialogFromOption = new Models.DialogFromOption<UpdateDataDictionaryTypeDto>
        {
            Model = new UpdateDataDictionaryTypeDto
            {
                IsShared = type.IsShared,
                Name = type.Name,
                Description = type.Description,
            },
            OnSubmit = async model =>
            {
                try
                {
                    await TypeAppService.UpdateAsync(type.Id, model);
                    await Notify.Success(UL["SavedSuccessfully"]);
                    DialogService.Close(true);
                }
                catch (Exception ex)
                {
                    await HandleErrorAsync(ex);
                }
            },
            OnCancel = () => DialogService.Close(false),
        };

        var parameters = new Dictionary<string, object?>
        {
            { "DialogFromOption", dialogFromOption },
            { "Code", type.Code },
            { "CanEditShared", !CurrentTenant.IsAvailable },
        };

        var result = await DialogService.OpenAsync<EditType>(
            L["DataDictionary:EditType"],
            parameters,
            new DialogOptions { Draggable = true, Width = "600px" }
        );

        if (result is true)
        {
            await _typeGrid.Reload();
        }
    }

    private async Task DeleteTypeAsync(DataDictionaryTypeDto type)
    {
        var confirmed = await DialogService.Confirm(
            L["DataDictionary:DeleteType.Confirm", type.Name],
            UL["AreYouSure"],
            new ConfirmOptions { OkButtonText = UL["Yes"], CancelButtonText = UL["Cancel"] }
        );

        if (confirmed == true)
        {
            try
            {
                await TypeAppService.DeleteAsync(type.Id);
                await Notify.Success(UL["DeletedSuccessfully"]);
                await _typeGrid.Reload();
            }
            catch (Exception ex)
            {
                await HandleErrorAsync(ex);
            }
        }
    }

    #endregion

    #region Item CRUD

    private async Task LoadItemsAsync(LoadDataArgs args)
    {
        if (_selectedType == null)
        {
            ClearItems();
            return;
        }

        _isItemLoading = true;

        try
        {
            var input = new GetDataDictionaryItemsInput
            {
                DataDictionaryTypeId = _selectedType.Id,
                Filter = _itemFilter,
                Sorting = args.OrderBy,
                SkipCount = args.Skip ?? 0,
                MaxResultCount = args.Top ?? LocalizedDataGrid.DefaultPageSize,
            };

            var result = await ItemAppService.GetListAsync(input);
            _items = result.Items;
            _itemTotalCount = (int)result.TotalCount;
        }
        finally
        {
            _isItemLoading = false;
        }
    }

    private async Task SearchItemsAsync()
    {
        if (_itemGrid is not null)
        {
            await _itemGrid.FirstPage(true);
        }
    }

    private async Task OpenCreateItemDialogAsync()
    {
        if (_selectedType == null)
            return;

        var typeDisplayText = $"{_selectedType.Code} - {_selectedType.Name}";

        var dialogFromOption = new Models.DialogFromOption<CreateDataDictionaryItemDto>
        {
            Model = new CreateDataDictionaryItemDto
            {
                DataDictionaryTypeId = _selectedType.Id,
                Sort = 0,
            },
            OnSubmit = async model =>
            {
                try
                {
                    await ItemAppService.CreateAsync(model);
                    await Notify.Success(UL["SavedSuccessfully"]);
                    DialogService.Close(true);
                }
                catch (Exception ex)
                {
                    await HandleErrorAsync(ex);
                }
            },
            OnCancel = () => DialogService.Close(false),
        };

        var parameters = new Dictionary<string, object?>
        {
            { "DialogFromOption", dialogFromOption },
            { "TypeDisplayText", typeDisplayText },
        };

        var result = await DialogService.OpenAsync<CreateItem>(
            L["DataDictionary:CreateItem"],
            parameters,
            new DialogOptions { Draggable = true, Width = "600px" }
        );

        if (result is true)
        {
            await _itemGrid.Reload();
        }
    }

    private async Task OpenEditItemDialogAsync(DataDictionaryItemDto item)
    {
        var typeDisplayText =
            _selectedType == null ? string.Empty : $"{_selectedType.Code} - {_selectedType.Name}";

        var dialogFromOption = new Models.DialogFromOption<UpdateDataDictionaryItemDto>
        {
            Model = new UpdateDataDictionaryItemDto
            {
                Name = item.Name,
                Sort = item.Sort,
                IsActive = item.IsActive,
                Description = item.Description,
            },
            OnSubmit = async model =>
            {
                try
                {
                    await ItemAppService.UpdateAsync(item.Id, model);
                    await Notify.Success(UL["SavedSuccessfully"]);
                    DialogService.Close(true);
                }
                catch (Exception ex)
                {
                    await HandleErrorAsync(ex);
                }
            },
            OnCancel = () => DialogService.Close(false),
        };

        var parameters = new Dictionary<string, object?>
        {
            { "DialogFromOption", dialogFromOption },
            { "TypeDisplayText", typeDisplayText },
            { "Code", item.Code },
        };

        var result = await DialogService.OpenAsync<EditItem>(
            L["DataDictionary:EditItem"],
            parameters,
            new DialogOptions { Draggable = true, Width = "600px" }
        );

        if (result is true)
        {
            await _itemGrid.Reload();
        }
    }

    private async Task DeleteItemAsync(DataDictionaryItemDto item)
    {
        var confirmed = await DialogService.Confirm(
            L["DataDictionary:DeleteItem.Confirm", item.Name],
            UL["AreYouSure"],
            new ConfirmOptions { OkButtonText = UL["Yes"], CancelButtonText = UL["Cancel"] }
        );

        if (confirmed == true)
        {
            try
            {
                await ItemAppService.DeleteAsync(item.Id);
                await Notify.Success(UL["DeletedSuccessfully"]);
                await _itemGrid.Reload();
            }
            catch (Exception ex)
            {
                await HandleErrorAsync(ex);
            }
        }
    }

    private async Task ToggleItemActiveAsync(DataDictionaryItemDto item)
    {
        try
        {
            await ItemAppService.ToggleActiveAsync(item.Id);
            await _itemGrid.Reload();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    #endregion

    private bool CanManageType(DataDictionaryTypeDto type)
    {
        return !CurrentTenant.IsAvailable || !type.IsShared;
    }
}
