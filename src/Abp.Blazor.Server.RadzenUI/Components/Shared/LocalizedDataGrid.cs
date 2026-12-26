using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Abp.RadzenUI.Features.TabPages;
using Abp.RadzenUI.Infrastructure.Services;
using Abp.RadzenUI.Infrastructure.Utils;
using Abp.RadzenUI.Localization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Radzen;
using Radzen.Blazor;

namespace Abp.RadzenUI.Components.Shared;

/// <summary>What all <see cref="LocalizedDataGrid{TItem}"/> share, usable without naming a TItem.</summary>
public static class LocalizedDataGrid
{
    /// <summary>The page size of every list until the user picks one.</summary>
    public static int DefaultPageSize { get; } = 10;

    /// <summary>The page sizes every list offers. Keep to it: the picked size is shared by all lists.</summary>
    public static IReadOnlyList<int> DefaultPageSizeOptions { get; } = Array.AsReadOnly([10, 20, 30, 50, 100]);
}

/// <summary>
/// Localization override for RadzenDataGrid. A paged grid also reads and writes the page size
/// cookie that is shared by all lists. Inside a tab page it saves and restores its filters, sorting and page.
/// </summary>
/// <typeparam name="TItem">Data type of table records.</typeparam>
[CascadingTypeParameter(nameof(TItem))]
public class LocalizedDataGrid<TItem>
    : RadzenDataGrid<TItem> where TItem : notnull
{
    // Where Radzen keeps the size picked in the pager. It survives the re-renders of the page, unlike
    // the PageSize parameter, and there is no public way to set it before the first render.
    private static readonly FieldInfo? PickedPageSize = typeof(PagedDataBoundComponent<TItem>)
        .GetField("pageSize", BindingFlags.Instance | BindingFlags.NonPublic);

    private bool _defaultPageSizeSet;
    private bool _settingParameters;
    private bool _checkFirstPage;
    private int? _appliedPageSize;

    // Null when the grid does not take part in the tab pages.
    private string? _claimedKey;
    private string? _snapshot;
    // From claiming a snapshot until the query with the restored state. Nothing else may query meanwhile.
    private bool _restoring;
    private bool _capturing;
    private bool _handlesOwnSettings;
    private bool _disposed;

    // After restoring, until the page's own first query was seen: that one asks for the first page and
    // may arrive last. Rows that changed more often than this grid has queried did not come from the grid.
    private bool _watchesRows;
    private int _runningQueries;
    private int _finishedQueries;
    private int _rowChanges;

    public LocalizedDataGrid()
    {
        // Radzen defaults the pager's page-size dropdown to InputSize.Medium, and
        // Density.Compact only shrinks the page buttons - next to them the dropdown
        // looks oversized. Default it to Small to match the compact list style.
        // Set in the constructor (not OnInitialized) so an explicit
        // PagerInputSize from a page still wins.
        PagerInputSize = InputSize.Small;

        // Every list uses the compact density (smaller rows and pager buttons);
        // defaulting it here keeps dialogs and new grids from falling back to the
        // large Radzen default. Still overridable per page.
        Density = Density.Compact;

        // Every paged list offers the same page sizes, as the picked one is shared by all of them.
        // Overridable per page; PageSizeOptions="null" hides the selector and stops following it.
        PageSizeOptions = LocalizedDataGrid.DefaultPageSizeOptions;
    }

    [Inject]
    private IStringLocalizer<AbpRadzenUIResource> L { get; set; } = default!;

    // The circuit's value: HttpContext keeps the cookies the circuit connected with.
    [Inject]
    private GridPageSizePreferenceService PageSizePreference { get; set; } = default!;

    [Inject]
    private IHttpContextAccessor HttpContextAccessor { get; set; } = default!;

    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    [Inject]
    private ILogger<LocalizedDataGrid<TItem>> Logger { get; set; } = default!;

    [CascadingParameter]
    private TabPageContext? TabPage { get; set; }

    /// <summary>
    /// The key the tab page saves this grid's filters, sorting and page under. Null (default) uses the
    /// type name of <typeparamref name="TItem"/>, so give grids of the same type on one page different keys.
    /// Empty opts out: use it for detail grids, whose rows depend on another selection.
    /// </summary>
    [Parameter]
    public string? TabStateKey { get; set; }

    // Without paging or a selector there is nothing to share.
    private bool SharesPageSize => AllowPaging && PageSizeOptions?.Any() == true;

    private int? SharedPageSize =>
        PageSizePreference.PageSize ?? AbpRadzenUICookieHelper.GetPageSizeCookie(HttpContextAccessor.HttpContext);

    public override Task SetParametersAsync(ParameterView parameters)
    {
        // Radzen also calls OnPageSizeChanged for the parameter; only the pager is the user's choice.
        _settingParameters = true;
        var rows = Data;
        try
        {
            if (!_defaultPageSizeSet)
            {
                // Not in the constructor: Radzen's setter needs the render handle. A PageSize of the page still wins.
                _defaultPageSizeSet = true;
                PageSize = LocalizedDataGrid.DefaultPageSize;
                _handlesOwnSettings = parameters.TryGetValue<object>(nameof(Settings), out _)
                    || parameters.TryGetValue<object>(nameof(SettingsChanged), out _)
                    || parameters.TryGetValue<object>(nameof(LoadSettings), out _);
            }

            return base.SetParametersAsync(parameters);
        }
        finally
        {
            _settingParameters = false;

            if (_watchesRows)
            {
                if (!ReferenceEquals(rows, Data))
                {
                    _rowChanges++;
                }

                WatchLoadData();
            }
        }
    }

    protected override async Task OnPageSizeChanged(int value)
    {
        if (_settingParameters || !SharesPageSize)
        {
            await base.OnPageSizeChanged(value);
            return;
        }

        PageSizePreference.PageSize = _appliedPageSize = value;
        var reload = base.OnPageSizeChanged(value);

        try
        {
            await Js.InvokeVoidAsync(
                "abpRadzenCookie.set",
                AbpRadzenUICookieHelper.PageSizeKey,
                value.ToString(CultureInfo.InvariantCulture),
                3650
            );
        }
        catch (JSDisconnectedException)
        {
            // The browser is gone, there is nowhere to write to.
        }

        await reload;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && _claimedKey is not null)
        {
            // Not earlier: Radzen leaves out the first query when settings were saved before it.
            // Without a receiver, as saving must not render the page.
            SettingsChanged = new EventCallback<DataGridSettings>(null, (Action<DataGridSettings>)(_ => NotifyTabPage()));
        }

        var rendered = base.OnAfterRenderAsync(firstRender);

        // The columns are registered by now. A hidden grid does not query, and loses its page when it is shown.
        if (_restoring && Visible)
        {
            await Task.WhenAll(rendered, RestoreAsync());
        }
        else
        {
            await rendered;
        }

        if (AreRowsOverwritten)
        {
            _watchesRows = false;
            // AbpCrudPageBase takes the mark and leaves the first query to the grid.
            if (TabPage!.TakeGridRestored(_claimedKey!))
            {
                await Reload();
            }
        }

        if (firstRender && _appliedPageSize is not null)
        {
            // Radzen ignores PageSize changes until the second render, which would leave the restored size stuck.
            StateHasChanged();
        }

        // Another list on the same page changed it.
        if (SharesPageSize && SharedPageSize is { } shared && shared != _appliedPageSize && PageSizeOptions!.Contains(shared))
        {
            _appliedPageSize = shared;
            PickedPageSize?.SetValue(this, shared);
            await FirstPage(true);
            StateHasChanged();
        }
        // The page queried before the grid existed, and with another size than the grid's.
        else if (_checkFirstPage && Count > 0 && Data is { } data)
        {
            _checkFirstPage = false;

            if (data.Count() != Math.Min(Count, PageSize))
            {
                await Reload();
            }
        }
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();

        ClaimTabState();

        // A restored grid runs its own first query, and its last page may well be shorter than the page size.
        _checkFirstPage = SharesPageSize && LoadData.HasDelegate && !_restoring;

        if (SharesPageSize && SharedPageSize is { } saved && PageSizeOptions!.Contains(saved))
        {
            _appliedPageSize = saved;
            PickedPageSize?.SetValue(this, saved);
        }

        Responsive = true;

        this.EmptyText = L["DataGrid.EmptyText"];
        this.ApplyFilterText = L["DataGrid:Filter.Apply"];
        this.ClearFilterText = L["DataGrid:Filter.Clear"];
        this.FilterText = L["DataGrid:Filter.Filter"];
        this.EqualsText = L["DataGrid:Filter.Equals"];
        this.NotEqualsText = L["DataGrid:Filter.NotEquals"];
        this.EnumFilterSelectText = L["DataGrid:Filter.Select"];
        this.AndOperatorText = L["DataGrid:Filter.And"];
        this.OrOperatorText = L["DataGrid:Filter.Or"];
        this.ContainsText = L["DataGrid:Filter.Contains"];
        this.DoesNotContainText = L["DataGrid:Filter.DoesNotContain"];
        this.StartsWithText = L["DataGrid:Filter.StartsWith"];
        this.EndsWithText = L["DataGrid:Filter.EndsWith"];
        this.IsNullText = L["DataGrid:Filter.IsNull"];
        this.IsNotNullText = L["DataGrid:Filter.IsNotNull"];
        this.IsEmptyText = L["DataGrid:Filter.IsEmpty"];
        this.IsNotEmptyText = L["DataGrid:Filter.IsNotEmpty"];
        this.LessThanText = L["DataGrid:Filter.LessThan"];
        this.LessThanOrEqualsText = L["DataGrid:Filter.LessThanOrEquals"];
        this.GreaterThanText = L["DataGrid:Filter.GreaterThan"];
        this.GreaterThanOrEqualsText = L["DataGrid:Filter.GreaterThanOrEquals"];
        this.CustomText = L["DataGrid:Filter.Custom"];

        this.PageSizeText = L["DataGrid:Pager.PageSize"];
        this.FirstPageTitle = L["DataGrid:Pager.FirstPageTitle"];
        this.LastPageTitle = L["DataGrid:Pager.LastPageTitle"];
        this.NextPageTitle = L["DataGrid:Pager.NextPageTitle"];
        this.PrevPageTitle = L["DataGrid:Pager.PrevPageTitle"];
        this.PrevPageAriaLabel = L["DataGrid:Pager.PrevPageAriaLabel"];
        this.LastPageAriaLabel = L["DataGrid:Pager.LastPageAriaLabel"];
        this.PageTitleFormat = L["DataGrid:Pager.PageTitleFormat"];
        this.PageAriaLabelFormat = L["DataGrid:Pager.PageAriaLabelFormat"];
        this.PagingSummaryFormat = L["DataGrid:Pager.PagingSummaryFormat"];
        this.FirstPageAriaLabel = L["DataGrid:Pager.FirstPageAriaLabel"];
    }

    public override async Task Reload()
    {
        // Also swallows the FirstPage(true) pages call on their first render.
        if (_restoring)
        {
            return;
        }

        await base.Reload();
        NotifyTabPage();
    }

    public override bool SetColumnFilterValueFromSettings(
        RadzenDataGridColumn<TItem> gridColumn, DataGridColumnSettings columnSettings, bool isFirst)
    {
        if (_restoring)
        {
            if (isFirst)
            {
                columnSettings.FilterValue = ReadFilterValue(columnSettings.FilterValue, gridColumn.FilterPropertyType);
            }
            else
            {
                columnSettings.SecondFilterValue = ReadFilterValue(columnSettings.SecondFilterValue, gridColumn.FilterPropertyType);
            }
        }

        return base.SetColumnFilterValueFromSettings(gridColumn, columnSettings, isFirst);
    }

    public override void Dispose()
    {
        _disposed = true;
        base.Dispose();
    }

    private void ClaimTabState()
    {
        var key = TabStateKey ?? typeof(TItem).Name;
        if (TabPage is null || key.Length == 0 || _handlesOwnSettings)
        {
            return;
        }

        // Also while tab pages are off: they can be turned on with this page open.
        _claimedKey = key;
        _snapshot = TabPage.ClaimGrid(key, CaptureTabState);
        _restoring = _snapshot is not null;
    }

    /// <summary>Null keeps the previous snapshot: nothing to capture yet, or the columns are already gone.</summary>
    private string? CaptureTabState()
    {
        if (_restoring || _disposed || !SettingsChanged.HasDelegate)
        {
            return null;
        }

        _capturing = true;
        try
        {
            SaveSettings();
        }
        finally
        {
            _capturing = false;
        }

        return TabPageGridSnapshot.Serialize(Settings!);
    }

    private void NotifyTabPage()
    {
        if (_claimedKey is not null && !_restoring && !_capturing)
        {
            TabPage!.NotifyGridChanged();
        }
    }

    private async Task RestoreAsync()
    {
        SaveSettings();
        var initial = Settings!;
        initial.PageSize = null;

        try
        {
            var snapshot = TabPageGridSnapshot.Deserialize(_snapshot!);
            // Clear the initial sorting first, or it would stay in front of the restored one.
            await ApplySettingsAsync(new TabPageGridSnapshot().ToSettings(initial, PageSize));
            await ApplySettingsAsync(snapshot.ToSettings(initial, PageSize));
            await QueryRestoredAsync();
        }
        catch (Exception ex) when (!_disposed)
        {
            Logger.LogWarning(ex, "Failed to restore the grid {Key}.", _claimedKey);
            TabPage!.DiscardGridSnapshot(_claimedKey!);
            // Not Reset(): it also drops the SortOrder set by the page, which then queries once more.
            await ApplySettingsAsync(initial);
            await QueryRestoredAsync();
        }
    }

    /// <summary>Only applies them: <see cref="Reload"/> does nothing while restoring.</summary>
    private Task ApplySettingsAsync(DataGridSettings settings)
    {
        _restoring = true;
        Settings = settings;
        return ReloadSettings(true);
    }

    private async Task QueryRestoredAsync()
    {
        _restoring = false;
        if (!_watchesRows)
        {
            _watchesRows = true;
            WatchLoadData();
        }

        // Radzen computes it with the PageSize parameter, not with the picked size.
        skip = CurrentPage * PageSize;
        await Reload();

        // Lets the page pass the new Count first: its render can still be queued here.
        await Task.Yield();

        // Radzen leaves a page that no longer exists, unless there is no data at all.
        if (!_disposed && Count == 0 && CurrentPage > 0)
        {
            skip = 0;
            CurrentPage = 0;
            // Not saved right away: the query may just have failed, and a browser refresh can still get the page back.
            CalculatePager();
        }
    }

    private bool AreRowsOverwritten => _watchesRows && !_disposed && _runningQueries == 0 && _rowChanges > _finishedQueries;

    /// <summary>Counts the queries of this grid. The page passes its own callback again with each render.</summary>
    private void WatchLoadData()
    {
        var loadData = LoadData;
        if (!loadData.HasDelegate)
        {
            return;
        }

        LoadData = new EventCallback<LoadDataArgs>(null, async (LoadDataArgs args) =>
        {
            _runningQueries++;
            try
            {
                await loadData.InvokeAsync(args);
            }
            finally
            {
                _ = FinishQueryAsync();
            }
        });
    }

    private async Task FinishQueryAsync()
    {
        // The render that passes the new rows can still be queued.
        await Task.Yield();
        _runningQueries--;
        _finishedQueries++;

        if (AreRowsOverwritten)
        {
            StateHasChanged();
        }
    }

    /// <summary>Radzen cannot read a list for a single-valued column, nor every type.</summary>
    private static object? ReadFilterValue(object? value, Type? type)
    {
        if (value is not JsonElement json || type is null)
        {
            return value;
        }

        var isListType = type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);
        if (json.ValueKind == JsonValueKind.Array)
        {
            return json.Deserialize(isListType ? type : typeof(List<>).MakeGenericType(type));
        }

        return isListType ? value : json.Deserialize(type);
    }
}
