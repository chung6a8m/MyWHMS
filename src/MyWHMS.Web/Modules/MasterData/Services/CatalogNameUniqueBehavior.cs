namespace MyWHMS.MasterData;

// Re-list the sync interface so its default hook maps to this class's method.
public sealed class CatalogNameUniqueBehavior(ITextLocalizer localizer) : BaseUniqueConstraintSaveBehavior, IImplicitBehavior, ISaveBehaviorSync
{
    public bool ActivateFor(IRow row) => CatalogNameEquality.AppliesTo(row);

    private static bool AppliesTo(ISaveRequestHandler handler) =>
        handler.Connection.GetDialect().ServerType == nameof(ServerType.Postgres) && CatalogNameEquality.AppliesTo(handler.Row);

    public void OnBeforeSave(ISaveRequestHandler handler)
    {
        if (AppliesTo(handler))
            ValidateUniqueConstraint(handler, [handler.Row.NameField!], localizer);
    }

    public override Task OnBeforeSaveAsync(ISaveRequestHandler handler, CancellationToken cancellationToken = default) =>
        AppliesTo(handler)
            ? ValidateUniqueConstraintAsync(handler, [handler.Row.NameField!], localizer, cancellationToken: cancellationToken)
            : Task.CompletedTask;

    protected override SqlQuery BuildUniqueConstraintQuery(ISaveRequestHandler handler,
        IEnumerable<Field> fields, BaseCriteria? groupCriteria)
    {
        if (!AppliesTo(handler))
            return base.BuildUniqueConstraintQuery(handler, fields, groupCriteria);

        var name = handler.Row.NameField!;
        var criteria = groupCriteria ?? Criteria.Empty;
        criteria &= name.IsNull(handler.Row) ? name.IsNull() :
            CatalogNameEquality.Key(new Criteria(name)) == CatalogNameEquality.Key(new ValueCriteria(name.AsSqlValue(handler.Row)));

        var id = handler.Row.GetIdField();
        if (handler.IsUpdate)
            criteria &= id != new ValueCriteria(id.AsSqlValue(handler.Old!));

        // Uniqueness is global, including Warehouse names outside a reader's
        // scope. Native request authorization has already run before this hook.
        return new SqlQuery().Dialect(handler.Connection.GetDialect())
            .From(handler.Row.CreateNew()).Select("1").Where(criteria);
    }
}
