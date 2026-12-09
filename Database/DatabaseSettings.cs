using Microsoft.Data.SqlClient;

namespace SmartCampus.Client.Database;

internal static class DatabaseSettings
{
    public const string DatabaseName = "SmartCampusDB";

    private static string? _resolvedConnectionString;

    public static string ConnectionString =>
        _resolvedConnectionString ?? BuildConnectionString(@"(localdb)\MSSQLLocalDB", 30);

    public static IReadOnlyList<string> GetCandidateConnectionStrings()
    {
        var configured = Environment.GetEnvironmentVariable("SMARTCAMPUS_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return new[] { Normalize(configured) };
        }

        return new[]
        {
            BuildConnectionString(@"(localdb)\MSSQLLocalDB", 15),
            BuildConnectionString(@".\SQLEXPRESS", 5),
            BuildConnectionString(".", 5)
        };
    }

    public static string GetMasterConnectionString(string connectionString)
    {
        return new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master"
        }.ConnectionString;
    }

    public static void SetResolvedConnectionString(string connectionString)
    {
        _resolvedConnectionString = Normalize(connectionString);
    }

    public static string GetServerName(string connectionString)
    {
        return new SqlConnectionStringBuilder(connectionString).DataSource;
    }

    private static string Normalize(string connectionString)
    {
        return new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = DatabaseName
        }.ConnectionString;
    }

    private static string BuildConnectionString(string server, int connectTimeout)
    {
        return new SqlConnectionStringBuilder
        {
            DataSource = server,
            InitialCatalog = DatabaseName,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            Encrypt = false,
            ConnectTimeout = connectTimeout
        }.ConnectionString;
    }
}
