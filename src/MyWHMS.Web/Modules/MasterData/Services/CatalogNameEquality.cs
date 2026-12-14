using System.Text;
using MyWHMS.Settings;

namespace MyWHMS.MasterData;

// These expressions are constructed only after the request's original fields
// and values have passed native validation. They are not client criteria types.
public static class CatalogNameEquality
{
    public static bool AppliesTo(IRow row) => row is WarehouseRow or UnitMeasureRow or ProductGroupRow or
        CustomerGroupRow or CustomerCategoryRow or VendorGroupRow or VendorCategoryRow or TaxRow;

    public static BaseCriteria Key(BaseCriteria value) => new NameKeyCriteria(value);

    internal static BaseCriteria Values(IEnumerable<object?> values) =>
        new NameKeyListCriteria(values.Select(value => Key(new ValueCriteria(value))).ToArray());

    private sealed class NameKeyCriteria(BaseCriteria value) : FunctionCallCriteria(value)
    {
        public override string GetFunctionName(ISqlDialect dialect) => "dbo.\"CatalogNameKey\"";

        protected override void AppendCloseParenthesis(StringBuilder builder, IQueryWithParams query)
        {
            base.AppendCloseParenthesis(builder, query);
            builder.Append(" COLLATE pg_catalog.\"C\"");
        }
    }

    private sealed class NameKeyListCriteria(BaseCriteria[] values) : BaseCriteria
    {
        public override void ToString(StringBuilder builder, IQueryWithParams query)
        {
            builder.Append('(');
            for (var index = 0; index < values.Length; index++)
            {
                if (index > 0)
                    builder.Append(',');
                values[index].ToString(builder, query);
            }
            builder.Append(')');
        }
    }
}
