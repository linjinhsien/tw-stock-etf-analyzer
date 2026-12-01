using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace TwStock.Infrastructure.Persistence;

/// <summary>
/// Bulk "INSERT … ON CONFLICT DO UPDATE" for any mapped entity (REQ-STO-4). Table, column, key and value-converter
/// information come from the EF model, so stored formats always match what EF reads back.
/// All rows go through one prepared command inside one transaction, which is fast in SQLite and has no parameter limit.
/// </summary>
internal static class SqliteUpsert
{
    public static async Task<int> UpsertAsync<T>(AppDbContext db, IEnumerable<T> rows, CancellationToken ct)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(rows);

        var entity = db.Model.FindEntityType(typeof(T)) ?? throw new InvalidOperationException($"{typeof(T).Name} is not mapped.");
        var table = entity.GetTableName()!;
        var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
        var properties = entity.GetProperties().ToList();
        var keyNames = entity.FindPrimaryKey()!.Properties.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        string Column(IProperty p) => "\"" + p.GetColumnName(store) + "\"";

        var columns = string.Join(", ", properties.Select(Column));
        var values = string.Join(", ", properties.Select((_, i) => "$p" + i));
        var conflict = string.Join(", ", properties.Where(p => keyNames.Contains(p.Name)).Select(Column));
        var updates = properties.Where(p => !keyNames.Contains(p.Name)).Select(p => $"{Column(p)} = excluded.{Column(p)}").ToList();
        var onConflict = updates.Count == 0 ? "DO NOTHING" : "DO UPDATE SET " + string.Join(", ", updates);
        var sql = $"INSERT INTO \"{table}\" ({columns}) VALUES ({values}) ON CONFLICT ({conflict}) {onConflict};";

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await using var cmd = (SqliteCommand)db.Database.GetDbConnection().CreateCommand();
            cmd.Transaction = (SqliteTransaction)tx.GetDbTransaction();
            cmd.CommandText = sql;
            var parameters = properties.Select((_, i) => cmd.Parameters.Add(new SqliteParameter("$p" + i, null))).ToArray();

            var count = 0;
            foreach (var row in rows)
            {
                ct.ThrowIfCancellationRequested();
                for (var i = 0; i < properties.Count; i++)
                {
                    var p = properties[i];
                    var value = p.PropertyInfo?.GetValue(row) ?? p.FieldInfo?.GetValue(row);
                    var converter = p.GetValueConverter() ?? p.GetTypeMapping().Converter;
                    if (value is not null && converter is not null)
                    {
                        value = converter.ConvertToProvider(value);
                    }

                    parameters[i].Value = value ?? DBNull.Value;
                }

                count += await cmd.ExecuteNonQueryAsync(ct) > 0 ? 1 : 0;
            }

            await tx.CommitAsync(ct);
            return count;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
