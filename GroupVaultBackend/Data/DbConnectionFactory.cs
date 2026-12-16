using Npgsql;

namespace GroupVaultBackend.Data
{
    public static class DbConnectionFactory
    {
        private const string ConnectionString =
            "Host=localhost;Port=5432;Username=postgres;Password=Your_database_Password;Database=audit_vault_db";

        public static async Task<NpgsqlConnection> CreateOpenConnectionAsync()
        {
            var conn = new NpgsqlConnection(ConnectionString);
            await conn.OpenAsync();
            return conn;
        }

        // Naya simple synchronous method (File Upload aur aage ke clean methods ke liye)
        public static NpgsqlConnection CreateOpenConnection()
        {
            var conn = new NpgsqlConnection(ConnectionString);
            conn.Open();
            return conn;
        }
    }
}
