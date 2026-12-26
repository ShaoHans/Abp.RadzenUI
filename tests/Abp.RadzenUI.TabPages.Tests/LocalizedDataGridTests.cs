using System.Text.Json;
using Abp.RadzenUI.Components.Shared;
using Abp.RadzenUI.Features.TabPages;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Radzen;
using Radzen.Blazor;
using Xunit;

namespace Abp.RadzenUI.TabPages.Tests;

public class LocalizedDataGridTests : GridTestBase
{
    private static readonly Guid OwnerId = Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff");

    private readonly List<Query> _queries = [];
    private ListPage _page = default!;
    private int _total = 100;
    private bool _asyncLoad;
    private Exception? _loadFailure;
    private List<Row>? _initialData = [];
    private Dictionary<string, object?> _gridParameters = [];
    private Action<RenderTreeBuilder, string> _configureColumn = (_, _) => { };
    private Func<ListPage, Task>? _afterFirstRender;

    public LocalizedDataGridTests() =>
        Page = builder =>
        {
            builder.OpenComponent<ListPage>(0);
            builder.AddComponentParameter(1, nameof(ListPage.Test), this);
            builder.CloseComponent();
        };

    private LocalizedDataGrid<Row> Grid => _page.Grid!;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Filter_sort_and_page_are_restored_with_one_query(bool roundTrips, bool hasInitialData)
    {
        UseRoundTrips(roundTrips);
        _asyncLoad = roundTrips;
        _initialData = hasInitialData ? [] : null;
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await SortDescendingAsync("CreatedAt");
        await GoToPageAsync(2);
        var last = _queries[^1];

        await LeaveAndReturnAsync();

        var query = Assert.Single(_queries);
        Assert.Equal((20, 10), (query.Skip, query.Top));
        Assert.Contains("CreatedAt", query.OrderBy);
        Assert.EndsWith("desc", query.OrderBy);
        Assert.Contains("abc", query.Filter);
        Assert.Equal(last, query);
        Assert.Equal(2, Grid.CurrentPage);
    }

    [Fact]
    public async Task State_survives_a_browser_refresh()
    {
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoToPageAsync(3);
        var last = _queries[^1];
        _queries.Clear();

        // 没有离开页面，只有表格自己触发的保存。
        await UseManagerAsync(enabled: true);
        await GoAsync("/list");

        Assert.Equal(last, Assert.Single(_queries));
    }

    [Theory]
    [InlineData("Name", "a\"中")]
    [InlineData("Status", Status.Open)]
    [InlineData("Status", Status.Closed)]
    [InlineData("OptionalStatus", Status.Open)]
    [InlineData("Amount", 1.5)]
    public async Task Filter_values_keep_their_type(string column, object value) =>
        await AssertFilterRoundTripAsync(column, value is double number ? (decimal)number : value);

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public async Task Date_filter_does_not_shift(DateTimeKind kind)
    {
        var value = DateTime.SpecifyKind(new DateTime(2026, 3, 1, 23, 30, 0), kind);
        await AssertFilterRoundTripAsync("CreatedAt", value);

        var restored = Assert.IsType<DateTime>(_page.Columns["CreatedAt"].GetFilterValue());
        Assert.Equal((value, kind), (restored, restored.Kind));
    }

    [Fact]
    public async Task Guid_filter_is_restored() => await AssertFilterRoundTripAsync("OwnerId", OwnerId);

    [Fact]
    public async Task List_filter_on_a_single_valued_column_is_restored() =>
        await AssertFilterRoundTripAsync("Status", new List<Status> { Status.Open, Status.Closed }, FilterOperator.In);

    [Fact]
    public async Task Second_filter_and_operators_are_restored()
    {
        await OpenAsync();
        await Renderer.RunAsync(async () =>
        {
            var name = _page.Columns["Name"];
            name.SetFilterOperator(FilterOperator.StartsWith);
            name.SetFilterValue("a");
            name.SetSecondFilterOperator(FilterOperator.EndsWith);
            name.SetFilterValue("z", isFirst: false);
            name.SetLogicalFilterOperator(LogicalFilterOperator.Or);
            _page.Columns["CreatedAt"].SetFilterOperator(FilterOperator.IsNull);
            await Grid.Reload();
        });
        var last = _queries[^1];
        Assert.Contains("CreatedAt", last.Filter);

        await LeaveAndReturnAsync();

        Assert.Equal(last, Assert.Single(_queries));
    }

