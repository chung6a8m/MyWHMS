using System.Globalization;
using System.Text.Json;
using Npgsql;
using static PostgresFixture.CatalogHttpContext;

namespace PostgresFixture;

internal static partial class CatalogBrowserCases
{
    private sealed record GridAction(string Path, string Column, string? Search = null,
        string? ParentField = null, int? ParentId = null, string? ParentName = null);
    private sealed record ExcelActor(string Role, int Id, string Username, GridAction[] Grids);
    private sealed record ExcelGrid(GridAction Action, string[] Columns, string[] English, string[] Vietnamese,
        int[] InitialIds, Dictionary<int, object?[]> Rows);
    private const string BookProduct = "PG02 XLSX Sữa";
    private const string BookWarehouse = "PG02 XLSX Kho Á";
    private const string FormulaLiteral = "=1+1";
    private const string BookPrice = "9999999999999.123456";
    private const string BookFactor = "9999999999.123456789";
    private const string BookTax = "7.125001";
    private static readonly string[] BookCultures = ["vi-VN", "en-US"];

    // Expected column order and captions are fixed independently of the browser,
    // export request and workbook. Hidden contact parent fields are filters only.
    private static (string Fields, string English, string Vietnamese) BookLayout(ExportDescriptor d)
    {
        string party = d.Table.StartsWith("Customer", StringComparison.Ordinal) ? "Customer" : "Vendor";
        string vi = party == "Customer" ? "khách hàng" : "nhà cung cấp";
        return d.Table switch
        {
            "CompanySettings" => ("Id|Name|Description|BaseCurrency|DisplayDecimals|BusinessTimeZone|Street|City|State|ZipCode|Country|PhoneNumber|FaxNumber|EmailAddress|Website",
                "ID|Name|Description|Base Currency|Display Decimals|Business Time Zone|Street|City|State|Zip Code|Country|Phone Number|Fax Number|Email Address|Website",
                "ID|Tên công ty|Mô tả|Đồng tiền cơ sở|Số chữ số thập phân hiển thị|Múi giờ nghiệp vụ|Địa chỉ|Thành phố|Tỉnh hoặc bang|Mã bưu chính|Quốc gia|Số điện thoại|Số fax|Địa chỉ email|Trang web"),
            "NumberSequence" => ("Id|SequenceKey|Prefix|LastValue", "ID|Sequence Key|Prefix|Last Value", "ID|Khóa dãy số|Tiền tố|Giá trị cuối đã cấp"),
            "Tax" => ("Id|Name|Description|PercentageText", "ID|Name|Description|Percentage", "ID|Tên thuế|Mô tả|Thuế suất (%)"),
            "Product" => ("Id|Number|Name|Description|Physical|UnitPriceDisplay|BaseUnitMeasureName|ProductGroupName",
                "ID|Number|Name|Description|Physical|Unit Price|Base Unit Measure Name|Product Group Name",
                "ID|Mã sản phẩm|Tên sản phẩm|Mô tả|Sản phẩm vật lý|Đơn giá|Đơn vị tính cơ sở|Nhóm sản phẩm"),
            "ProductUnitConversion" => ("Id|ProductNumber|UnitMeasureName|FactorText",
                "ID|Product Number|Unit Measure Name|Factor", "ID|Mã sản phẩm|Đơn vị tính|Hệ số quy đổi"),
            "CustomerContact" or "VendorContact" => (
                $"Id|Number|Name|Description|JobTitle|PhoneNumber|EmailAddress|{party}Number",
                $"ID|Number|Name|Description|Job Title|Phone Number|Email Address|{party} Number",
                $"ID|Mã liên hệ|Tên người liên hệ|Mô tả|Chức danh|Số điện thoại|Địa chỉ email|Mã {vi}"),
            "Customer" or "Vendor" => (
                $"Id|Number|Name|Description|Street|City|State|ZipCode|Country|PhoneNumber|FaxNumber|EmailAddress|Website|WhatsApp|LinkedIn|Facebook|Instagram|TwitterX|TikTok|{party}GroupName|{party}CategoryName",
                $"ID|Number|Name|Description|Street|City|State|Zip Code|Country|Phone Number|Fax Number|Email Address|Website|Whats App|Linked In|Facebook|Instagram|Twitter X|Tik Tok|{party} Group Name|{party} Category Name",
                $"ID|Mã {vi}|Tên {vi}|Mô tả|Địa chỉ|Thành phố|Tỉnh hoặc bang|Mã bưu chính|Quốc gia|Số điện thoại|Số fax|Địa chỉ email|Trang web|WhatsApp|LinkedIn|Facebook|Instagram|X (Twitter)|TikTok|Nhóm {vi}|Phân loại {vi}"),
            "Warehouse" or "UnitMeasure" or "ProductGroup" or "CustomerGroup" or "CustomerCategory" or
                "VendorGroup" or "VendorCategory" => ("Id|Name|Description", "ID|Name|Description", $"ID|{d.Vietnamese}|Mô tả"),
            _ => throw new InvalidOperationException("Unmapped browser export " + d.Table)
        };
    }

