using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;

internal static class PersonalProfileMatrix
{
    private const string Path = "Membership/PersonalProfile";

    internal static async Task Run(Session admin, Session actor, int adminId, int actorId,
        string database, Uri address, string actorPassword, CancellationToken token)
    {
        using var anonymous = new Session(address, token);
        using (var page = await anonymous.Get("/Account/Profile"))
            Check(page.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized, "anonymous profile page requires login");
        using (var avatar = await anonymous.Get($"/Services/{Path}/Avatar"))
            Check(!avatar.IsSuccessStatusCode, "anonymous avatar route requires login");
        using (var login = await anonymous.Get("/Account/Login"))
            Check(login.IsSuccessStatusCode, "native login provides an anonymous request token");
        using (var export = await anonymous.PostResponse(Path + "/Export", new { }))
            Check(export.Content.Headers.ContentType?.MediaType != AttachmentFileFixtures.Excel,
                "anonymous session cannot export a profile workbook");
        using (var password = await actor.Get("/Account/ChangePassword"))
            Check(password.IsSuccessStatusCode, "native password page is available to the profile owner");

        await using var sql = new SqlConnection(database);
        await sql.OpenAsync(token);
        var baseline = await IdentityFacts(actorId);
        Check((await actor.Post(Path + "/Retrieve", new { })).Success, "unconfigured profile opens for the native session");
        Check((await admin.Post(Path + "/Update", new { FirstName = "Private admin", LastName = "Profile", CompanyLabel = "Admin only" })).Success,
            "administrator can maintain their own profile");
        var forgedUpdate = await actor.Post(Path + "/Update", new
        {
            FirstName = "Tên Việt", LastName = "Nguyễn", CompanyLabel = "=1+1", UserId = adminId,
            Email = "forged@example.test", IsActive = false, Roles = new[] { 1 }, WarehouseId = 1
        });
        if (!forgedUpdate.Success)
        {
            Check((int)forgedUpdate.Status is 400 or 422 || forgedUpdate.ErrorCode is not null,
                "the profile request rejects unmapped account and privileged fields");
            Check((await actor.Post(Path + "/Update", new { FirstName = "Tên Việt", LastName = "Nguyễn", CompanyLabel = "=1+1" })).Success,
                "valid profile update saves the actor's fields");
        }
        Check((await actor.Post(Path + "/Update", new { FirstName = "  ", LastName = "invalid" })).ErrorCode == "InvalidPersonalProfile",
            "invalid profile names are rejected");
        var forgedRead = await actor.Post(Path + "/Retrieve", new { UserId = adminId });
        var mine = await actor.Post(Path + "/Retrieve", new { });
        var theirs = await admin.Post(Path + "/Retrieve", new { });
        Check(mine.Success && theirs.Success && mine.Value.GetProperty("FirstName").GetString() == "Tên Việt" &&
            theirs.Value.GetProperty("FirstName").GetString() == "Private admin" &&
            (!forgedRead.Success || forgedRead.Value.GetProperty("FirstName").GetString() == "Tên Việt"),
            "forged selectors do not expose or change another owner's profile");

        using (var probe = new SqlCommand("""
            SELECT FirstName, LastName, CompanyLabel FROM dbo.PersonalProfile WHERE UserId = @owner;
            """, sql))
        {
            probe.Parameters.AddWithValue("@owner", actorId);
            await using var row = await probe.ExecuteReaderAsync(token);
            Check(await row.ReadAsync(token) && row.GetString(0) == "Tên Việt" &&
                row.GetString(1) == "Nguyễn" && row.GetString(2) == "=1+1" && !await row.ReadAsync(token),
                "independent SQL confirms the three saved fields");
        }

        await Upload(admin, AttachmentFileFixtures.Jpeg, "admin.jpg", "image/jpeg", actorId, expected: true);
        await Upload(actor, AttachmentFileFixtures.Png, "profile.png", "image/png", adminId, expected: true);
        await Upload(actor, AttachmentFileFixtures.Png[..16], "invalid.png", "image/png", adminId, expected: false);
        using (var attempt = new MultipartFormDataContent())
        {
            attempt.Add(new StringContent(actorId.ToString(System.Globalization.CultureInfo.InvariantCulture)), "UserId");
            attempt.Add(new ByteArrayContent(AttachmentFileFixtures.Jpeg), "File", "anonymous.jpg");
            using var response = await anonymous.PostForm(Path + "/UploadAvatar", attempt);
            Check(!response.IsSuccessStatusCode ||
                (await response.Content.ReadAsStringAsync(token)).Contains("NotLoggedIn", StringComparison.Ordinal),
                "anonymous session cannot replace another account's avatar");
        }
        await VerifyAvatar(actor, adminId, AttachmentFileFixtures.Png, "image/png");
        await VerifyAvatar(admin, actorId, AttachmentFileFixtures.Jpeg, "image/jpeg");
        using (var probe = new SqlCommand("SELECT Avatar FROM dbo.PersonalProfile WHERE UserId = @owner;", sql))
        {
            probe.Parameters.AddWithValue("@owner", actorId);
            Check((await probe.ExecuteScalarAsync(token) as byte[])?.SequenceEqual(AttachmentFileFixtures.Png) == true,
                "invalid replacement preserves the exact avatar bytes in SQL");
        }
        Check(await IdentityFacts(actorId) == baseline, "profile and avatar preserve native credentials, name, role grants and warehouse grants");
        actor.SetCulture("en-US");
        using (var forgedExport = await actor.PostResponse(Path + "/Export", new { UserId = adminId }))
        {
            if (forgedExport.Content.Headers.ContentType?.MediaType == AttachmentFileFixtures.Excel)
                await VerifyWorkbook(forgedExport, ["First name", "Last name", "Company label"], "forged selector");
            else
                Check(!forgedExport.IsSuccessStatusCode ||
                    (await forgedExport.Content.ReadAsStringAsync(token)).Contains("\"Error\"", StringComparison.Ordinal),
                    "profile export rejects the forged selector");
        }
        await VerifyExport("en-US", ["First name", "Last name", "Company label"]);
        await VerifyExport("vi-VN", ["Tên", "Họ", "Nhãn công ty"]);

        await ExactDecimalBrowser.Run(address, actorPassword, token, "MYWHMS_PROFILE_BROWSER_SCRIPT", actorId,
            new { Avatar = Convert.ToBase64String(AttachmentFileFixtures.Jpeg) });

        using (var deactivate = new SqlCommand("UPDATE dbo.Users SET IsActive = 0 WHERE UserId = @owner;", sql))
        {
            deactivate.Parameters.AddWithValue("@owner", actorId);
            await deactivate.ExecuteNonQueryAsync(token);
        }
        Check(!(await actor.Post(Path + "/Retrieve", new { })).Success, "deactivation denies profile reads in the same session");
        using (var avatar = await actor.Get($"/Services/{Path}/Avatar"))
            Check(!avatar.IsSuccessStatusCode, "deactivation denies avatar reads in the same session");
        using (var export = await actor.PostResponse(Path + "/Export", new { }))
            Check(export.Content.Headers.ContentType?.MediaType != AttachmentFileFixtures.Excel,
                "deactivation denies profile workbook in the same session");

        async Task<string?> IdentityFacts(int id)
        {
            using var command = new SqlCommand("""
                SELECT CONVERT(varchar(64), HASHBYTES('SHA2_256', CONCAT(Username, '|', DisplayName, '|', Email, '|',
                    PasswordHash, '|', PasswordSalt, '|', IsActive, '|',
                    (SELECT RoleId FROM dbo.UserRoles WHERE UserId = @id ORDER BY RoleId FOR JSON PATH), '|',
                    (SELECT WarehouseId, AllWarehouses FROM dbo.UserWarehouseGrant
                     WHERE UserId = @id ORDER BY Id FOR JSON PATH))), 2)
                FROM dbo.Users WHERE UserId = @id;
                """, sql);
            command.Parameters.AddWithValue("@id", id);
            return await command.ExecuteScalarAsync(token) as string;
        }

        async Task Upload(Session session, byte[] bytes, string name, string media, int forged, bool expected)
        {
            using var content = new MultipartFormDataContent();
            content.Add(new StringContent(forged.ToString(System.Globalization.CultureInfo.InvariantCulture)), "UserId");
            var image = new ByteArrayContent(bytes);
            image.Headers.ContentType = new MediaTypeHeaderValue(media);
            content.Add(image, "File", name);
            using var response = await session.PostForm(Path + "/UploadAvatar", content);
            var body = await response.Content.ReadAsStringAsync(token);
            Check(expected ? response.IsSuccessStatusCode && !body.Contains("\"Error\"", StringComparison.Ordinal) :
                body.Contains("InvalidProfileAvatar", StringComparison.Ordinal), expected ?
                "valid owner avatar is accepted" : "truncated image is rejected by content validation");
        }

        async Task VerifyAvatar(Session session, int forged, byte[] bytes, string media)
        {
            using var response = await session.Get($"/Services/{Path}/Avatar?userId={forged}");
            Check(response.IsSuccessStatusCode && response.Headers.CacheControl?.NoStore == true &&
                response.Content.Headers.ContentType?.MediaType == media &&
                (await response.Content.ReadAsByteArrayAsync(token)).SequenceEqual(bytes),
                "avatar download uses the current account without leaking another owner's image");
        }

        async Task VerifyExport(string culture, string[] columns)
        {
            actor.SetCulture(culture);
            using var response = await actor.PostResponse(Path + "/Export", new { });
            await VerifyWorkbook(response, columns, culture);
        }

        async Task VerifyWorkbook(HttpResponseMessage response, string[] columns, string sample)
        {
            Check(response.IsSuccessStatusCode && response.Headers.CacheControl?.NoStore == true &&
                response.Content.Headers.ContentType?.MediaType == AttachmentFileFixtures.Excel,
                $"{sample} export returns a private XLSX");
            using var stream = new MemoryStream(await response.Content.ReadAsByteArrayAsync(token));
            using var book = new ZipArchive(stream);
            using var sheet = book.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var strings = Array.Empty<string>();
            if (book.GetEntry("xl/sharedStrings.xml") is { } entry)
            {
                using var shared = entry.Open();
                strings = XDocument.Load(shared).Descendants(ns + "si").Select(node => node.Value).ToArray();
            }
            var doc = XDocument.Load(sheet);
            var rows = doc.Descendants(ns + "row").Select(row => row.Elements(ns + "c").Select(cell =>
                (string?)cell.Attribute("t") == "s" ? strings[(int)cell.Element(ns + "v")!] :
                cell.Element(ns + "is")?.Value ?? cell.Element(ns + "v")?.Value).ToArray()).ToArray();
            Check(rows is [var header, var data] && header.SequenceEqual(columns) &&
                data.SequenceEqual(new[] { "Tên Việt", "Nguyễn", "=1+1" }) && !doc.Descendants(ns + "f").Any(),
                $"{sample} workbook contains only the three localized owner fields and formula-like data stays text");
        }
    }

    private static void Check(bool condition, string assertion)
    {
        if (!condition)
            throw new FixtureFailure("FAIL 06A-PROFILE " + assertion);
        Console.WriteLine("PASS 06A-PROFILE " + assertion);
    }
}
