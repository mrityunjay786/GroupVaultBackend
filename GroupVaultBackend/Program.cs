using Npgsql;

string connString = "Host=localhost;Port=5432;Username=postgres;Password=Postgres;Database=audit_vault_db";

try
{
    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();
    Console.WriteLine("Connected to audit_vault_db successfully!\n");

    string sql = @"
        SELECT t.tenant_code, u.user_id, u.full_name, u.username, u.role 
        FROM users  u
        JOIN tenants t ON u.tenant_id = t.tenant_id
        ORDER BY u.user_id;";

    await using var cmd = new NpgsqlCommand(sql, conn);
    await using var reader = await cmd.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        Console.WriteLine($"[{reader["tenant_code"]}] ID: {reader["user_id"]} | {reader["full_name"]} (@{reader["username"]}) - Role: {reader["role"]}");
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Database Error: {ex.Message}");
}