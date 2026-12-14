using System.Collections;

namespace MyWHMS.MasterData;

public class CatalogNameListHandler<TRow>(IRequestContext context) :
    ListRequestHandlerAsync<TRow, ListRequest, ListResponse<TRow>>(context)
    where TRow : class, IRow, new()
{
    private bool UseNameKey => CatalogNameEquality.AppliesTo(Row) &&
        Connection.GetDialect().ServerType == nameof(ServerType.Postgres);

    protected override void ApplyFieldEqualityFilter(SqlQuery query, Field field, object? value)
    {
        if (!UseNameKey || !ReferenceEquals(field, Row.NameField))
        {
            base.ApplyFieldEqualityFilter(query, field, value);
            return;
        }

        if (field.Flags.HasFlag(FieldFlags.NotMapped) || !AllowFilterField(field))
            throw new ArgumentOutOfRangeException(field.PublicName,
                $"Can't apply equality filter on field '{field.PublicName}' for {Row.GetType().Name}!");

        if (value is not string && value is IEnumerable enumerable)
        {
            var values = new List<object?>();
            foreach (var item in enumerable)
                values.Add(field.ConvertValue(item, CultureInfo.InvariantCulture));
            if (values.Count > 0)
                query.Where(new BinaryCriteria(CatalogNameEquality.Key(ToCriteria(field)), CriteriaOperator.In,
                    CatalogNameEquality.Values(values)));
        }
        else
        {
            value = field.ConvertValue(value, CultureInfo.InvariantCulture);
            if (value != null)
                query.Where(CatalogNameEquality.Key(ToCriteria(field)) == CatalogNameEquality.Key(new ValueCriteria(value)));
        }
    }

    protected override BaseCriteria ReplaceFieldExpressions(BaseCriteria criteria) => !UseNameKey
        ? base.ReplaceFieldExpressions(criteria)
        : new NameCriteriaReplacer(Row, Permissions, lookupAccessMode, Connection.GetDialect(), ToCriteria, AllowFilterField).Process(criteria);

    protected override void AddFieldContainsCriteria(Field field, string containsText, long? id,
        SearchType searchType, bool numericOnly, ref BaseCriteria criteria, ref bool orFalse)
    {
        if (!UseNameKey || !ReferenceEquals(field, Row.NameField) ||
            (field.Flags.HasFlag(FieldFlags.NotMapped) && MapFieldExpression(field, Query) is not string) ||
            (numericOnly && id == null))
        {
            base.AddFieldContainsCriteria(field, containsText, id, searchType, numericOnly, ref criteria, ref orFalse);
            return;
        }

        if (searchType == SearchType.Equals)
        {
            criteria |= CatalogNameEquality.Key(ToCriteria(field)) == CatalogNameEquality.Key(new ValueCriteria(containsText));
            return;
        }

        if ((searchType is SearchType.Contains or SearchType.StartsWith) && containsText.Contains('\\'))
        {
            // Native LIKE omits ESCAPE when its marker is absent from the mask.
            // PostgreSQL then treats '\' as an escape. Escape each literal '\'
            // with the same marker so native rendering retains explicit ESCAPE.
            var escaped = Criteria.EscapeLikeWildcards(containsText).Replace("\\", "!\\", StringComparison.Ordinal);
            var mask = (searchType == SearchType.Contains ? "%" : "") + escaped + "%";
            criteria |= ToCriteria(field).LikeEscaped(mask,
                upper: field is StringField && Connection.GetDialect().IsLikeCaseSensitive);
            return;
        }

        base.AddFieldContainsCriteria(field, containsText, id, searchType, numericOnly, ref criteria, ref orFalse);
    }

    private sealed class NameCriteriaReplacer(IRow row, IPermissionService permissions, bool lookupAccessMode,
        ISqlDialect dialect, Func<IField, BaseCriteria> toCriteria, Func<Field, bool> allowFilterField) :
        CriteriaFieldExpressionReplacer(row, permissions, lookupAccessMode, dialect, toCriteria, allowFilterField)
    {
        protected override BaseCriteria VisitBinary(BinaryCriteria criteria)
        {
            // Visit the original tree first: bare-name syntax, readability,
            // filter policy, nested values and parameters retain native checks.
            var validated = base.VisitBinary(criteria);
            if (criteria.Operator is not (CriteriaOperator.EQ or CriteriaOperator.NE or CriteriaOperator.In or CriteriaOperator.NotIn) ||
                criteria.LeftOperand is not Criteria field || !ReferenceEquals(FindField(field.Expression), Row.NameField) ||
                criteria.RightOperand is not ValueCriteria value || validated is not BinaryCriteria mapped)
                return validated;

            if (criteria.Operator is CriteriaOperator.EQ or CriteriaOperator.NE)
            {
                return value.Value is null or string
                    ? new BinaryCriteria(CatalogNameEquality.Key(mapped.LeftOperand), criteria.Operator, CatalogNameEquality.Key(mapped.RightOperand))
                    : validated;
            }

            if (value.Value is not string && value.Value is IEnumerable enumerable)
            {
                var values = enumerable.Cast<object?>().ToArray();
                // Empty raw IN/NOT IN and non-string native values keep their
                // existing SQL/error behavior. NULL items retain SQL UNKNOWN.
                if (values.Length > 0 && values.All(item => item is null or string))
                    return new BinaryCriteria(CatalogNameEquality.Key(mapped.LeftOperand), criteria.Operator,
                        CatalogNameEquality.Values(values));
            }
            return validated;
        }

        protected override BaseCriteria VisitFunctionCall(FunctionCallCriteria criteria)
        {
            var validated = base.VisitFunctionCall(criteria);
            // Native validation currently discards its visited UPPER argument.
            // Map only validated bare Name here; UPPER remains UPPER, never Key.
            if (criteria is UpperFunctionCriteria && criteria.Arguments is [Criteria field] &&
                ReferenceEquals(FindField(field.Expression), Row.NameField))
                return new UpperFunctionCriteria(VisitCriteria(field));
            return validated;
        }
    }
}
