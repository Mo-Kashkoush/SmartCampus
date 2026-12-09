using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using SmartCampus.Client.Utilities;

namespace SmartCampus.Client.Database;

internal static class DatabaseInitializer
{
    private const string SchemaVersionTableSql =
        """
        IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.SchemaVersions
            (
                Version     INT           NOT NULL CONSTRAINT PK_SchemaVersions PRIMARY KEY,
                Description NVARCHAR(200) NOT NULL,
                AppliedAt   DATETIME2     NOT NULL CONSTRAINT DF_SchemaVersions_AppliedAt DEFAULT SYSDATETIME()
            );
        END;
        """;

    public static async Task EnsureCreatedAsync()
    {
        var (masterConnection, databaseConnectionString) = await ConnectToServerAsync();

        await using (masterConnection)
        {
            await EnsureDatabaseExistsAsync(masterConnection);
        }

        try
        {
            await using var connection = new SqlConnection(databaseConnectionString);
            await connection.OpenAsync();
            await EnsureSchemaVersionTableAsync(connection);
            await ApplyMigrationsAsync(connection);
        }
        catch (SqlException ex)
        {
            ClientLog.Write($"DATABASE OPEN: {ex}");
            throw new InvalidOperationException(
                "The SmartCampus database was located, but it could not be opened or updated.\n\n" +
                $"SQL Server message: {ex.Message}",
                ex);
        }
    }

    private static async Task<(SqlConnection Connection, string DatabaseConnectionString)> ConnectToServerAsync()
    {
        var attemptedServers = new List<string>();
        string? lastError = null;

        foreach (var candidate in DatabaseSettings.GetCandidateConnectionStrings())
        {
            var server = DatabaseSettings.GetServerName(candidate);
            var connection = new SqlConnection(DatabaseSettings.GetMasterConnectionString(candidate));

            try
            {
                await connection.OpenAsync();
                DatabaseSettings.SetResolvedConnectionString(candidate);
                return (connection, DatabaseSettings.ConnectionString);
            }
            catch (SqlException ex)
            {
                attemptedServers.Add(server);
                lastError = ex.Message;
                ClientLog.Write($"DATABASE CONNECT {server}: {ex}");
                await connection.DisposeAsync();
            }
        }

        throw new InvalidOperationException(
            "Could not connect to SQL Server.\n\n" +
            $"Attempted servers: {string.Join(", ", attemptedServers)}\n\n" +
            $"Last error: {lastError}\n\n" +
            "Install SQL Server Express LocalDB from the Visual Studio Installer " +
            "(Modify -> Individual components -> SQL Server Express LocalDB), " +
            "or set SMARTCAMPUS_CONNECTION_STRING to your SQL Server connection string.");
    }

    private static async Task EnsureDatabaseExistsAsync(SqlConnection masterConnection)
    {
        var sql =
            """
            IF DB_ID(@DatabaseName) IS NULL
            BEGIN
                DECLARE @createSql NVARCHAR(MAX) = N'CREATE DATABASE ' + QUOTENAME(@DatabaseName);
                EXEC sp_executesql @createSql;
            END;
            """;

        await using var command = new SqlCommand(sql, masterConnection)
        {
            CommandTimeout = 120
        };
        command.Parameters.Add("@DatabaseName", System.Data.SqlDbType.NVarChar, 128).Value =
            DatabaseSettings.DatabaseName;
        await command.ExecuteNonQueryAsync();
        ClientLog.Write($"DATABASE CHECK: {DatabaseSettings.DatabaseName}");
    }

    private static async Task EnsureSchemaVersionTableAsync(SqlConnection connection)
    {
        await using var command = new SqlCommand(SchemaVersionTableSql, connection)
        {
            CommandTimeout = 120
        };
        await command.ExecuteNonQueryAsync();
    }

    private static async Task ApplyMigrationsAsync(SqlConnection connection)
    {
        var migrationDirectory = Path.Combine(AppContext.BaseDirectory, "Database", "Migrations");
        if (!Directory.Exists(migrationDirectory))
        {
            throw new InvalidOperationException(
                $"The database migration folder was not found at:\n{migrationDirectory}\n\nBuild the project again.");
        }

        var migrations = Directory
            .GetFiles(migrationDirectory, "*.sql")
            .Select(path => new MigrationScript(
                Path.GetFileNameWithoutExtension(path),
                GetVersion(path),
                path))
            .OrderBy(migration => migration.Version)
            .ToList();

        if (migrations.Count == 0)
        {
            throw new InvalidOperationException("No database migration scripts were found.");
        }

        var appliedVersions = await GetAppliedVersionsAsync(connection);
        foreach (var migration in migrations)
        {
            if (appliedVersions.Contains(migration.Version))
            {
                continue;
            }

            await ApplyMigrationAsync(connection, migration);
        }
    }

    private static async Task<HashSet<int>> GetAppliedVersionsAsync(SqlConnection connection)
    {
        var versions = new HashSet<int>();
        await using var command = new SqlCommand("SELECT Version FROM dbo.SchemaVersions;", connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            versions.Add(reader.GetInt32(0));
        }

        return versions;
    }

    private static async Task ApplyMigrationAsync(SqlConnection connection, MigrationScript migration)
    {
        var script = await File.ReadAllTextAsync(migration.Path);
        var batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var batch in batches)
            {
                if (string.IsNullOrWhiteSpace(batch))
                {
                    continue;
                }

                await using var command = new SqlCommand(batch, connection, transaction)
                {
                    CommandTimeout = 120
                };
                await command.ExecuteNonQueryAsync();
            }

            await using (var command = new SqlCommand(
                             """
                             INSERT INTO dbo.SchemaVersions (Version, Description, AppliedAt)
                             VALUES (@Version, @Description, SYSDATETIME());
                             """,
                             connection,
                             transaction))
            {
                command.Parameters.Add("@Version", System.Data.SqlDbType.Int).Value = migration.Version;
                command.Parameters.Add("@Description", System.Data.SqlDbType.NVarChar, 200).Value =
                    migration.Description;
                await command.ExecuteNonQueryAsync();
            }

            transaction.Commit();
            ClientLog.Write($"DATABASE MIGRATION APPLIED: {migration.Version} - {migration.Description}");
        }
        catch (Exception ex)
        {
            try
            {
                transaction.Rollback();
            }
            catch (Exception rollbackEx)
            {
                ClientLog.Write($"DATABASE MIGRATION ROLLBACK {migration.Version}: {rollbackEx}");
            }

            ClientLog.Write($"DATABASE MIGRATION FAILED {migration.Version}: {ex}");
            throw new InvalidOperationException(
                $"Database migration {migration.Name} failed. No changes from this migration were committed.\n\n" +
                $"{ex.Message}",
                ex);
        }
    }

    private static int GetVersion(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var separator = name.IndexOf('_');
        var prefix = separator < 0 ? name : name[..separator];
        if (!int.TryParse(prefix, out var version) || version <= 0)
        {
            throw new InvalidOperationException(
                $"Migration file '{name}' must start with a positive numeric version, for example 001_InitialSchema.sql.");
        }

        return version;
    }

    private sealed record MigrationScript(string Name, int Version, string Path)
    {
        public string Description
        {
            get
            {
                var separator = Name.IndexOf('_');
                return separator < 0
                    ? Name
                    : Name[(separator + 1)..].Replace('_', ' ');
            }
        }
    }
}