    [Fact]
    public async Task Page_size_of_50_is_used_for_the_offset()
    {
        PageSize.PageSize = 50;
        _total = 500;
        await OpenAsync();
        await GoToPageAsync(2);

        await LeaveAndReturnAsync();

        var query = Assert.Single(_queries);
        Assert.Equal((100, 50), (query.Skip, query.Top));
    }

    [Theory]
    [InlineData(10, 3, 50, 0, 0)]
    [InlineData(10, 12, 50, 100, 2)]
    [InlineData(50, 2, 10, 100, 10)]
    public async Task Page_is_converted_when_the_page_size_changed_meanwhile(int before, int page, int after, int skip, int newPage)
    {
        PageSize.PageSize = before;
        _total = 500;
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoToPageAsync(page);

        await GoAsync("/other");
        PageSize.PageSize = after;
        _queries.Clear();
        await GoAsync("/list");

        var query = Assert.Single(_queries);
        Assert.Equal((skip, after), (query.Skip, query.Top));
        Assert.Equal(newPage, Grid.CurrentPage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Short_last_page_is_queried_once(bool roundTrips)
    {
        UseRoundTrips(roundTrips);
        _asyncLoad = roundTrips;
        _total = 23;
        await OpenAsync();
        await GoToPageAsync(2);

        await LeaveAndReturnAsync();
        // 之后的渲染也不再补查。
        await Renderer.RunAsync(_page.RefreshAsync);

        var query = Assert.Single(_queries);
        Assert.Equal((20, 10), (query.Skip, query.Top));
        Assert.Equal(3, Grid.Data!.Count());
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(15, false)]
    [InlineData(5, false)]
    [InlineData(20, true)]
    [InlineData(15, true)]
    [InlineData(5, true)]
    public async Task Shrunken_data_falls_back_to_an_existing_page(int total, bool asyncLoad)
    {
        // Radzen 据此后退的行数和总数由页面重新渲染带来，同步确认时渲染会排在它检查之后。
        UseRoundTrips(true);
        _asyncLoad = asyncLoad;
        await OpenAsync();
        await GoToPageAsync(2);

        await GoAsync("/other");
        _total = total;
        _queries.Clear();
        await GoAsync("/list");

        Assert.Equal(20, _queries[0].Skip);
        Assert.Equal((total - 1) / 10, Grid.CurrentPage);
        Assert.NotEmpty(Grid.Data!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Empty_data_falls_back_to_the_first_page(bool roundTrips)
    {
        UseRoundTrips(roundTrips);
        _asyncLoad = roundTrips;
        await OpenAsync();
        await GoToPageAsync(2);

        await GoAsync("/other");
        _total = 0;
        _queries.Clear();
        await GoAsync("/list");

        Assert.Single(_queries);
        Assert.Equal(0, Grid.CurrentPage);
        Assert.Empty(Grid.Data!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task First_page_call_of_the_page_does_not_disturb_the_restore(bool roundTrips)
    {
        UseRoundTrips(roundTrips);
        _asyncLoad = roundTrips;
        _afterFirstRender = page => page.Grid!.FirstPage(true);
        await OpenAsync();
        Assert.Single(_queries);
        await GoToPageAsync(2);

        await LeaveAndReturnAsync();

        Assert.Equal(20, Assert.Single(_queries).Skip);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{\"Page\":2,\"PageSize\":10,\"Columns\":[{\"UniqueID\":\"Amount\",\"SortOrder\":0},{\"UniqueID\":\"CreatedAt\",\"FilterValue\":\"x\"}]}")]
    public async Task Broken_snapshot_queries_the_initial_state_once(string json)
    {
        // 页面自带的排序不能丢，也不能因此多查一次。
        _configureColumn = (builder, column) =>
        {
            if (column == "Name")
            {
                builder.AddComponentParameter(20, "SortOrder", (SortOrder?)SortOrder.Descending);
            }
        };
        await StoreSnapshotAsync(json);

        await GoAsync("/list");
        await Renderer.RunAsync(_page.RefreshAsync);

        var query = Assert.Single(_queries);
        Assert.Equal((0, 10, ""), (query.Skip, query.Top, query.Filter));
        Assert.Contains("Name", query.OrderBy);
        Assert.DoesNotContain("Amount", query.OrderBy);
        Assert.DoesNotContain("not json", Storage.Page("/list").Grids["Row"]);
    }

    [Fact]
    public async Task Failing_restore_query_falls_back_to_the_initial_state()
    {
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoToPageAsync(2);

        await GoAsync("/other");
        _queries.Clear();
        _loadFailure = new InvalidOperationException("bad filter");
        await GoAsync("/list");

        Assert.Equal(2, _queries.Count);
        Assert.Equal((0, ""), (_queries[1].Skip, _queries[1].Filter));
        Assert.Equal(0, Grid.CurrentPage);
    }

    [Fact]
    public async Task Leaving_before_the_restore_keeps_the_snapshot()
    {
        UseRoundTrips(true);
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoToPageAsync(2);
        await GoAsync("/other");
        var saved = Storage.Page("/list").Grids["Row"];
        _queries.Clear();

        await Renderer.RunAsync(() =>
        {
            // 首次渲染还没得到确认就离开。
            Navigate("/list");
            Assert.Empty(_queries);
            Navigate("/other");
            return Task.CompletedTask;
        });

        Assert.Equal(saved, Storage.Page("/list").Grids["Row"]);
        _queries.Clear();
        await GoAsync("/list");
        Assert.Equal(20, Assert.Single(_queries).Skip);
    }

    [Fact]
    public async Task Leaving_during_the_restore_query_keeps_the_state()
    {
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoToPageAsync(2);
        await GoAsync("/other");
        var saved = Storage.Page("/list").Grids["Row"];

        _asyncLoad = true;
        await Renderer.RunAsync(() =>
        {
            Navigate("/list");
            Navigate("/other");
            return Task.CompletedTask;
        });

        Assert.Equal(saved, Storage.Page("/list").Grids["Row"]);
    }

    public static TheoryData<bool, bool, bool, int?> UnchangedCases()
    {
        var data = new TheoryData<bool, bool, bool, int?>();
        foreach (var roundTrips in new[] { false, true })
        {
            foreach (var hasInitialData in new[] { false, true })
            {
                foreach (var callsFirstPage in new[] { false, true })
                {
                    data.Add(roundTrips, hasInitialData, callsFirstPage, null);
                    data.Add(roundTrips, hasInitialData, callsFirstPage, 20);
                }
            }
        }

        return data;
    }

    /// <summary>与页面在级联范围之外（即改动前）相比，查询完全相同。</summary>
    [Theory]
    [MemberData(nameof(UnchangedCases))]
    public async Task Without_a_snapshot_the_queries_are_the_same_as_before(bool roundTrips, bool hasInitialData, bool callsFirstPage, int? pageSize)
    {
        UseRoundTrips(roundTrips);
        _asyncLoad = roundTrips;
        _initialData = hasInitialData ? [] : null;
        _afterFirstRender = callsFirstPage ? page => page.Grid!.FirstPage(true) : null;
        if (pageSize is not null)
        {
            // 页面自己的 PageSize 会在首次查询之前触发 Radzen 保存设置。
            _gridParameters["PageSize"] = pageSize;
        }

        Cascades = false;
        var expected = await UseGridAsync();
        Cascades = true;
        await UseManagerAsync(enabled: false);
        var disabled = await UseGridAsync();
        await UseManagerAsync(enabled: true);
        var enabled = await UseGridAsync();

        Assert.Equal(expected, disabled);
        Assert.Equal(expected, enabled);
        Assert.Equal(hasInitialData && !callsFirstPage ? 4 : callsFirstPage && !hasInitialData ? 6 : 5, expected.Count);
    }

    [Fact]
    public async Task Disabled_tab_pages_save_nothing_and_do_not_restore()
    {
        await UseManagerAsync(enabled: false);
        Storage.Calls.Clear();
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoToPageAsync(2);
        await GoAsync("/other");
        _initialData = null;
        _queries.Clear();
        await GoAsync("/list");

        Assert.Equal((0, ""), (_queries.Single().Skip, _queries.Single().Filter));
        Assert.Empty(Storage.Calls);
    }

    [Fact]
    public async Task Enabling_with_the_page_open_captures_the_grid()
    {
        await UseManagerAsync(enabled: false);
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoToPageAsync(2);
        var (last, grid) = (_queries[^1], Grid);

        await Renderer.RunAsync(() => Manager.SetEnabledAsync(true));
        Assert.Same(grid, Grid);
        Assert.Equal(2, Snapshot().GetProperty("Page").GetInt32());

        await LeaveAndReturnAsync();
        Assert.Equal(last, Assert.Single(_queries));
    }

    [Fact]
    public async Task Sort_filter_page_and_reload_are_captured_immediately()
    {
        await OpenAsync();

        await SortDescendingAsync("Amount");
        var column = Assert.Single(Snapshot().GetProperty("Columns").EnumerateArray());
        Assert.Equal("Amount", column.GetProperty("UniqueID").GetString());
        Assert.Equal((int)SortOrder.Descending, column.GetProperty("SortOrder").GetInt32());

        await FilterAsync("Name", "abc");
        Assert.Contains("abc", Snapshot().GetRawText());

        await GoToPageAsync(3);
        Assert.Equal(3, Snapshot().GetProperty("Page").GetInt32());

        await Renderer.RunAsync(() => Grid.ClearFilter(_page.Columns["Name"]));
        Assert.DoesNotContain("abc", Snapshot().GetRawText());
        Assert.False(Snapshot().TryGetProperty("Page", out _));

        var saves = Storage.Calls.Count;
        await Renderer.RunAsync(() => Grid.Reload());
        Assert.True(Storage.Calls.Count > saves);
    }

    [Fact]
    public async Task Removed_initial_sort_stays_removed()
    {
        _configureColumn = (builder, column) =>
        {
            if (column == "Name")
            {
                builder.AddComponentParameter(20, "SortOrder", (SortOrder?)SortOrder.Ascending);
            }
        };
        await OpenAsync();
        await SortDescendingAsync("Amount");
        var last = _queries[^1];
        Assert.DoesNotContain("Name", last.OrderBy);

        await LeaveAndReturnAsync();

        Assert.Equal(last, Assert.Single(_queries));
    }

    [Fact]
    public async Task Order_of_several_sorts_is_restored()
    {
        _gridParameters["AllowMultiColumnSorting"] = true;
        _configureColumn = (builder, column) =>
        {
            if (column == "Name")
            {
                builder.AddComponentParameter(20, "SortOrder", (SortOrder?)SortOrder.Ascending);
            }
        };
        await StoreSnapshotAsync("{\"Columns\":[{\"UniqueID\":\"Name\",\"SortOrder\":0,\"SortIndex\":1},{\"UniqueID\":\"Amount\",\"SortOrder\":1,\"SortIndex\":0}]}");

        await GoAsync("/list");

        var orderBy = Assert.Single(_queries).OrderBy!;
        Assert.True(orderBy.IndexOf("Amount", StringComparison.Ordinal) < orderBy.IndexOf("Name", StringComparison.Ordinal), orderBy);
    }

    [Fact]
    public async Task Column_layout_is_left_to_the_page()
    {
        _configureColumn = (builder, column) =>
        {
            builder.AddComponentParameter(20, "Visible", column != "Amount");
            builder.AddComponentParameter(21, "Width", column == "Name" ? "123px" : "50px");
        };
        await OpenAsync();
        await FilterAsync("Name", "abc");
        Assert.DoesNotContain("123px", Snapshot().GetRawText());

        // 权限变化后，离开前可见的列不再可见。
        _configureColumn = (builder, column) =>
        {
            builder.AddComponentParameter(20, "Visible", column != "Name");
            builder.AddComponentParameter(21, "Width", "60px");
        };
        await LeaveAndReturnAsync();

        Assert.Single(_queries);
        Assert.False(_page.Columns["Name"].GetVisible());
        Assert.True(_page.Columns["Amount"].GetVisible());
        Assert.Equal("60px", _page.Columns["Name"].GetWidth());
    }

    [Fact]
    public async Task Hidden_grid_restores_when_it_is_shown()
    {
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoToPageAsync(2);
        var last = _queries[^1];

        _gridParameters["Visible"] = false;
        await LeaveAndReturnAsync();
        Assert.Empty(_queries);

        _gridParameters["Visible"] = true;
        await Renderer.RunAsync(_page.RefreshAsync);
        Assert.Equal(last, Assert.Single(_queries));
    }

    [Fact]
    public async Task Grid_removed_inside_the_page_keeps_its_snapshot_and_is_not_restored_again()
    {
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoToPageAsync(2);
        var saved = Storage.Page("/list").Grids["Row"];

        await LeaveAndReturnAsync();
        _page.ShowsGrid = false;
        await Renderer.RunAsync(_page.RefreshAsync);
        await Renderer.RunAsync(() =>
        {
            Manager.Context.NotifyGridChanged();
            return Task.CompletedTask;
        });
        Assert.Equal(saved, Storage.Page("/list").Grids["Row"]);

        _initialData = null;
        _page.ShowsGrid = true;
        _queries.Clear();
        await Renderer.RunAsync(_page.RefreshAsync);
        Assert.DoesNotContain(_queries, x => x.Skip != 0 || x.Filter != "");
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("Orders", "Orders")]
    [InlineData(null, "Row")]
    public async Task TabStateKey_selects_the_key(string? stateKey, string? expected)
    {
        _gridParameters["TabStateKey"] = stateKey;
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoAsync("/other");

        string[] keys = Storage.Pages.ContainsKey("/list") ? [.. Storage.Page("/list").Grids.Keys] : [];
        Assert.Equal(expected is null ? [] : new[] { expected }, keys);
    }

    [Fact]
    public async Task Grid_with_its_own_settings_does_not_take_part()
    {
        var saved = 0;
        _gridParameters["SettingsChanged"] = EventCallback.Factory.Create<DataGridSettings>(this, _ => saved++);
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await GoAsync("/other");

        Assert.True(saved > 0);
        Assert.False(Storage.Pages.ContainsKey("/list"));
    }

    [Fact]
    public async Task Grid_with_all_its_data_is_restored()
    {
        _gridParameters["LoadData"] = null;
        _initialData = Enumerable.Range(0, 45).Select(x => new Row { Name = "n" + x, Amount = x }).ToList();
        await OpenAsync();
        await SortDescendingAsync("Amount");
        await GoToPageAsync(2);
        var rows = Grid.PagedView.Select(x => x.Amount).ToList();
        Assert.Equal(24, rows[0]);

        await LeaveAndReturnAsync();

        Assert.Equal(rows, Grid.PagedView.Select(x => x.Amount));
        Assert.Equal(2, Grid.CurrentPage);
    }

    private async Task AssertFilterRoundTripAsync(string column, object value, FilterOperator filterOperator = FilterOperator.Equals)
    {
        await OpenAsync();
        await Renderer.RunAsync(async () =>
        {
            _page.Columns[column].SetFilterOperator(filterOperator);
            await _page.Columns[column].SetFilterValueAsync(value);
        });
        await GoToPageAsync(1);
        var last = _queries[^1];
        Assert.Contains(column, last.Filter);

        // 刷新后只剩下 JSON。
        await GoAsync("/other");
        _queries.Clear();
        await UseManagerAsync(enabled: true);
        await GoAsync("/list");

        Assert.Equal(last, Assert.Single(_queries));
    }

    private async Task OpenAsync()
    {
        await GoAsync("/list");
        Assert.NotNull(_page.Grid);
    }

    private async Task LeaveAndReturnAsync()
    {
        await GoAsync("/other");
        _queries.Clear();
        await GoAsync("/list");
    }

    private async Task<List<Query>> UseGridAsync()
    {
        _queries.Clear();
        await OpenAsync();
        await FilterAsync("Name", "abc");
        await SortDescendingAsync("Amount");
        await GoToPageAsync(2);
        await Renderer.RunAsync(() => Grid.Reload());
        await GoAsync("/other");
        return [.. _queries];
    }

    private async Task StoreSnapshotAsync(string json)
    {
        await Storage.SaveIndexAsync(new TabPageIndex { Owner = Owner, Tabs = [new() { Path = "/list", Url = "./list" }] });
        await Storage.SavePageAsync("/list", new TabPageSnapshot { Owner = Owner, Grids = { ["Row"] = json } });
        await UseManagerAsync(enabled: true);
    }

    private JsonElement Snapshot() => JsonSerializer.Deserialize<JsonElement>(Storage.Page("/list").Grids["Row"]);

    private Task FilterAsync(string column, object value) =>
        Renderer.RunAsync(() => _page.Columns[column].SetFilterValueAsync(value));

    private Task SortDescendingAsync(string column) => Renderer.RunAsync(() =>
    {
        Grid.OrderByDescending(column);
        return Task.CompletedTask;
    });

    private Task GoToPageAsync(int page) => Renderer.RunAsync(() => Grid.GoToPage(page));

    private sealed record Query(int? Skip, int? Top, string? OrderBy, string? Filter);

    public enum Status
    {
        Open,
        Closed,
    }

    public sealed class Row
    {
        public string? Name { get; set; }

        public Status Status { get; set; }

        public Status? OptionalStatus { get; set; }

        public DateTime? CreatedAt { get; set; }

        public Guid OwnerId { get; set; }

        public decimal Amount { get; set; }
    }

    private sealed class ListPage : ComponentBase
    {
        private static readonly string[] ColumnNames =
            [nameof(Row.Name), nameof(Row.Status), nameof(Row.OptionalStatus), nameof(Row.CreatedAt), nameof(Row.OwnerId), nameof(Row.Amount)];

        private List<Row>? _rows;
        private int _count;

        [Parameter]
        public LocalizedDataGridTests Test { get; set; } = default!;

        public LocalizedDataGrid<Row>? Grid { get; private set; }

        public Dictionary<string, RadzenDataGridColumn<Row>> Columns { get; } = [];

        public bool ShowsGrid { get; set; } = true;

        public Task RefreshAsync()
        {
            StateHasChanged();
            return Task.CompletedTask;
        }

        protected override void OnInitialized()
        {
            Test._page = this;
            _rows = Test._initialData;
            _count = _rows?.Count ?? 0;
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender && Test._afterFirstRender is not null)
            {
                await Test._afterFirstRender(this);
            }
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (!ShowsGrid)
            {
                return;
            }

            var parameters = new Dictionary<string, object?>
            {
                ["Data"] = _rows,
                ["Count"] = _count,
                ["LoadData"] = EventCallback.Factory.Create<LoadDataArgs>(this, LoadAsync),
                ["AllowPaging"] = true,
                ["AllowSorting"] = true,
                ["AllowFiltering"] = true,
                ["Columns"] = (RenderFragment)BuildColumns,
            };
            foreach (var (name, value) in Test._gridParameters)
            {
                parameters[name] = value;
            }

            builder.OpenComponent<LocalizedDataGrid<Row>>(0);
            builder.AddMultipleAttributes(1, parameters.Where(x => x.Value is not null || x.Key == "Data").ToDictionary(x => x.Key, x => x.Value!));
            builder.AddComponentReferenceCapture(2, x => Grid = (LocalizedDataGrid<Row>)x);
            builder.CloseComponent();
        }

        private void BuildColumns(RenderTreeBuilder builder)
        {
            foreach (var name in ColumnNames)
            {
                builder.OpenComponent<RadzenDataGridColumn<Row>>(10);
                builder.SetKey(name);
                builder.AddComponentParameter(11, "Property", name);
                builder.AddComponentParameter(12, "Title", name);
                Test._configureColumn(builder, name);
                builder.AddComponentReferenceCapture(30, x => Columns[name] = (RadzenDataGridColumn<Row>)x);
                builder.CloseComponent();
            }
        }

        private async Task LoadAsync(LoadDataArgs args)
        {
            Test._queries.Add(new Query(args.Skip, args.Top, args.OrderBy, args.Filter));
            if (Test._asyncLoad)
            {
                await Task.Yield();
            }

            if (Test._loadFailure is { } failure)
            {
                Test._loadFailure = null;
                throw failure;
            }

            _count = Test._total;
            _rows = Enumerable.Range(0, _count).Skip(args.Skip ?? 0).Take(args.Top ?? _count).Select(x => new Row { Name = "n" + x, Amount = x }).ToList();
        }
    }
}
