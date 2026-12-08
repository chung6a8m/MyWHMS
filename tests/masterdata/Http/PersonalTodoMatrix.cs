using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;

internal static class PersonalTodoMatrix
{
    private const string Path = "Todo/PersonalTodo";
    private const string PersonalName = "05C private checklist";
    private const string AdminName = "05C administrator-only checklist";
    private const string MissingId = "9223372036854775807";

    internal static async Task<BrowserFixture> Run(Session admin, Session actor, int adminId, int actorId, string database, CancellationToken token)
    {
        Require(await admin.Post("Administration/UserPermission/Update", new { UserId = actorId, Permissions = Array.Empty<object>() }),
            "remove warehouse capabilities for a native authenticated Todo user");
        var lists = await actor.Post(Path + "/List", new { });
        Check("native session can open the personal Todo list", lists.Success &&
            lists.Value.TryGetProperty("Entities", out var entries) && entries.ValueKind == JsonValueKind.Array, lists);
        var privateList = Identity(Require(await actor.Post(Path + "/Create", new
        {
            Name = PersonalName, Description = "Tài liệu và kiểm tra",
            Items = new[] { new Item("Second named but first position", "First note", true), new Item("First named but second position", "=1+1", false) }
        }), "create ordered nested items without a warehouse capability"));
        var adminList = Identity(Require(await admin.Post(Path + "/Create", new
        {
            Name = AdminName, Items = new[] { new Item("Sole administrator item", "Secret note", false) }
        }), "create a separate owner's personal list"));
        Check("a private list starts at revision one", privateList.Revision == "1");
        var visible = Items(Require(await actor.Post(Path + "/List", new { }), "list the current viewer's entries"), "Entities");
        var administrator = Items(Require(await admin.Post(Path + "/List", new { }), "list the administrator's own entries"), "Entities");
        Check("each native login sees its own title and counts only", visible is [var row] &&
            row.GetProperty("Id").GetString() == privateList.Id && row.GetProperty("Name").GetString() == PersonalName &&
            row.GetProperty("ItemCount").GetInt32() == 2 && row.GetProperty("CompletedCount").GetInt32() == 1 &&
            administrator is [var adminRow] && adminRow.GetProperty("Id").GetString() == adminList.Id);
        var stored = Require(await actor.Post(Path + "/Retrieve", new { privateList.Id }), "retrieve the exact ordered private items");
        var items = Items(stored, "Items");
        Check("TODO detail preserves submitted order, accents, notes and completion", items is [var first, var second] &&
            first.GetProperty("Name").GetString() == "Second named but first position" && first.GetProperty("Completed").GetBoolean() &&
            second.GetProperty("Name").GetString() == "First named but second position" && !second.GetProperty("Completed").GetBoolean() &&
            first.GetProperty("Description").GetString() == "First note" && second.GetProperty("Description").GetString() == "=1+1" &&
            stored.GetProperty("Description").GetString() == "Tài liệu và kiểm tra");
        await CheckExports(admin, actor, privateList.Id, adminList.Id, token);
        var forge = await actor.Post(Path + "/Create", new
        {
            Name = "05C attempted ownership override", OwnerId = adminId, UserId = adminId, Items = Array.Empty<Item>()
        });
        if (forge.Success)
        {
            var forged = Identity(forge.Value);
            Check("if the JSON reader ignores unknown owner fields, the new list still belongs only to the native caller",
                (await actor.Post(Path + "/Retrieve", new { forged.Id })).Success &&
                (await admin.Post(Path + "/Retrieve", new { forged.Id })).ErrorCode == "TodoUnavailable");
            Require(await actor.Post(Path + "/Delete", forged), "remove the owner-injection probe belonging to the native caller");
        }
        else
            Check("the JSON reader rejects unknown owner fields on the private checklist API", (int)forge.Status is 400 or 422 || forge.ErrorCode is not null, forge);

        foreach (var (session, id) in new[] { (admin, privateList.Id), (actor, adminList.Id) })
        {
            await DenyUnavailable(session, "Retrieve", id, value => new { Id = value });
            await DenyUnavailable(session, "Export", id, value => new { Id = value });
            await DenyUnavailable(session, "Update", id, value => new { Id = value, Revision = "1", Name = "Unauthorized edit", Items = Array.Empty<Item>() });
            await DenyUnavailable(session, "Delete", id, value => new { Id = value, Revision = "1" });
        }
        var invalid = await actor.Post(Path + "/Update", new
        {
            privateList.Id, privateList.Revision, Name = PersonalName,
            Items = new[] { new Item("First staged name", "Should not persist", false), new Item("   ", "Invalid second item", true) }
        });
        Check("blank nested Todo names are rejected", invalid.ErrorCode == "TodoInvalidRequest", invalid);
        var unchanged = Require(await actor.Post(Path + "/Retrieve", new { privateList.Id }), "reread after rejecting invalid nested item");
        Check("invalid replacement leaves revision and both original child rows unchanged", stored.GetRawText() == unchanged.GetRawText());

        var race = await Task.WhenAll(new[] { "alpha", "beta" }.Select(writer => actor.Post(Path + "/Update", new
        {
            privateList.Id, privateList.Revision, Name = PersonalName, Description = writer,
            Items = new[] { new Item(writer + " only item", "Winning note", true) }
        })));
        var winner = race.Single(reply => reply.Success);
        var current = Identity(winner.Value);
        Check("two concurrent replacements using one revision commit once and reject the stale request", current.Id == privateList.Id &&
            current.Revision == "2" && race.Single(reply => !reply.Success).ErrorCode == "TodoRevisionConflict");
        var committed = Require(await actor.Post(Path + "/Retrieve", new { current.Id }), "read the single committed replacement");
        string writer = committed.GetProperty("Description").GetString()!;
        Check("winning revision contains only its own replacement child rows", writer is "alpha" or "beta" &&
            Items(committed, "Items") is [var winningItem] && winningItem.GetProperty("Name").GetString() == writer + " only item" &&
            winningItem.GetProperty("Completed").GetBoolean());
        var staleDelete = await actor.Post(Path + "/Delete", privateList);
        Check("Delete rejects the prior revision", staleDelete.ErrorCode == "TodoRevisionConflict", staleDelete);

        await using var sql = new SqlConnection(database);
        await sql.OpenAsync(token);
        using var query = new SqlCommand("""
            SELECT OwnerId, Revision, Name FROM dbo.PersonalTodo WHERE Id IN (@mine, @theirs) ORDER BY Id;
            """, sql);
        query.Parameters.AddWithValue("@mine", long.Parse(current.Id, CultureInfo.InvariantCulture));
        query.Parameters.AddWithValue("@theirs", long.Parse(adminList.Id, CultureInfo.InvariantCulture));
        await using (var reader = await query.ExecuteReaderAsync(token))
        {
            Check("independent SQL proves that each list stores its authenticated owner and committed revision",
                await reader.ReadAsync(token) && reader.GetInt32(0) == actorId && reader.GetInt64(1) == 2 && reader.GetString(2) == PersonalName &&
                await reader.ReadAsync(token) && reader.GetInt32(0) == adminId && reader.GetInt64(1) == 1 && reader.GetString(2) == AdminName &&
                !await reader.ReadAsync(token));
        }
        Require(await actor.Post(Path + "/Delete", current), "delete private list with its current revision");
        await DenyUnavailable(actor, "Retrieve", current.Id, value => new { Id = value });
        var remaining = Require(await actor.Post(Path + "/List", new { }), "list after deleting private checklist");
        Check("deleting one owner's list does not remove another owner's list", Items(remaining, "Entities").Length == 0 &&
            (await admin.Post(Path + "/Retrieve", new { adminList.Id })).Success);
        using var children = new SqlCommand("SELECT COUNT(*) FROM dbo.PersonalTodoItem WHERE TodoId = @id;", sql);
        children.Parameters.AddWithValue("@id", long.Parse(current.Id, CultureInfo.InvariantCulture));
        Check("SQL confirms deletion removes the private checklist's nested rows", await children.ExecuteScalarAsync(token) is 0);
        return new(AdminName);
    }

