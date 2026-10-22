using Npgsql;

namespace BizConnect.Tenancy;

public sealed record CutoverTable(string Table, long Rows);
public sealed record CutoverTenant(Guid TenantId, string Outcome, IReadOnlyList<CutoverTable> Tables);
public sealed record CutoverReport(bool DryRun, IReadOnlyList<CutoverTenant> Tenants, long UnattributedHistoricalMessages);

public sealed class TenantSchemaCutoverException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

/// <summary>An integration message table copied with the association's data: rows belong through the tenant id in the
/// JSON payload. <paramref name="PendingFilter"/> selects undelivered rows, which must all be attributable.</summary>
public sealed record TenantMessageTable(string Table, string PayloadColumn, string? PendingFilter = null);

/// <summary>Which tables hold association data in a service, and which hold its integration messages. With
/// <paramref name="KeepsPlatformRows"/>, rows whose association is NULL (and their child rows) belong to the platform and
/// stay in public; every other row must still belong to exactly one association.</summary>
public sealed record TenantCutoverModel(IReadOnlyCollection<string> AssociationTables, IReadOnlyCollection<TenantMessageTable> MessageTables,
    bool KeepsPlatformRows = false);

/// <summary>Copies each association's rows from the shared public tables into its own schema and marks it READY in the
/// same transaction. Run once while the service is stopped and <c>TenantSchemas:Mode</c> is still Shared; switch the mode
/// to Isolated afterwards. Source rows are only read (never updated or deleted), so switching back to Shared restores the
/// previous state.
///
/// Every association row must belong to exactly one association: through its own tenant column or a foreign-key chain to
/// a table that has one. Messages belong through the tenant in their payload. Anything unattributable stops the cutover
/// before a single row is written. Shared tables (not listed in the model) are never copied.</summary>
public sealed class TenantSchemaCutover(TenantSchemaRegistry registry, TenantSchemaProvisioner provisioner, TenantCutoverModel model)
{
    private static readonly string[] TenantColumns = ["tenant_id", "TenantId"];

    private sealed record ForeignKey(string Child, string Column, string Parent, string ParentColumn, bool Required);
    internal sealed record TablePlan(string Table, string Predicate, IReadOnlyList<string> Columns, bool Message);

    private static string MessageTenant(TenantMessageTable table, string alias) =>
        $"lower(coalesce({alias}.\"{table.PayloadColumn}\"::jsonb ->> 'TenantId', {alias}.\"{table.PayloadColumn}\"::jsonb ->> 'tenantId'))";

    /// <param name="only">Copies just these associations (the integrity checks still cover every row).</param>
    public async Task<CutoverReport> RunAsync(bool dryRun, CancellationToken ct, IReadOnlyCollection<Guid>? only = null)
    {
        await using var connection = await registry.Data.OpenConnectionAsync(ct);
        var plan = await PlanAsync(connection, ct);

        long historical = 0;
        foreach (var table in model.MessageTables)
        {
            // An undelivered message that cannot be attributed would be stranded in public after the switch.
            if (table.PendingFilter is { } pending && await ScalarAsync(connection,
                    $"SELECT count(*) FROM public.\"{table.Table}\" src WHERE ({pending}) AND {MessageTenant(table, "src")} IS NULL", ct) > 0)
                throw new TenantSchemaCutoverException("UNATTRIBUTED_PENDING_MESSAGES:" + table.Table);
            historical += await ScalarAsync(connection, $"SELECT count(*) FROM public.\"{table.Table}\" src WHERE {MessageTenant(table, "src")} IS NULL", ct);
        }

        var tenants = await TenantsAsync(connection, plan, ct);
        // Each association row is counted for exactly one association; otherwise rows would be lost or duplicated.
        foreach (var table in plan.Where(t => !t.Message))
        {
            var total = await ScalarAsync(connection, $"SELECT count(*) FROM public.\"{table.Table}\"", ct);
            long attributed = 0;
            foreach (var tenant in tenants) attributed += await CountAsync(connection, table, tenant, ct);
            if (model.KeepsPlatformRows) attributed += await ScalarAsync(connection, $"SELECT count(*) FROM public.\"{table.Table}\" src WHERE {PlatformPredicate(table)}", ct);
            if (attributed != total) throw new TenantSchemaCutoverException("UNATTRIBUTED_ROWS:" + table.Table);
        }

        var results = new List<CutoverTenant>();
        foreach (var tenant in tenants.Where(t => only is null || only.Contains(t)))
        {
            var state = await registry.FindAsync(tenant, ct);
            if (state?.Status == "READY") { results.Add(new(tenant, "ALREADY_READY", [])); continue; }
            var counts = new List<CutoverTable>();
            foreach (var table in plan) counts.Add(new(table.Table, await CountAsync(connection, table, tenant, ct)));
            if (dryRun) { results.Add(new(tenant, "PLANNED", counts)); continue; }
            await provisioner.EnsureAsync(tenant, ct, (control, schema) => CopyAsync(control, schema, tenant, plan, counts, ct));
            results.Add(new(tenant, "COPIED", counts));
        }
        return new(dryRun, results, historical);
    }

