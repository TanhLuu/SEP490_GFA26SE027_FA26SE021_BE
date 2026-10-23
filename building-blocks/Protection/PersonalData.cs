using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Configuration;

namespace BizConnect.Protection;

/// <summary>Field encryption for personal data (phone numbers, contact e-mail, tax ids): AES-256-GCM, bound to the
/// column's purpose, under a versioned key ring (<c>PersonalData:Keys:{version}</c>, <c>PersonalData:CurrentKeyVersion</c>).
/// Stored form: <c>pd1:{version}:{base64url(nonce | ciphertext | tag)}</c>. A value without that prefix is plaintext written
/// before protection and is read as is until the <c>personal-data protect</c> command rewrites it.
/// Exact lookups (duplicate tax ids) use a separate HMAC-SHA256 blind index keyed by <c>PersonalData:IndexKey</c>.</summary>
public sealed class PersonalDataProtector
{
    public const string Prefix = "pd1:";
    private static readonly Regex Version = new("^[A-Za-z0-9_-]{1,32}$", RegexOptions.CultureInvariant);
    private readonly IReadOnlyDictionary<string, byte[]> keys;
    private readonly byte[] indexKey;

    public string CurrentKeyVersion { get; }
    /// <summary>A process-only key for tests and tools without configuration; never used for a configured host.</summary>
    public bool Ephemeral { get; }

    public PersonalDataProtector(IReadOnlyDictionary<string, byte[]> keys, string currentKeyVersion, byte[] indexKey, bool ephemeral = false)
    {
        if (keys.Count == 0 || keys.Any(k => !Version.IsMatch(k.Key) || k.Value.Length != 32))
            throw new InvalidOperationException("PersonalData:Keys must hold 32-byte keys with simple version names.");
        if (!keys.ContainsKey(currentKeyVersion)) throw new InvalidOperationException("PersonalData:CurrentKeyVersion names no configured key.");
        if (indexKey.Length < 32) throw new InvalidOperationException("PersonalData:IndexKey must be at least 32 bytes.");
        this.keys = keys; this.indexKey = indexKey; CurrentKeyVersion = currentKeyVersion; Ephemeral = ephemeral;
    }

    /// <summary>The configured key ring, or null when <c>PersonalData</c> is not configured at all.</summary>
    public static PersonalDataProtector? FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("PersonalData");
        if (!section.Exists()) return null;
        try
        {
            var keys = section.GetSection("Keys").GetChildren().ToDictionary(k => k.Key, k => Convert.FromBase64String(k.Value ?? ""));
            return new(keys, section["CurrentKeyVersion"] ?? "", Convert.FromBase64String(section["IndexKey"] ?? ""));
        }
        catch (FormatException) { throw new InvalidOperationException("PersonalData keys must be base64."); }
    }

    public static PersonalDataProtector CreateEphemeral() =>
        new(new Dictionary<string, byte[]> { ["ephemeral"] = RandomNumberGenerator.GetBytes(32) }, "ephemeral", RandomNumberGenerator.GetBytes(32), true);

    public static bool IsProtected(string? stored) => stored is not null && stored.StartsWith(Prefix, StringComparison.Ordinal);

    public string Protect(string purpose, string value)
    {
        var plain = Encoding.UTF8.GetBytes(value);
        var payload = new byte[12 + plain.Length + 16];
        var nonce = payload.AsSpan(0, 12);
        RandomNumberGenerator.Fill(nonce);
        using (var aes = new AesGcm(keys[CurrentKeyVersion], 16))
            aes.Encrypt(nonce, plain, payload.AsSpan(12, plain.Length), payload.AsSpan(12 + plain.Length), Aad(purpose, CurrentKeyVersion));
        return Prefix + CurrentKeyVersion + ":" + Base64Url(payload);
    }

    public string Unprotect(string purpose, string stored)
    {
        if (!IsProtected(stored)) return stored; // Written before protection; rewritten by `personal-data protect`.
        var parts = stored.Split(':');
        if (parts.Length != 3 || !keys.TryGetValue(parts[1], out var key)) throw new CryptographicException("Unknown personal data key version.");
        var payload = FromBase64Url(parts[2]);
        if (payload.Length < 28) throw new CryptographicException("Invalid protected personal data.");
        var plain = new byte[payload.Length - 28];
        using (var aes = new AesGcm(key, 16))
            aes.Decrypt(payload.AsSpan(0, 12), payload.AsSpan(12, plain.Length), payload.AsSpan(12 + plain.Length), plain, Aad(purpose, parts[1]));
        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>Stored values to rewrite: plaintext, or encrypted under a key that is no longer current (rotation).</summary>
    public bool NeedsProtection(string? stored) => stored is not null && (!IsProtected(stored) || !stored.StartsWith(Prefix + CurrentKeyVersion + ":", StringComparison.Ordinal));

    public string Index(string purpose, string normalizedValue) =>
        Convert.ToHexString(HMACSHA256.HashData(indexKey, Encoding.UTF8.GetBytes(purpose + "\n" + normalizedValue))).ToLowerInvariant();

    private static byte[] Aad(string purpose, string version) => Encoding.UTF8.GetBytes("bizconnect.personal-data.v1\n" + purpose + "\n" + version);
    private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static byte[] FromBase64Url(string text)
    {
        var data = text.Replace('-', '+').Replace('_', '/');
        try { return Convert.FromBase64String(data.PadRight(data.Length + (4 - data.Length % 4) % 4, '=')); }
        catch (FormatException) { throw new CryptographicException("Invalid protected personal data."); }
    }
}

