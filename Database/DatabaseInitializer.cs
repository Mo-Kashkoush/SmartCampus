using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using SmartCampus.Client.Services;

namespace SmartCampus.Client.Database;

internal static class DatabaseInitializer
{
    public static async Task EnsureCreatedAsync()
    {
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "Database", "SmartCampusDB.sql");
        if (!File.Exists(scriptPath))
        {
            throw new InvalidOperationException(
                $"The database setup script was not found at:\n{scriptPath}\n\nBuild the project again and try once more.");
        }

        var script = await File.ReadAllTextAsync(scriptPath);
        var batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

        try
        {
            await using var connection = new SqlConnection(DatabaseSettings.MasterConnectionString);
            await connection.OpenAsync();

            foreach (var batch in batches)
            {
                if (string.IsNullOrWhiteSpace(batch))
                {
                    continue;
                }

                await using var command = new SqlCommand(batch, connection);
                command.CommandTimeout = 120;
                await command.ExecuteNonQueryAsync();
            }
        }
        catch (SqlException ex)
        {
            ClientLog.Write($"DATABASE INIT: {ex}");
            throw new InvalidOperationException(
                "Could not create or connect to the SmartCampus database.\n\n" +
                "Check that SQL Server or LocalDB is installed, then verify the connection string " +
                "in DatabaseSettings or the SMARTCAMPUS_CONNECTION_STRING environment variable.\n\n" +
                $"SQL Server message: {ex.Message}",
                ex);
        }
    }
}
