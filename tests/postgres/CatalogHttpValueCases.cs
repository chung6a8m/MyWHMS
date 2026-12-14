using System.Globalization;
using static PostgresFixture.CatalogHttpContext;
using static PostgresFixture.CatalogHttpCrudCases;

namespace PostgresFixture;

internal static class CatalogHttpValueCases
{
    internal sealed record Rejection(Response Response, string Before, string After, bool ErrorMatches)
    {
        public bool Unchanged => Before == After;
        public bool Passed => ErrorMatches && Unchanged;
    }
    public static async Task<Rejection> Reject(CatalogHttpContext f, string table, string action, object body, string code,
        string? arguments = null, HttpCases.Session? session = null, int status = 400, params string[] also)
    {
        var tables = new[] { table }.Concat(also).ToArray();
        var before = await f.Snapshot(tables);
        var response = await f.Call(table, action, body, "negative/" + table + "/" + code, session);
        var after = await f.Snapshot(tables);
        return new(response, before, after, Error(response, code, arguments, status));
    }
    public static async Task Run(CatalogHttpContext f)
    {
        await Required(f);
        await References(f);
        await Dependencies(f);
        await DecimalValues(f);
        await SettingsAndConversion(f);
        await CatalogHttpNumberCases.Run(f);
    }
    private static async Task Required(CatalogHttpContext f)
    {
        foreach (var table in new[] { "Warehouse", "UnitMeasure", "ProductGroup", "Product", "CustomerGroup", "CustomerCategory", "Customer", "CustomerContact",
            "VendorGroup", "VendorCategory", "Vendor", "VendorContact", "Tax", "CompanySettings", "UserWarehouseGrant" })
        {
            var child = "required/" + table;
            var field = table == "UserWarehouseGrant" ? "UserId" : "Name";
            foreach (var mode in table == "UserWarehouseGrant" ? new[] { "omitted", "null" } : ["omitted", "null", "empty", "trim"])
            {
                var input = table == "CompanySettings" ? E(("Description", "omitted Name remains valid")) : f.Payload(table);
                if (mode == "omitted") input.Remove(field);
                else input[field] = mode == "null" ? null : mode == "empty" ? "" : " \t\u3000";
                if (table == "CompanySettings" && mode == "omitted")
                {
                    var old = await f.Stored(table, 1); var counters = await f.Rows("NumberSequence");
                    var response = await f.Call(table, "Update", E(("EntityId", 1), ("Entity", input)), "C/" + child + "/omitted");
                    var stored = await f.Stored(table, 1); var expected = Merge(old, ("Description", input["Description"]));
                    f.Check("C", child, mode, response.Result.Success && Same(expected, stored) && Same(counters, await f.Rows("NumberSequence")),
                        "Omitted Name is a partial patch preserving Name", new { response.Observation, before = old, after = stored });
                    await f.Update(table, 1, E(("Description", old["Description"])));
                }
                else
                {
                    var action = table == "CompanySettings" ? "Update" : "Create";
                    var rejected = await Reject(f, table, action, ActionBody(table, action, 1, input), "Required", field);
                    f.Check("C", child, mode, rejected.Passed, "400/Required(" + field + "), table and counters unchanged", rejected);
                }
            }
        }
    }
    private static async Task References(CatalogHttpContext f)
    {
        foreach (var (table, field) in new (string, string)[]
        {
            ("Product", "BaseUnitMeasureId"), ("Product", "ProductGroupId"), ("ProductUnitConversion", "ProductId"), ("ProductUnitConversion", "UnitMeasureId"),
            ("Customer", "CustomerGroupId"), ("Customer", "CustomerCategoryId"), ("Vendor", "VendorGroupId"), ("Vendor", "VendorCategoryId"),
            ("CustomerContact", "CustomerId"), ("VendorContact", "VendorId"), ("UserWarehouseGrant", "UserId"), ("UserWarehouseGrant", "WarehouseId")
        })
        {
            var child = "reference/" + table + "/" + field;
            var input = Merge(f.Payload(table), (field, int.MaxValue));
            var create = await Reject(f, table, "Create", E(("Entity", input)), "ForeignKeyViolation");
            f.Check("C", child, "create.error", create.ErrorMatches, "400/ForeignKeyViolation; Arguments absent", create.Response.Observation);
            f.Check("C", child, "create.unchanged", create.Unchanged, create.Before, create.After);
            if (table == "ProductUnitConversion") continue;
            // A no-conversion target is required to reach Product's FK rather than BaseUnitChange.
            var id = table == "Product" ? await f.Create(table, f.Payload(table, "Http reference " + field)) : f.Ids[table];
            var update = await Reject(f, table, "Update", E(("EntityId", id), ("Entity", E((field, int.MaxValue)))), "ForeignKeyViolation");
            f.Check("C", child, "update.error", update.ErrorMatches, "400/ForeignKeyViolation; Arguments absent", update.Response.Observation);
            f.Check("C", child, "update.unchanged", update.Unchanged, update.Before, update.After);
            if (table == "Product") await f.Delete(table, id);
        }
        foreach (var table in new[] { "Product", "ProductUnitConversion" })
        {
            var patch = table == "Product" ? E(("Description", "missing target")) : E(("FactorText", "2.000000001"));
            var rejected = await Reject(f, table, "Update", E(("EntityId", int.MaxValue), ("Entity", patch)), "EntityNotFound");
            f.Check("C", "crud/" + table, "missing.update", rejected.Passed, "Missing target is 400/EntityNotFound, not a parent FK error", rejected);
        }
        foreach (var field in new[] { "ProductId", "UnitMeasureId" })
        {
            var changed = field == "ProductId" ? f.Excluded["Product"] : f.Excluded["UnitMeasure"];
            var rejected = await Reject(f, "ProductUnitConversion", "Update", E(("EntityId", f.Ids["ProductUnitConversion"]), ("Entity", E((field, changed)))), "ReadOnly", field);
            f.Check("C", "crud/ProductUnitConversion", "immutable." + field, rejected.Passed, "Changed immutable pair field is 400/ReadOnly(" + field + ")", rejected);
        }
    }
    private static async Task Dependencies(CatalogHttpContext f)
    {
        foreach (var (parent, childTable, alternate) in new (string, string, bool)[]
        {
            ("Warehouse", "UserWarehouseGrant", false), ("UnitMeasure", "Product", false), ("ProductGroup", "Product", false),
            ("Product", "ProductUnitConversion", false), ("UnitMeasure", "ProductUnitConversion", true),
            ("CustomerGroup", "Customer", false), ("CustomerCategory", "Customer", false), ("VendorGroup", "Vendor", false), ("VendorCategory", "Vendor", false),
            ("Customer", "CustomerContact", false), ("Vendor", "VendorContact", false)
        })
        {
            var child = "dependency/" + parent + "/" + childTable;
            var extraGrant = parent == "Warehouse" ? await f.Grant(f.Database.OrdinaryId, f.Ids["Warehouse"], false) : 0;
            var rejected = await Reject(f, parent, "Delete", E(("EntityId", alternate ? f.AlternateUnit : f.Ids[parent])), "RelatedRecordExist", also: [childTable]);
            f.Check("C", child, "delete.error", rejected.ErrorMatches, "400/RelatedRecordExist while the native dependency remains", rejected.Response.Observation);
            f.Check("C", child, "unchanged", rejected.Unchanged, rejected.Before, rejected.After);
            if (extraGrant != 0) await f.Delete("UserWarehouseGrant", extraGrant);
        }
    }
    private static async Task DecimalValues(CatalogHttpContext f)
    {
        foreach (var (table, field, valid, invalid, scale) in new (string, string, string[], string?[], int)[]
        {
            ("Product", "UnitPriceText", ["0", "9999999999999.123456", "9999999999999.999999"], [null, "", "-0.000001", "10000000000000", "0.0000001", "1,25", "1e2"], 6),
            ("ProductUnitConversion", "FactorText", ["0.000000001", "9999999999.123456789", "9999999999.999999999"], [null, "", "0", "-1", "10000000000", "0.0000000001", "1,25", "1e2"], 9),
            ("Tax", "PercentageText", ["0", "7.125001", "100"], [null, "", "-0.000001", "100.000001", "0.0000001", "1,25", "1e2"], 6)
        })
        {
            var child = "decimal/" + table; var id = f.Ids[table];
            for (int i = 0; i < valid.Length; i++)
            {
                var numeric = decimal.Parse(valid[i], CultureInfo.InvariantCulture); var literal = numeric.ToString("F" + scale, CultureInfo.InvariantCulture);
                var save = await f.Call(table, "Update", E(("EntityId", id), ("Entity", E((field, valid[i])))), "C/" + child + "/valid-" + i);
                var retrieve = await Retrieve(f, table, id, [field]); var list = await List(f, table, id, [field]);
                var stored = await f.Stored(table, id); var export = await f.ExportOne(table, id, "en-US", label: "C/" + child + "/valid-" + i + "/workbook");
                var expected = E((field, literal));
                f.Check("C", child, "valid-" + i, save.Result.Success && retrieve.Result.Success && JsonMatches(Entity(retrieve), expected) &&
                    Selection(list, [id]) && JsonMatches(Entities(list).Single(), expected) && Equals(stored[field[..^4]], numeric) &&
                    HiddenDecimalsAbsent(table, Entity(retrieve)) && HiddenDecimalsAbsent(table, Entities(list).Single()) && export.Passed,
                    new { input = valid[i], stringProjection = literal, numeric, scale },
                    new { save.Observation, retrieve = new { retrieve.Observation, retrieve.Result.Json }, list = new { list.Observation, list.Result.Json }, stored, workbook = export.Actual });
            }
            for (int i = 0; i < invalid.Length; i++)
            {
                var required = table != "Product" && i < 2;
                var rejected = await Reject(f, table, "Update", E(("EntityId", id), ("Entity", E((field, invalid[i])))), required ? "Required" : "InvalidDecimal", field);
                f.Check("C", child, "reject-" + i, rejected.Passed, new { input = invalid[i], code = required ? "Required" : "InvalidDecimal", arguments = field, noEffects = true }, rejected);
            }
            await f.Update(table, id, E((field, f.Expected[table][field])));
        }
    }
    private static async Task SettingsAndConversion(CatalogHttpContext f)
    {
        var original = await f.Stored("CompanySettings", 1);
        foreach (var (child, field, values, code) in new (string, string, object[], string)[]
        {
            ("currency-validation", "BaseCurrency", ["US", "US1"], "CurrencyCode"),
            ("display-precision", "DisplayDecimals", [-1, 7], "DisplayPrecision"),
            ("timezone-validation", "BusinessTimeZone", ["Fixture/NoSuchZone"], "TimeZone")
        })
        {
            var valids = field == "BaseCurrency" ? new object[] { "usd" } : field == "DisplayDecimals" ? [0, 6] : new object[] { "Asia/Bangkok" };
            for (int i = 0; i < valids.Length; i++)
            {
                var response = await f.Call("CompanySettings", "Update", E(("EntityId", 1), ("Entity", E((field, valids[i])))), "C/company/" + child + "/valid");
                var expected = field == "BaseCurrency" ? "USD" : valids[i];
                var stored = await f.Stored("CompanySettings", 1);
                f.Check("C", "company/" + child, valids.Length == 1 ? "valid" : "valid-" + i, response.Result.Success && StoredMatches(stored, E((field, expected))),
                    E((field, expected)), new { response.Observation, stored });
            }
            for (int i = 0; i < values.Length; i++)
            {
                var rejected = await Reject(f, "CompanySettings", "Update", E(("EntityId", 1), ("Entity", E((field, values[i])))), code, field);
                f.Check("C", "company/" + child, values.Length == 1 ? "invalid" : "invalid-" + i, rejected.Passed, "400/" + code + "(" + field + ") and no effects", rejected);
            }
        }
        await f.Update("CompanySettings", 1, original.Where(x => x.Key != "Id").ToDictionary(x => x.Key, x => x.Value));
        foreach (var (child, table, action, entity, code, arguments) in new (string, string, string, Dictionary<string, object?>, string, string?)[]
        {
            ("conversion/base-unit-duplicate", "ProductUnitConversion", "Create", E(("ProductId", f.Ids["Product"]), ("UnitMeasureId", f.Ids["UnitMeasure"]), ("FactorText", "1")), "BaseUnitConversion", "UnitMeasureId"),
            ("conversion/pair-duplicate", "ProductUnitConversion", "Create", f.Payload("ProductUnitConversion"), "UniqueViolation", null),
            ("product/base-change-with-conversion", "Product", "Update", E(("BaseUnitMeasureId", f.AlternateUnit)), "BaseUnitChange", "BaseUnitMeasureId")
        })
        {
            var rejected = await Reject(f, table, action, ActionBody(table, action, f.Ids[table], entity), code, arguments);
            f.Check("C", child, "error", rejected.ErrorMatches, "400/" + code + "; Arguments=" + (arguments ?? "omitted"), rejected.Response.Observation);
            f.Check("C", child, "unchanged", rejected.Unchanged, rejected.Before, rejected.After);
        }
    }
}
