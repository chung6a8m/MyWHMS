using System.Data;
using System.Globalization;
using MyWHMS.Common;

namespace MyWHMS.Membership;

public sealed class PersonalProfileUpdateRequest : ServiceRequest
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyLabel { get; set; }
}

public sealed class PersonalProfileDetails : ServiceResponse
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyLabel { get; set; }
    public bool HasAvatar { get; set; }
}

internal sealed class PersonalProfiles(IRequestContext context)
{
    internal const int MaxName = 100;
    internal const int MaxCompanyLabel = 200;
    internal const int MaxAvatarBytes = 2 * 1024 * 1024;

    internal PersonalProfileDetails Retrieve(IUnitOfWork uow)
    {
        var (connection, userId) = Authorize(uow);
        return Read(connection, userId);
    }

    internal PersonalProfileDetails Update(IUnitOfWork uow, PersonalProfileUpdateRequest request)
    {
        var (connection, userId) = Authorize(uow, write: true);
        var firstName = request.FirstName?.Trim();
        var lastName = request.LastName?.Trim();
        var companyLabel = request.CompanyLabel?.Trim();
        if (firstName is not { Length: > 0 and <= MaxName } ||
            lastName is not { Length: > 0 and <= MaxName } ||
            companyLabel is { Length: > MaxCompanyLabel } || firstName.Any(char.IsControl) ||
            lastName.Any(char.IsControl) || companyLabel?.Any(char.IsControl) == true)
            throw new ValidationError("InvalidPersonalProfile", PersonalProfileTexts.InvalidProfile.ToString(context.Localizer));

        connection.Execute("""
            UPDATE dbo.PersonalProfile SET FirstName = @firstName, LastName = @lastName, CompanyLabel = @companyLabel
            WHERE UserId = @userId;
            IF @@ROWCOUNT = 0
                INSERT dbo.PersonalProfile (UserId, FirstName, LastName, CompanyLabel)
                VALUES (@userId, @firstName, @lastName, @companyLabel);
            """, new { userId, firstName, lastName, companyLabel = string.IsNullOrEmpty(companyLabel) ? null : companyLabel });
        return Read(connection, userId);
    }

    internal ProfileAvatar? ReadAvatar(IUnitOfWork uow)
    {
        var (connection, userId) = Authorize(uow);
        return connection.Query<ProfileAvatar>("""
            SELECT Avatar AS Content, AvatarMediaType AS MediaType FROM dbo.PersonalProfile
            WHERE UserId = @userId AND Avatar IS NOT NULL;
            """, new { userId }).SingleOrDefault();
    }

    internal void ReplaceAvatar(IUnitOfWork uow, byte[] content, string mediaType)
    {
        var (connection, userId) = Authorize(uow, write: true);
        connection.Execute("""
            UPDATE dbo.PersonalProfile SET Avatar = @content, AvatarMediaType = @mediaType WHERE UserId = @userId;
            IF @@ROWCOUNT = 0
                INSERT dbo.PersonalProfile (UserId, Avatar, AvatarMediaType) VALUES (@userId, @content, @mediaType);
            """, new { userId, content, mediaType });
    }

    private static PersonalProfileDetails Read(IDbConnection connection, int userId) =>
        connection.Query<PersonalProfileDetails>("""
            SELECT FirstName, LastName, CompanyLabel, CONVERT(bit, CASE WHEN Avatar IS NULL THEN 0 ELSE 1 END) AS HasAvatar
            FROM dbo.PersonalProfile WHERE UserId = @userId;
            """, new { userId }).SingleOrDefault() ?? new();

    private (IDbConnection Connection, int UserId) Authorize(IUnitOfWork uow, bool write = false)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        if (context.User?.Identity?.IsAuthenticated != true ||
            !int.TryParse(context.User.GetIdentifier(), NumberStyles.None, CultureInfo.InvariantCulture, out var userId) || userId <= 0)
            throw NotLoggedIn();
        // Every profile write locks the parent account before checking or creating the profile row.
        var exists = connection.Query<int>(write
            ? "SELECT UserId FROM dbo.Users WITH (UPDLOCK, HOLDLOCK) WHERE UserId = @userId AND IsActive = 1;"
            : "SELECT UserId FROM dbo.Users WITH (HOLDLOCK) WHERE UserId = @userId AND IsActive = 1;",
            new { userId }).Any();
        return exists ? (connection, userId) : throw NotLoggedIn();
    }

    private ValidationError NotLoggedIn() =>
        new("NotLoggedIn", null, CoreTexts.Authorization.NotLoggedIn.ToString(context.Localizer));

    internal sealed record ProfileAvatar(byte[] Content, string MediaType);
}
