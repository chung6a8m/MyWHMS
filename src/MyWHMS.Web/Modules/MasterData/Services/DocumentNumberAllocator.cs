using System.Data;
using System.Globalization;
using MyWHMS.Common;
using Serenity;
using Serenity.Data;
using Serenity.Services;

namespace MyWHMS.MasterData;

public static class DocumentNumberAllocator
{
    public static string Next(IUnitOfWork unitOfWork, string sequenceKey, ITextLocalizer? localizer = null)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentException.ThrowIfNullOrWhiteSpace(sequenceKey);
        if (sequenceKey.Length > 40)
            throw new ArgumentOutOfRangeException(nameof(sequenceKey));

        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        ProductUnitConfiguration.RequireReadCommitted(connection);
        using var command = connection.CreateCommand();

        command.CommandText = connection.GetDialect().ServerType == "Postgres" ? """
            UPDATE dbo."NumberSequence"
            SET "LastValue" = "LastValue" + 1
            WHERE "SequenceKey" = @SequenceKey AND "LastValue" < 2147483647
            RETURNING "Prefix", "LastValue";
            """ : """
            UPDATE dbo.NumberSequence
            SET LastValue = LastValue + 1
            OUTPUT inserted.Prefix, inserted.LastValue
            WHERE SequenceKey = @SequenceKey AND LastValue < 2147483647;
            """;
        var key = command.CreateParameter();
        key.ParameterName = "@SequenceKey";
        key.DbType = DbType.AnsiString;
        key.Size = 40;
        key.Value = sequenceKey;
        command.Parameters.Add(key);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new ValidationError("NumberSequenceUnavailable",
                MasterDataValidation.NumberSequenceUnavailable.ToString(localizer));

        return $"{reader.GetString(0)}-{reader.GetInt32(1).ToString("D6", CultureInfo.InvariantCulture)}";
    }
}
