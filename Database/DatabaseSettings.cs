using Microsoft.Data.SqlClient;

namespace SmartCampus.Client.Database;

internal static class DatabaseSettings
{
    public const string DatabaseName = "SmartCampusDB";

    private const string DefaultConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=SmartCampusDB;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;Connect Timeout=30;";

    public static string ConnectionString
    {
        get
        {
            var configured = Environment.GetEnvironmentVariable("SMARTCAMPUS_CONNECTION_STRING");
            if (string.IsNullOrWhiteSpace(configured))
            {
                return DefaultConnectionString;
            }

            return new SqlConnectionStringBuilder(configured)
            {
                InitialCatalog = DatabaseName
            }.ConnectionString;
        }
    }

    public static string MasterConnectionString
    {
        get
        {
            var builder = new SqlConnectionStringBuilder(ConnectionString)
            {
                InitialCatalog = "master"
            };
            return builder.ConnectionString;
        }
    }
}
