using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.Storage;

public sealed record PrivateFileTable(string Table, string IdColumn, string OwnerColumn, string Kind);

/// <summary>Explicit operator command, after reviewed preparation SQL. Copies bytes, verifies them, then stores references.
/// Never drops content or applies migrations. The final reviewed migration refuses unconverted rows.</summary>
public sealed class PrivateFileCutover<TDb>(TDb db, IPrivateFileStorage storage, IReadOnlyList<PrivateFileTable> tables) where TDb : DbContext
{
    public async Task<int> CopyAsync(CancellationToken ct)
    {
        if (!db.Database.IsNpgsql()) throw new InvalidOperationException("Private file cutover requires PostgreSQL.");
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            var connection=(NpgsqlConnection)db.Database.GetDbConnection();var count=0;
            using var quote=new NpgsqlCommandBuilder();
            foreach(var table in tables)
            {
                var target=quote.QuoteIdentifier(table.Table);var idColumn=quote.QuoteIdentifier(table.IdColumn);var ownerColumn=quote.QuoteIdentifier(table.OwnerColumn);
                await using(var inspect=new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM information_schema.columns WHERE table_schema=current_schema() AND table_name=@table AND column_name='content')",connection))
                {
                    inspect.Parameters.AddWithValue("table",table.Table);
                    if(!(bool)(await inspect.ExecuteScalarAsync(ct))!)continue;
                }
                while(true)
                {
                    await using var tx=await connection.BeginTransactionAsync(ct);
                    await using var select=new NpgsqlCommand($"SELECT {idColumn},{ownerColumn},content FROM {target} WHERE object_key IS NULL AND content IS NOT NULL ORDER BY {idColumn} LIMIT 1 FOR UPDATE",connection,tx);
                    Guid id,owner;byte[] bytes;
                    await using(var reader=await select.ExecuteReaderAsync(ct))
                    {
                        if(!await reader.ReadAsync(ct)){await reader.DisposeAsync();await tx.CommitAsync(ct);break;}
                        id=reader.GetGuid(0);owner=reader.GetGuid(1);bytes=reader.GetFieldValue<byte[]>(2);
                    }
                    var key=$"{table.Kind}-{owner:N}-{id:N}.bin";
                    var checksum=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                    try { await storage.ReadAsync(table.Kind,owner,key,checksum,bytes.Length,ct); }
                    catch(PrivateFileException error) when(error.Code=="PRIVATE_FILE_MISSING_OR_SIZE_MISMATCH")
                    { await storage.PutAsync(table.Kind,owner,id,bytes,ct); }
                    await storage.ReadAsync(table.Kind,owner,key,checksum,bytes.Length,ct);
                    await using var update=new NpgsqlCommand($"UPDATE {target} SET object_key=@key,checksum_sha256=@hash,size=@size WHERE {idColumn}=@id AND object_key IS NULL",connection,tx);
                    update.Parameters.AddWithValue("key",key);update.Parameters.AddWithValue("hash",checksum);update.Parameters.AddWithValue("size",bytes.Length);update.Parameters.AddWithValue("id",id);
                    if(await update.ExecuteNonQueryAsync(ct)!=1)throw new InvalidOperationException("Private file cutover row changed.");
                    await tx.CommitAsync(ct);count++;
                }
            }
            await VerifyAsync(ct);
            return count;
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    public async Task<int> VerifyAsync(CancellationToken ct)
    {
        var opened=db.Database.GetDbConnection().State!=System.Data.ConnectionState.Open;
        if(opened)await db.Database.OpenConnectionAsync(ct);
        try
        {
            var connection=(NpgsqlConnection)db.Database.GetDbConnection();var count=0;using var quote=new NpgsqlCommandBuilder();
            foreach(var table in tables)
            {
                await using var command=new NpgsqlCommand($"SELECT {quote.QuoteIdentifier(table.OwnerColumn)},object_key,checksum_sha256,size FROM {quote.QuoteIdentifier(table.Table)}",connection);
                await using var reader=await command.ExecuteReaderAsync(ct);
                while(await reader.ReadAsync(ct))
                {
                    if(reader.IsDBNull(1)||reader.IsDBNull(2)||reader.IsDBNull(3))throw new InvalidOperationException("Private file cutover has unconverted rows; content must be retained.");
                    await storage.ReadAsync(table.Kind,reader.GetGuid(0),reader.GetString(1),reader.GetString(2),reader.GetInt32(3),ct);count++;
                }
            }
            return count;
        }
        finally{if(opened)await db.Database.CloseConnectionAsync();}
    }
}
