using System.Data;
using MyRow = MyWHMS.Administration.UserPermissionRow;
using Microsoft.Extensions.Caching.Memory;

namespace MyWHMS.Administration.Repositories;

public class UserPermissionRepository(IRequestContext context) : BaseRepository(context)
{
    public SaveResponse Update(IUnitOfWork uow, UserPermissionUpdateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userID = ArgumentChecks.NotNull(request.UserID);
        PermissionUpdateLock.User(uow, userID);
        var oldList = new Dictionary<string, MyRow>(StringComparer.OrdinalIgnoreCase);
        var fld = MyRow.Fields;
        foreach (var p in GetExisting(uow.Connection, userID))
            oldList[p.PermissionKey!] = p;

        var newList = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in ArgumentChecks.NotNull(request.Permissions))
            newList[p.PermissionKey!] = p.Granted ?? false;

        if (oldList.Count == newList.Count &&
            oldList.All(x => newList.ContainsKey(x.Key) && newList[x.Key] == x.Value.Granted))
            return new SaveResponse();

        foreach (var k in oldList.Keys)
        {
            if (newList.ContainsKey(k))
                continue;

            new SqlDelete(fld.TableName)
                .Where(
                    fld.UserId == userID &
                    fld.PermissionKey == k)
                .Execute(uow.Connection);
        }

        foreach (var k in newList.Keys)
        {
            if (!oldList.TryGetValue(k, out var existing))
            {
                uow.Connection.Insert(new MyRow
                {
                    UserId = userID,
                    PermissionKey = k,
                    Granted = newList[k]
                });
            }
            else if (existing.Granted != newList[k])
            {
                new SqlUpdate(fld.TableName)
                    .Where(
                        fld.UserId == userID &
                        fld.UserPermissionId == existing.UserPermissionId!.Value)
                    .Set(fld.Granted, newList[k])
                    .Execute(uow.Connection);
            }
        }

        Cache.InvalidateOnCommit(uow, fld);

        return new SaveResponse();
    }

    private static List<MyRow> GetExisting(IDbConnection connection, int userId)
    {
        var fld = MyRow.Fields;
        return connection.List<MyRow>(q =>
        {
            q.Select(fld.UserPermissionId, fld.PermissionKey, fld.Granted)
                .Where(fld.UserId == userId);
        });
    }

    public ListResponse<MyRow> List(IDbConnection connection, UserPermissionListRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var response = new ListResponse<MyRow>
        {
            Entities = GetExisting(connection, ArgumentChecks.NotNull(request.UserID))
        };

        return response;
    }

    public ListResponse<string> ListRolePermissions(IDbConnection connection, UserPermissionListRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new ListResponse<string>
        {
            Entities = [.. connection.Query<string>(new SqlQuery()
                .From(new RolePermissionRow(), out var rolePerm)
                .Select(rolePerm.PermissionKey)
                .Distinct(true)
                .OrderBy(rolePerm.PermissionKey)
                .WithSelf(out var query)
                .Where(rolePerm.RoleId.In(
                    query.SubQueryFrom(UserRoleRow.Fields, out var userRoles)
                        .Select(userRoles.RoleId)
                        .Where(userRoles.UserId == ArgumentChecks.NotNull(request.UserID)))))]
        };
    }
}