    private static async Task CheckExports(Session admin, Session actor, string privateId, string adminId, CancellationToken token)
    {
        actor.SetCulture("vi-VN");
        var summary = await Export(actor, new { }, "Personal-Checklists.xlsx", token);
        Check("06A Todo workbook localizes headers and includes only the caller's list and its saved counts",
            summary.Length == 2 && summary[0].SequenceEqual(["Tên danh sách", "Mô tả", "Các mục", "Đã hoàn thành"]) &&
            summary[1].SequenceEqual([PersonalName, "Tài liệu và kiểm tra", "2", "1"]));
        var administrator = await Export(admin, new { Id = adminId }, "Checklist-Items.xlsx", token);
        Check("06A Todo administrator workbook contains only that account's requested checklist items",
            administrator.Length == 2 && administrator[1][0] == "Sole administrator item");
        actor.SetCulture("en-US");
        var items = await Export(actor, new { Id = privateId }, "Checklist-Items.xlsx", token);
        Check("06A Todo saved items workbook preserves persisted positions, notes and completion",
            items.Length == 3 && items[0].SequenceEqual(["Item name", "Item description", "Completed"]) &&
            items[1].SequenceEqual(["Second named but first position", "First note", "Yes"]) &&
            items[2].SequenceEqual(["First named but second position", "=1+1", "No"]));
    }