    private static async Task<(ExcelActor[] Actors, Dictionary<string, ExcelGrid> Grids, int SpecificId)>
        PrepareWorkbooks(PostgresDatabase database, Uri address, string directory, CancellationToken token)
    {
        var transports = new List<object>();
        using var admin = new HttpCases.Session(address, transports, safeAuthEvidence: true);
        Require((await admin.Login("admin", database.Password, database.AdminId, token)).Success &&
            admin.AuthenticatedCookie, "Workbook setup login failed");
        await using var sql = await database.Open(token);
        async Task<HttpCases.Result> Setup(string route, object body)
        {
            var response = await admin.Service(route, body, token);
            Require(response.Success && response.RequestUsedInitialCookie, $"Workbook setup failed {route} {response.Status} {response.Code}");
            return response;
        }
        async Task<int> Create(string module, object entity) =>
            (await Setup(module + "/Create", new { Entity = entity })).Json.GetProperty("EntityId").GetInt32();
        async Task<int> Named(string table, string name) => (int)(await PostgresDatabase.Row(sql,
            $"SELECT \"Id\" FROM dbo.\"{table}\" WHERE \"Name\" COLLATE \"C\"=@name", token, PostgresDatabase.P("name", name)))[0]!;

        // Deliberately reuse the successfully persisted accent pairs and unfiltered
        // conversion set. The additional rows are created only after all live edits.
        int specific = await Named("Warehouse", ScopeWarehouseNames[0]);
        int other = await Create(Module("Warehouse"), new { Name = BookWarehouse, Description = FormulaLiteral });
        Require(specific != other && other == await Named("Warehouse", BookWarehouse), "Two distinct persisted warehouse identities required");
        await Create(Module("Product"), new
        {
            Name = BookProduct, Description = FormulaLiteral, Physical = true, UnitPriceText = BookPrice,
            BaseUnitMeasureId = await Named("UnitMeasure", LookupLabels[0]), ProductGroupId = await Named("ProductGroup", LookupLabels[1])
        });
        var parents = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string party in new[] { "Customer", "Vendor" })
        {
            foreach (string suffix in new[] { "Group", "Category" })
                await Create(Module(party + suffix), new { Name = "Excluded classification" });
            foreach (var variant in LookupVariants)
            {
                int parent = await Named(party, $"PG02 Lookup {party} {variant}");
                if (variant == "plain") parents.Add(party, parent);
                await Create(Module(party + "Contact"), E((party + "Id", parent),
                    ("Name", variant == "plain" ? "Liên hệ Á" : "Excluded contact"), ("JobTitle", "Fixture Role"),
                    ("PhoneNumber", "0123456789"), ("EmailAddress", "contact@example.test")));
            }
        }
        Require(Exports.Length == 16, "The browser requires all sixteen module grids");
        var grids = new Dictionary<string, ExcelGrid>(StringComparer.Ordinal);
        foreach (var descriptor in Exports)
        {
            var grid = await ReadGrid(sql, descriptor, parents, token);
            grids.Add(grid.Action.Path, grid);
        }
        var warehouse = grids[Module("Warehouse")];
        Require(warehouse.Rows.Keys.Order().SequenceEqual(new[] { specific, other }.Order()), "Wrong warehouse SQL corpus");
        GridAction action = warehouse.Action with { Search = null };
        var actors = new List<ExcelActor> { new("admin", database.AdminId, "admin", grids.Values.Select(g => g.Action).ToArray()) };
        var grants = new List<object>();
        foreach (var role in new[] { "empty", "specific", "all", "no-export", "no-view" })
        {
            string username = "pg02excel" + role.Replace("-", "");
            int user = await Create("Administration/User", new { Username = username, DisplayName = "PG02 Excel " + role,
                Email = username + "@example.invalid", Password = database.Password, PasswordConfirm = database.Password });
            string[] keys = ["MasterData:Read", "Settings:Read", .. (role == "no-view" ? Array.Empty<string>() : new[] { "Warehouse:View" }),
                .. (role == "no-export" ? Array.Empty<string>() : new[] { "Warehouse:Export" })];
            await Setup("Administration/UserPermission/Update", new { UserID = user,
                Permissions = keys.Select(key => new { PermissionKey = key, Granted = true }).ToArray() });
            bool all = role is "all" or "no-export" or "no-view";
            int? allowed = role == "specific" ? specific : null;
            if (role != "empty")
                await Create("WarehouseSecurity/UserWarehouseGrant", new { UserId = user, WarehouseId = allowed, AllWarehouses = all });
            var actual = await PostgresDatabase.Row(sql, """
                SELECT u."UserId", u."IsActive",
                    ARRAY(SELECT p."PermissionKey"::text FROM dbo."UserPermissions" p
                          WHERE p."UserId"=u."UserId" AND p."Granted" ORDER BY p."PermissionKey" COLLATE "C"),
                    (SELECT count(*) FROM dbo."UserPermissions" WHERE "UserId"=u."UserId"),
                    (SELECT count(*) FROM dbo."UserWarehouseGrant" WHERE "UserId"=u."UserId"),
                    (SELECT count(*) FROM dbo."UserWarehouseGrant" WHERE "UserId"=u."UserId" AND "AllWarehouses" AND "WarehouseId" IS NULL),
                    ARRAY(SELECT "WarehouseId" FROM dbo."UserWarehouseGrant" WHERE "UserId"=u."UserId" AND NOT "AllWarehouses")
                FROM dbo."Users" u WHERE u."Username"=@name
                """, token, PostgresDatabase.P("name", username));
            Require((int)actual[0]! == user && Convert.ToInt32(actual[1]) == 1 &&
                ((string[])actual[2]!).SequenceEqual(keys.Order(StringComparer.Ordinal)) && (long)actual[3]! == keys.Length &&
                (long)actual[4]! == (role == "empty" ? 0 : 1) && (long)actual[5]! == (all ? 1 : 0) &&
                ((int[])actual[6]!).SequenceEqual(allowed.HasValue ? new[] { specific } : Array.Empty<int>()), "Unexpected persisted workbook grants " + role);
            grants.Add(new { role, username, user, keys, all, allowed, actual });
            GridAction[] actions = role == "no-export" ? [action, grids[Module("Product")].Action, grids[Module("Tax")].Action] : [action];
            actors.Add(new(role, user, username, actions));
        }
        Require(actors.Select(x => x.Id).Distinct().Count() == 6, "Expected six distinct XLSX logins");
        File.WriteAllText(Path.Combine(directory, "setup.json"), JsonSerializer.Serialize(new { transports, grants, specific, other, actors }, Receipt.Json));
        File.WriteAllText(Path.Combine(directory, "sql.json"), JsonSerializer.Serialize(grids, Receipt.Json));
        return (actors.ToArray(), grids, specific);
    }

    private static async Task<ExcelGrid> ReadGrid(NpgsqlConnection sql, ExportDescriptor d,
        Dictionary<string, int> parents, CancellationToken token)
    {
        string table = d.Table;
        var layout = BookLayout(d);
        var columns = layout.Fields.Split('|');
        var english = layout.English.Split('|');
        var vietnamese = layout.Vietnamese.Split('|');
        int focus = Array.IndexOf(columns, d.Column);
        Require(focus >= 0 && columns.Length == english.Length && columns.Length == vietnamese.Length &&
            english[focus] == d.English && vietnamese[focus] == d.Vietnamese, "Workbook descriptor drift " + table);

        // All identifiers are from the closed layout above. Read typed values
        // independently of the application List, toolbar payload and row order.
        static string Related(string source, string fk, string field) =>
            $"(SELECT r.\"{field}\" FROM dbo.\"{source}\" r WHERE r.\"Id\"=e.\"{fk}\")";
        static string Project(string column) => column switch
        {
            "UnitPriceDisplay" => "e.\"UnitPrice\"",
            "PercentageText" => "e.\"Percentage\"",
            "FactorText" => "e.\"Factor\"",
            "BaseUnitMeasureName" => Related("UnitMeasure", "BaseUnitMeasureId", "Name"),
            "ProductNumber" or "CustomerNumber" or "VendorNumber" => Related(column[..^6], column[..^6] + "Id", "Number"),
            "UnitMeasureName" or "ProductGroupName" or "CustomerGroupName" or "CustomerCategoryName" or
                "VendorGroupName" or "VendorCategoryName" => Related(column[..^4], column[..^4] + "Id", "Name"),
            _ => $"e.\"{column}\""
        };
        var rows = new Dictionary<int, object?[]>();
        var query = $"SELECT {string.Join(',', columns.Select(Project))} FROM dbo.\"{table}\" e ORDER BY e.\"Id\"";
        await using (var command = new NpgsqlCommand(query, sql))
        await using (var reader = await command.ExecuteReaderAsync(token))
        {
            while (await reader.ReadAsync(token))
            {
                int id = reader.GetInt32(0);
                var values = new object?[columns.Length - 1];
                for (int i = 1; i < columns.Length; i++)
                {
                    if (reader.IsDBNull(i)) continue;
                    values[i - 1] = columns[i] switch
                    {
                        "UnitPriceDisplay" or "PercentageText" => reader.GetDecimal(i).ToString("F6", CultureInfo.InvariantCulture),
                        "FactorText" => reader.GetDecimal(i).ToString("F9", CultureInfo.InvariantCulture),
                        "DisplayDecimals" => (int)reader.GetInt16(i),
                        _ => reader.GetValue(i)
                    };
                }
                rows.Add(id, values);
            }
        }
        Dictionary<int, object?[]> selected = [];
        void Expect(params object?[] values)
        {
            var matches = rows.Where(x => x.Value.SequenceEqual(values)).ToArray();
            Require(values.Length == columns.Length - 1 && matches.Length == 1,
                $"Expected one exact {table} SQL row {JsonSerializer.Serialize(values)}, observed {JsonSerializer.Serialize(rows)}");
            selected.Add(matches[0].Key, values);
        }

        string? search = null;
        string? parentField = null, parentName = null;
        int? parentId = null;
        string party = table.StartsWith("Customer", StringComparison.Ordinal) ? "Customer" : "Vendor";
        string number = party == "Customer" ? "CST-000001" : "VND-000001";
        switch (table)
        {
            case "CompanySettings":
                Expect("MyWHMS", null, "VND", 0, "Asia/Ho_Chi_Minh", null, null, null, null, null, null, null, null, null);
                break;
            case "NumberSequence":
                search = "Product";
                Expect(search, "PRD", 5);
                break;
            case "Tax":
                search = "01R browser tax English";
                Expect(search, null, BookTax);
                break;
            case "Warehouse":
                search = BookWarehouse;
                Expect(ScopeWarehouseNames[0], ScopeOriginal);
                Expect(BookWarehouse, FormulaLiteral);
                break;
            case "Product":
                search = BookProduct;
                Expect("PRD-000005", BookProduct, FormulaLiteral, true, BookPrice, LookupLabels[0], LookupLabels[1]);
                break;
            case "ProductUnitConversion":
                Expect("PRD-000001", "01R browser alternate", BookFactor);
                Expect("PRD-000002", "01R browser alternate", BookFactor);
                foreach (var label in LookupLabels) Expect("PRD-000001", label, "2.000000000");
                break;
            case "Customer" or "Vendor":
                search = $"PG02 Lookup {party} plain";
                Expect(number, search, null, "Synthetic street", "Hai Phong", "Hai Phong", "180000", null, "0000000000",
                    null, "fixture@example.invalid", null, null, null, null, null, null, null, LookupLabels[0], LookupLabels[0]);
                Require(selected.Keys.Single() == parents[party], "Wrong parent ID " + party);
                break;
            case "CustomerContact" or "VendorContact":
                parentField = party + "Id";
                parentId = parents[party];
                parentName = $"PG02 Lookup {party} plain";
                Expect(party == "Customer" ? "CC-000001" : "VC-000001", "Liên hệ Á", null, "Fixture Role",
                    "0123456789", "contact@example.test", number);
                Require(rows.Values.Count(x => Equals(x[1], "Excluded contact") &&
                    Equals(x[^1], party == "Customer" ? "CST-000002" : "VND-000002")) == 1, "Missing contact on excluded parent");
                break;
            default:
                search = "PG02 Lookup";
                foreach (var label in LookupLabels) Expect(label, null);
                break;
        }
        int total = table switch
        {
            "CompanySettings" => 1, "NumberSequence" or "Product" => 5, "UnitMeasure" or "ProductUnitConversion" => 4,
            "ProductGroup" or "CustomerGroup" or "CustomerCategory" or "VendorGroup" or "VendorCategory" => 3,
            _ => 2
        };
        Require(rows.Count == total && rows.Keys.All(id => id > 0), $"Unexpected SQL population for {table}: {rows.Count}");
        return new(new(Module(table), d.Column, search, parentField, parentId, parentName),
            columns, english, vietnamese, rows.Keys.ToArray(), selected);
    }
}