/// <summary>Process-wide key ring used by the EF converters (EF builds one model per context type, before any request).</summary>
public static class PersonalData
{
    public const string Annotation = "BizConnect:PersonalData";
    private static PersonalDataProtector? configured;
    private static readonly Lazy<PersonalDataProtector> ephemeral = new(PersonalDataProtector.CreateEphemeral);

    /// <summary>Requires persistent keys in Development and Production. Controlled Development test hosts can opt into
    /// process-only keys explicitly; Production never accepts that opt-in.</summary>
    public static PersonalDataProtector Configure(IConfiguration configuration)
    {
        var protector = PersonalDataProtector.FromConfiguration(configuration);
        var environment = configuration["ASPNETCORE_ENVIRONMENT"] ?? configuration["DOTNET_ENVIRONMENT"] ?? configuration["environment"];
        if (protector is null && (string.Equals(environment, "Production", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase) &&
            !configuration.GetValue<bool>("PersonalData:AllowEphemeralTestKeys")))
            throw new InvalidOperationException("Persistent PersonalData:* keys are required in Development and Production. Run Configure-LocalDevelopment.ps1 for local setup.");
        if (protector is not null) configured = protector;
        return Protector;
    }

    public static PersonalDataProtector Protector => configured ?? ephemeral.Value;

    /// <summary>Encrypts this column (purpose e.g. <c>company.tax_id</c>); values keep their type and are plaintext in memory.
    /// Never compare such a column in a query: use its blind index (<see cref="HasBlindIndex"/>).</summary>
    public static PropertyBuilder<TText> IsPersonalData<TText>(this PropertyBuilder<TText> property, string purpose) where TText : class? =>
        property.HasConversion(new ValueConverter<string, string>(v => Protector.Protect(purpose, v), v => Protector.Unprotect(purpose, v)))
            .HasAnnotation(Annotation, purpose);

    /// <summary>Adds the HMAC blind index column of <paramref name="property"/> as a shadow property.</summary>
    public static PropertyBuilder<string> HasBlindIndex<TEntity>(this EntityTypeBuilder<TEntity> entity, string property, string indexProperty,
        string column, string purpose) where TEntity : class
    {
        entity.HasAnnotation(IndexAnnotation(indexProperty), property + "\n" + purpose);
        return entity.Property<string>(indexProperty).HasColumnName(column).HasColumnType("char(64)").HasMaxLength(64).IsFixedLength();
    }

    internal static string IndexAnnotation(string indexProperty) => "BizConnect:BlindIndex:" + indexProperty;

    /// <summary>The blind index value to compare with, for a value normalized exactly as stored.</summary>
    public static string Index(string purpose, string normalizedValue) => Protector.Index(purpose, normalizedValue);

    public static DbContextOptionsBuilder UsePersonalDataIndexes(this DbContextOptionsBuilder options) => options.AddInterceptors(new PersonalDataIndexInterceptor());

    /// <summary>The model's protected columns: entity, property, purpose.</summary>
    public static IEnumerable<(IEntityType Entity, IProperty Property, string Purpose)> ProtectedProperties(IModel model) =>
        from entity in model.GetEntityTypes()
        from property in entity.GetProperties()
        let purpose = property.FindAnnotation(Annotation)?.Value as string
        where purpose is not null
        select (entity, property, purpose);
}

