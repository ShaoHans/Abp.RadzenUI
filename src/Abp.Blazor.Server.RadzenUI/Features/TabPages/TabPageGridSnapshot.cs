using System.Text.Json;
using System.Text.Json.Serialization;
using Radzen;

namespace Abp.RadzenUI.Features.TabPages;

/// <summary>表格快照：只有筛选、排序、页码和当时的每页条数。</summary>
internal sealed class TabPageGridSnapshot
{
    // 快照有大小限制，默认值不写入。
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    };

    public int Page { get; init; }

    /// <summary>只用于换算页码。</summary>
    public int PageSize { get; init; }

    /// <summary>有排序或筛选的列。</summary>
    public List<Column> Columns { get; init; } = [];

    public static string Serialize(DataGridSettings settings)
    {
        var snapshot = new TabPageGridSnapshot
        {
            Page = settings.CurrentPage ?? 0,
            PageSize = settings.PageSize ?? 0,
            Columns = settings.Columns.Where(IsSortedOrFiltered).Select(x => new Column
            {
                UniqueID = x.UniqueID,
                Property = x.Property,
                SortOrder = x.SortOrder,
                SortIndex = x.SortIndex,
                FilterValue = x.FilterValue,
                FilterOperator = x.FilterOperator,
                SecondFilterValue = x.SecondFilterValue,
                SecondFilterOperator = x.SecondFilterOperator,
                LogicalFilterOperator = x.LogicalFilterOperator,
                CustomFilterExpression = x.CustomFilterExpression,
                CollectionFilterMode = x.CollectionFilterMode,
            }).ToList(),
        };
        return JsonSerializer.Serialize(snapshot, JsonOptions);
    }

    public static TabPageGridSnapshot Deserialize(string json) =>
        JsonSerializer.Deserialize<TabPageGridSnapshot>(json, JsonOptions) ?? throw new JsonException("The grid snapshot is empty.");

    /// <summary>
    /// 生成供 Radzen 加载的设置。Radzen 会逐项比较并写入，所以宽度、显隐、顺序取自
    /// <paramref name="current"/>；快照中没有的列清除排序和筛选。
    /// </summary>
    public DataGridSettings ToSettings(DataGridSettings current, int pageSize) => new()
    {
        // Radzen 按标识查找列，标识重复时总是命中第一列，不能把后面列的宽度写给它。
        Columns = current.Columns.DistinctBy(x => string.IsNullOrEmpty(x.UniqueID) ? x.Property : x.UniqueID).Select(x =>
        {
            var saved = Columns.Find(c => !string.IsNullOrEmpty(c.UniqueID) && c.UniqueID == x.UniqueID)
                ?? Columns.Find(c => !string.IsNullOrEmpty(c.Property) && c.Property == x.Property);
            return new DataGridColumnSettings
            {
                UniqueID = x.UniqueID,
                Property = x.Property,
                Visible = x.Visible,
                Width = x.Width,
                OrderIndex = x.OrderIndex,
                SortOrder = saved?.SortOrder,
                SortIndex = saved?.SortIndex,
                FilterValue = saved?.FilterValue,
                FilterOperator = saved?.FilterOperator ?? x.FilterOperator,
                SecondFilterValue = saved?.SecondFilterValue,
                SecondFilterOperator = saved?.SecondFilterOperator ?? x.SecondFilterOperator,
                LogicalFilterOperator = saved?.LogicalFilterOperator ?? x.LogicalFilterOperator,
                CustomFilterExpression = saved?.CustomFilterExpression ?? x.CustomFilterExpression,
                CollectionFilterMode = saved?.CollectionFilterMode ?? x.CollectionFilterMode,
            };
        }).ToList(),
        CurrentPage = pageSize > 0 ? (int)((long)Page * PageSize / pageSize) : 0,
        // null 表示不改动：每页条数用全系统共用的值，分组不恢复。
        PageSize = null,
        Groups = null!,
    };

    private static bool IsSortedOrFiltered(DataGridColumnSettings column) =>
        column.SortOrder is not null
        || column.FilterValue is not null
        || column.SecondFilterValue is not null
        || FiltersWithoutValue(column.FilterOperator)
        || FiltersWithoutValue(column.SecondFilterOperator)
        || column.FilterOperator == FilterOperator.Custom && !string.IsNullOrEmpty(column.CustomFilterExpression);

    private static bool FiltersWithoutValue(FilterOperator filterOperator) =>
        filterOperator is FilterOperator.IsNull or FilterOperator.IsNotNull or FilterOperator.IsEmpty or FilterOperator.IsNotEmpty;

    internal sealed class Column
    {
        public string? UniqueID { get; init; }

        public string? Property { get; init; }

        public SortOrder? SortOrder { get; init; }

        public int? SortIndex { get; init; }

        /// <summary>读出时为 <see cref="JsonElement"/>，由表格按列的类型转换。</summary>
        public object? FilterValue { get; init; }

        public FilterOperator FilterOperator { get; init; }

        public object? SecondFilterValue { get; init; }

        public FilterOperator SecondFilterOperator { get; init; }

        public LogicalFilterOperator LogicalFilterOperator { get; init; }

        public string? CustomFilterExpression { get; init; }

        public CollectionFilterMode CollectionFilterMode { get; init; }
    }
}
