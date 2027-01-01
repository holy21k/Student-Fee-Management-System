using System.Data;
using Microsoft.Data.SqlClient;

namespace SFMS.Tests;

public class SchemaComparison(SchoolFactory factory) : IClassFixture<SchoolFactory>
{
    // Query only the approved business tables. EF's migration history is framework metadata.
    const string Catalog = """
        SELECT t.name, 'column', c.name, concat(c.column_id,':',type_name(c.user_type_id),':',c.max_length,':',c.precision,':',c.scale,':',c.is_nullable,':',c.is_identity,':',object_definition(c.default_object_id))
        FROM sys.tables t JOIN sys.columns c ON t.object_id=c.object_id
        UNION ALL
        SELECT t.name,'foreign',f.name,concat(col_name(t.object_id,k.parent_column_id),':',object_name(k.referenced_object_id),':',col_name(k.referenced_object_id,k.referenced_column_id),':',f.delete_referential_action_desc,':',f.update_referential_action_desc)
        FROM sys.tables t JOIN sys.foreign_keys f ON t.object_id=f.parent_object_id JOIN sys.foreign_key_columns k ON f.object_id=k.constraint_object_id
        UNION ALL
        SELECT t.name,'check',c.name,c.definition COLLATE DATABASE_DEFAULT FROM sys.tables t JOIN sys.check_constraints c ON t.object_id=c.parent_object_id
        UNION ALL
        SELECT t.name,'index',i.name,concat(i.is_primary_key,':',i.is_unique,':',i.is_unique_constraint,':',i.filter_definition,':',c.key_ordinal,':',col_name(t.object_id,c.column_id))
        FROM sys.tables t JOIN sys.indexes i ON t.object_id=i.object_id JOIN sys.index_columns c ON i.object_id=c.object_id AND i.index_id=c.index_id
        """;

    static async Task<string[]> Metadata(SqlConnection db, SqlTransaction? tx = null)
    {
        await using var cmd = new SqlCommand(Catalog, db, tx);
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            if (reader.GetString(0) == "__EFMigrationsHistory")
                continue;
            rows.Add(string.Join('|', Enumerable.Range(0, 4).Select(reader.GetString)));
        }
        Assert.Equal(16, rows.Select(x => x.Split('|')[0]).Distinct().Count());
        return rows.Order().ToArray();
    }

    [Fact]
    public async Task CompareAppendix()
    {
        using var client = factory.CreateClient();
        await using var db = new SqlConnection(factory.Connection);
        await db.OpenAsync();
        var actual = await Metadata(db);
        var reference = new SqlConnectionStringBuilder(factory.Connection)
        {
            InitialCatalog = "SFMS_Reference_" + Guid.NewGuid().ToString("N"),
        };
        var master = new SqlConnectionStringBuilder(factory.Connection)
        {
            InitialCatalog = "master",
        };
        await using var control = new SqlConnection(master.ConnectionString);
        await control.OpenAsync();
        string name = reference.InitialCatalog;
        await new SqlCommand($"CREATE DATABASE [{name}]", control).ExecuteNonQueryAsync();
        try
        {
            await using var baseline = new SqlConnection(reference.ConnectionString);
            await baseline.OpenAsync();
            var sql = await File.ReadAllTextAsync(
                Path.Combine(AppContext.BaseDirectory, "AppendixA.sql")
            );
            await new SqlCommand(sql, baseline).ExecuteNonQueryAsync();
            Assert.Equal(await Metadata(baseline), actual);
            SqlConnection.ClearPool(baseline);
        }
        finally
        {
            await new SqlCommand($"DROP DATABASE [{name}]", control).ExecuteNonQueryAsync();
        }
    }
}