/// <summary>Keeps each blind index equal to the HMAC of its (plaintext, in memory) source property on every save.</summary>
public sealed class PersonalDataIndexInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    { Apply(eventData.Context); return result; }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    { Apply(eventData.Context); return ValueTask.FromResult(result); }

    private static void Apply(DbContext? context)
    {
        if (context is null) return;
        foreach (var entry in context.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
            foreach (var annotation in entry.Metadata.GetAnnotations().Where(a => a.Name.StartsWith("BizConnect:BlindIndex:", StringComparison.Ordinal)))
            {
                var definition = ((string)annotation.Value!).Split('\n');
                var value = entry.Property(definition[0]).CurrentValue as string;
                entry.Property(annotation.Name["BizConnect:BlindIndex:".Length..]).CurrentValue = value is null ? null : PersonalData.Index(definition[1], value);
            }
    }
}

/// <summary>Operator command <c>personal-data status | protect</c>: counts and rewrites stored values that are plaintext or
/// under an old key. Prints table and column names with counts only, never values.</summary>
public static class PersonalDataCommand
{
    public static async Task<int> RunAsync(DbContext db, string[] args, TextWriter output, CancellationToken ct, bool allowEphemeralKeys = false)
    {
        var protector = PersonalData.Protector;
        if (protector.Ephemeral && !allowEphemeralKeys) { await output.WriteLineAsync("Thiếu cấu hình PersonalData:*; không chạy với khóa tạm."); return 2; }
        var columns = PersonalData.ProtectedProperties(db.Model).ToArray();
        switch (args)
        {
            case ["status"]:
                foreach (var (entity, property, _) in columns)
                    await output.WriteLineAsync($"{Table(entity)}.{Column(entity, property)}: {await PendingAsync(db, entity, property, protector, ct)} giá trị cần mã hóa");
                return 0;
            case ["protect"]:
                foreach (var group in columns.GroupBy(c => c.Entity))
                {
                    var rewritten = 0;
                    while (true)
                    {
                        // Rows still holding plaintext or an old key, a batch at a time; reading converts, saving re-encrypts.
                        var keys = await PendingKeysAsync(db, group.Key, group.Select(g => g.Property).ToArray(), protector, ct);
                        if (keys.Count == 0) break;
                        foreach (var key in keys)
                        {
                            var row = await db.FindAsync(group.Key.ClrType, [key], ct);
                            if (row is null) continue;
                            var entry = db.Entry(row);
                            foreach (var (_, property, _) in group) entry.Property(property.Name).IsModified = true;
                        }
                        rewritten += await db.SaveChangesAsync(ct);
                        db.ChangeTracker.Clear();
                    }
                    await output.WriteLineAsync($"{Table(group.Key)}: đã mã hóa {rewritten} dòng");
                }
                return 0;
            default:
                await output.WriteLineAsync("Cách dùng: personal-data status | protect");
                return 2;
        }
    }

    private static string Table(IEntityType entity) => $"{entity.GetSchema() ?? "public"}.\"{entity.GetTableName()}\"";
    private static string Column(IEntityType entity, IProperty property) =>
        property.GetColumnName(StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema()))!;

    private static string Pending(IEntityType entity, IProperty property, PersonalDataProtector protector) =>
        $"(\"{Column(entity, property)}\" IS NOT NULL AND \"{Column(entity, property)}\" NOT LIKE '{PersonalDataProtector.Prefix}{protector.CurrentKeyVersion}:%')";

    private static async Task<long> PendingAsync(DbContext db, IEntityType entity, IProperty property, PersonalDataProtector protector, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open) await db.Database.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT count(*) FROM {Table(entity)} WHERE {Pending(entity, property, protector)}";
        return Convert.ToInt64(await command.ExecuteScalarAsync(ct));
    }

    private static async Task<IReadOnlyList<object>> PendingKeysAsync(DbContext db, IEntityType entity, IProperty[] properties, PersonalDataProtector protector,
        CancellationToken ct)
    {
        var key = entity.FindPrimaryKey()!.Properties.Single();
        var keyColumn = Column(entity, key);
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open) await db.Database.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT \"{keyColumn}\" FROM {Table(entity)} WHERE {string.Join(" OR ", properties.Select(p => Pending(entity, p, protector)))} ORDER BY \"{keyColumn}\" LIMIT 200";
        var keys = new List<object>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) keys.Add(reader.GetValue(0));
        return keys;
    }
}
