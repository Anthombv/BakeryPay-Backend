using System.Data;
using Microsoft.Data.SqlClient;

namespace BakeryPay.Backend.Services.FingerprintInterchange;

internal static class SyntheticFingerprintExchange
{
    public static async Task<(Guid Id, byte[] RecordBytes)> StoreAndReadAsync(
        string connectionString, CancellationToken cancellationToken = default)
    {
        var record = SyntheticFingerprintRecord.Create();
        var id = Guid.NewGuid();
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var insert = new SqlCommand(
            "INSERT INTO dbo.SyntheticFingerprintRecords (Id, RecordBytes) VALUES (@Id, @RecordBytes);",
            connection, transaction);
        insert.Parameters.Add("@Id", SqlDbType.UniqueIdentifier).Value = id;
        insert.Parameters.Add("@RecordBytes", SqlDbType.VarBinary, -1).Value = record;
        await insert.ExecuteNonQueryAsync(cancellationToken);
        // Recupera por identificador los bytes que SQL Server acaba de guardar.
        await using var select = new SqlCommand(
            "SELECT RecordBytes FROM dbo.SyntheticFingerprintRecords WHERE Id = @Id;",
            connection, transaction);
        select.Parameters.Add("@Id", SqlDbType.UniqueIdentifier).Value = id;
        if (await select.ExecuteScalarAsync(cancellationToken) is not byte[] recovered || !record.AsSpan().SequenceEqual(recovered))
            throw new InvalidOperationException("Los bytes recuperados de SQL Server no coinciden con el registro generado.");

        await transaction.CommitAsync(cancellationToken);
        return (id, recovered);
    }
}