    private static async Task CopyAsync(NpgsqlConnection connection, string schema, Guid tenant, IReadOnlyList<TablePlan> plan,
        IReadOnlyList<CutoverTable> expected, CancellationToken ct)
    {
        var target = TenantSchemaNames.Quote(schema);
        // Triggers of the association's schema (e.g. survey rating checks) resolve their tables through the path.
        await using (var path = new NpgsqlCommand("SELECT set_config('search_path', $1, true)", connection) { Parameters = { new() { Value = target } } })
            await path.ExecuteNonQueryAsync(ct);
        // Blocks concurrent writers on the shared tables for the length of this association's copy.
        await ExecuteAsync(connection, "LOCK TABLE " + string.Join(", ", plan.Select(t => $"public.\"{t.Table}\"")) + " IN SHARE MODE", ct);
        foreach (var table in plan)
        {
            // Same columns by name; their order may differ (public tables gained columns over many migrations).
            var columns = await ColumnsAsync(connection, schema, table.Table, ct);
            if (!columns.ToHashSet().SetEquals(table.Columns)) throw new TenantSchemaCutoverException("SCHEMA_MISMATCH:" + table.Table);
            if (await ScalarAsync(connection, $"SELECT count(*) FROM {target}.\"{table.Table}\"", ct) != 0)
                throw new TenantSchemaCutoverException("TARGET_NOT_EMPTY:" + table.Table);
            var list = string.Join(", ", table.Columns.Select(c => $"\"{c}\""));
            await ExecuteAsync(connection, $"INSERT INTO {target}.\"{table.Table}\" ({list}) SELECT {string.Join(", ", table.Columns.Select(c => $"src.\"{c}\""))} FROM public.\"{table.Table}\" src WHERE {table.Predicate}", ct, tenant);
            var copied = await ScalarAsync(connection, $"SELECT count(*) FROM {target}.\"{table.Table}\"", ct);
            if (copied != expected.Single(e => e.Table == table.Table).Rows) throw new TenantSchemaCutoverException("COUNT_MISMATCH:" + table.Table);
        }
    }

    /// <summary>Association tables in parent-before-child order, each with the predicate selecting one association's rows
    /// (<c>$1</c> = tenant id).</summary>
    internal async Task<IReadOnlyList<TablePlan>> PlanAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var messages = model.MessageTables.ToDictionary(t => t.Table);
        var tables = model.AssociationTables.Concat(messages.Keys).Distinct().Order(StringComparer.Ordinal).ToArray();
        var tenantColumns = new Dictionary<string, string>();
        await using (var command = new NpgsqlCommand("""
            SELECT table_name, column_name FROM information_schema.columns
            WHERE table_schema = 'public' AND column_name = ANY($1) AND data_type = 'uuid'
            """, connection) { Parameters = { new() { Value = TenantColumns } } })
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) tenantColumns[reader.GetString(0)] = reader.GetString(1);
        var keys = new List<ForeignKey>();
        await using (var command = new NpgsqlCommand("""
            SELECT child.relname, a.attname, parent.relname, pa.attname, a.attnotnull
            FROM pg_constraint c
            JOIN pg_class child ON child.oid = c.conrelid JOIN pg_namespace n ON n.oid = child.relnamespace AND n.nspname = 'public'
            JOIN pg_class parent ON parent.oid = c.confrelid
            JOIN pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = c.conkey[1]
            JOIN pg_attribute pa ON pa.attrelid = c.confrelid AND pa.attnum = c.confkey[1]
            WHERE c.contype = 'f' AND cardinality(c.conkey) = 1
            ORDER BY child.relname, a.attnotnull DESC, a.attname
            """, connection))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) keys.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetBoolean(4)));

        string? Predicate(string table, string alias, int depth)
        {
            if (messages.TryGetValue(table, out var message)) return $"{MessageTenant(message, alias)} = lower($1::text)";
            if (tenantColumns.TryGetValue(table, out var column)) return $"{alias}.\"{column}\" = $1";
            if (depth > 6) return null;
            // A required (NOT NULL) key can never miss a row; nullable keys are used only when no required one leads to an association.
            foreach (var key in keys.Where(k => k.Child == table && k.Parent != table && tables.Contains(k.Parent)).OrderByDescending(k => k.Required))
            {
                var parentAlias = "p" + depth;
                var inner = Predicate(key.Parent, parentAlias, depth + 1);
                if (inner is not null)
                    return $"{alias}.\"{key.Column}\" IN (SELECT {parentAlias}.\"{key.ParentColumn}\" FROM public.\"{key.Parent}\" {parentAlias} WHERE {inner})";
            }
            return null;
        }
        var predicates = tables.ToDictionary(t => t, t => Predicate(t, "src", 0) ?? throw new TenantSchemaCutoverException("UNATTRIBUTABLE_TABLE:" + t));

        // Parents first, so foreign keys hold while inserting into the association's schema.
        var ordered = new List<string>();
        var pending = new HashSet<string>(tables);
        while (pending.Count > 0)
        {
            var next = pending.Where(t => !keys.Any(k => k.Child == t && k.Parent != t && pending.Contains(k.Parent))).Order(StringComparer.Ordinal).ToArray();
            if (next.Length == 0) throw new TenantSchemaCutoverException("CYCLIC_FOREIGN_KEYS");
            ordered.AddRange(next);
            pending.ExceptWith(next);
        }
        var plan = new List<TablePlan>();
        foreach (var table in ordered)
            plan.Add(new(table, predicates[table], await ColumnsAsync(connection, "public", table, ct), messages.ContainsKey(table)));
        return plan;
    }

    private async Task<IReadOnlyList<Guid>> TenantsAsync(NpgsqlConnection connection, IReadOnlyList<TablePlan> plan, CancellationToken ct)
    {
        var columns = new Dictionary<string, string>();
        await using (var command = new NpgsqlCommand("""
            SELECT table_name, column_name FROM information_schema.columns
            WHERE table_schema = 'public' AND column_name = ANY($1) AND data_type = 'uuid' ORDER BY table_name
            """, connection) { Parameters = { new() { Value = TenantColumns } } })
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) columns[reader.GetString(0)] = reader.GetString(1);
        var sources = plan.Where(t => !t.Message && columns.ContainsKey(t.Table)).Select(t => $"SELECT \"{columns[t.Table]}\"::text AS tenant FROM public.\"{t.Table}\"")
            .Concat(model.MessageTables.Select(t => $"SELECT {MessageTenant(t, "src")} FROM public.\"{t.Table}\" src")).ToArray();
        if (sources.Length == 0) return [];
        var values = new List<string>();
        await using (var command = new NpgsqlCommand($"SELECT DISTINCT tenant FROM ({string.Join(" UNION ", sources)}) all_tenants WHERE tenant IS NOT NULL ORDER BY tenant", connection))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) values.Add(reader.GetString(0));
        var tenants = new List<Guid>();
        foreach (var value in values)
            tenants.Add(Guid.TryParse(value, out var id) && id != Guid.Empty ? id : throw new TenantSchemaCutoverException("INVALID_TENANT_REFERENCE"));
        return tenants;
    }

    /// <summary>The table's rows without an association: its association predicate with the association set to NULL.</summary>
    internal static string PlatformPredicate(TablePlan table)
    {
        var at = table.Predicate.IndexOf(" = $1", StringComparison.Ordinal);
        if (at < 0 || table.Predicate.IndexOf(" = $1", at + 1, StringComparison.Ordinal) >= 0)
            throw new TenantSchemaCutoverException("UNATTRIBUTABLE_TABLE:" + table.Table);
        return table.Predicate[..at] + " IS NULL" + table.Predicate[(at + " = $1".Length)..];
    }

    private static Task<long> CountAsync(NpgsqlConnection connection, TablePlan table, Guid tenant, CancellationToken ct) =>
        ScalarAsync(connection, $"SELECT count(*) FROM public.\"{table.Table}\" src WHERE {table.Predicate}", ct, tenant);

    private static async Task<IReadOnlyList<string>> ColumnsAsync(NpgsqlConnection connection, string schema, string table, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT column_name FROM information_schema.columns
            WHERE table_schema = $1 AND table_name = $2 AND is_generated = 'NEVER' ORDER BY ordinal_position
            """, connection) { Parameters = { new() { Value = schema }, new() { Value = table } } };
        var columns = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) columns.Add(reader.GetString(0));
        return columns;
    }

    private static async Task<long> ScalarAsync(NpgsqlConnection connection, string sql, CancellationToken ct, Guid? tenant = null)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        if (tenant is { } id) command.Parameters.Add(new NpgsqlParameter { Value = id });
        return Convert.ToInt64(await command.ExecuteScalarAsync(ct));
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken ct, Guid? tenant = null)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        if (tenant is { } id) command.Parameters.Add(new NpgsqlParameter { Value = id });
        await command.ExecuteNonQueryAsync(ct);
    }
}