    private static async Task<string[][]> Export(Session session, object request, string fileName, CancellationToken token)
    {
        using var response = await session.PostResponse(Path + "/Export", request);
        var disposition = response.Content.Headers.ContentDisposition;
        Check($"06A Todo returns an uncached {fileName} workbook (HTTP {(int)response.StatusCode})",
            response.IsSuccessStatusCode && response.Headers.CacheControl?.NoStore == true &&
            response.Content.Headers.ContentType?.MediaType == "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" &&
            disposition?.DispositionType == "attachment" && disposition.FileNameStar == fileName);
        using var bytes = new MemoryStream(await response.Content.ReadAsByteArrayAsync(token));
        using var archive = new ZipArchive(bytes);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var sharedStream = archive.GetEntry("xl/sharedStrings.xml")?.Open();
        var shared = sharedStream is null ? [] : XDocument.Load(sharedStream).Descendants(ns + "si").Select(element => element.Value).ToArray();
        using var sheetStream = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var sheet = XDocument.Load(sheetStream);
        Check("06A Todo workbook contains plain data cells without formulas or external links",
            !sheet.Descendants(ns + "f").Any() && !archive.Entries.Any(entry => entry.FullName.StartsWith("xl/externalLinks/", StringComparison.Ordinal)));
        return sheet.Descendants(ns + "row").Select(row => row.Elements(ns + "c").Select(cell =>
        {
            var value = cell.Element(ns + "v")?.Value;
            return (string?)cell.Attribute("t") switch
            {
                "s" => shared[int.Parse(value!, CultureInfo.InvariantCulture)],
                "inlineStr" => cell.Element(ns + "is")?.Value ?? "",
                _ => value ?? ""
            };
        }).ToArray()).ToArray();
    }

    private static async Task DenyUnavailable(Session session, string action, string id, Func<string, object> request)
    {
        var hidden = await session.Post(Path + "/" + action, request(id));
        var missing = await session.Post(Path + "/" + action, request(MissingId));
        Check(action + " makes other users' IDs unavailable even to administrators and returns the same error as a missing ID",
            hidden.ErrorCode == "TodoUnavailable" && hidden.Status == missing.Status && missing.ErrorCode == hidden.ErrorCode &&
            hidden.Value.GetProperty("Error").GetRawText() == missing.Value.GetProperty("Error").GetRawText(), hidden);
    }

    private static JsonElement[] Items(JsonElement container, string field) => container.GetProperty(field).EnumerateArray().ToArray();

    private static JsonElement Require(Reply reply, string action)
    {
        Check(action, reply.Success, reply);
        return reply.Value;
    }

    private static Document Identity(JsonElement value) => new(value.GetProperty("Id").GetString()!, value.GetProperty("Revision").GetString()!);

    private static void Check(string label, bool passed, Reply? reply = null)
    {
        if (!passed)
            throw new FixtureFailure($"FAIL 05C-UTIL-01 {label}{(reply is null ? "" : $" (HTTP {(int)reply.Status}, code {reply.SafeErrorCode})")}");
        Console.WriteLine("PASS 05C-UTIL-01 " + label);
    }

    internal sealed record BrowserFixture(string AdminName);
    private sealed record Document(string Id, string Revision);
    private sealed record Item(string Name, string Description, bool Completed);
}
