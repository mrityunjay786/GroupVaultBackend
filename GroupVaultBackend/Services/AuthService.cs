using GroupVaultBackend.Data;
using GroupVaultBackend.Models;
using Npgsql;

namespace GroupVaultBackend.Services
{
    public class AuthService
    {
        public async Task<UserSession?> LoginAsync(string tenantCode, string username, string plainPassword)
        {
            await using var conn = await DbConnectionFactory.CreateOpenConnectionAsync();

            // 1. Pehle check karo ki tenant exist karta hai aur active hai ya nahi
            int? tenantId = null;
            string tenantName = string.Empty;

            string tenantSql = "SELECT tenant_id, tenant_name FROM tenants WHERE tenant_code = @tcode AND is_active = TRUE;";
            await using (var tCmd = new NpgsqlCommand(tenantSql, conn))
            {
                tCmd.Parameters.AddWithValue("tcode", tenantCode.Trim().ToUpperInvariant());
                await using var tReader = await tCmd.ExecuteReaderAsync();
                if (await tReader.ReadAsync())
                {
                    tenantId = tReader.GetInt32(0);
                    tenantName = tReader.GetString(1);
                }
            }

            if (tenantId == null)
            {
                Console.WriteLine("Invalid or inactive Tenant Code.");
                return null;
            }

            // 2. Ab us tenant ke andar user verify karo
            string inputHash = SecurityHelper.HashPassword(plainPassword);
            string userSql = @"
                SELECT user_id, full_name, password_hash, role, is_active 
                FROM users 
                WHERE tenant_id = @tid AND username = @uname;";

            int? foundUserId = null;
            string fullName = string.Empty;
            string dbHash = string.Empty;
            string role = string.Empty;
            bool isActive = false;

            await using (var uCmd = new NpgsqlCommand(userSql, conn))
            {
                uCmd.Parameters.AddWithValue("tid", tenantId.Value);
                uCmd.Parameters.AddWithValue("uname", username.Trim());

                await using var uReader = await uCmd.ExecuteReaderAsync();
                if (await uReader.ReadAsync())
                {
                    foundUserId = uReader.GetInt32(0);
                    fullName = uReader.GetString(1);
                    dbHash = uReader.GetString(2);
                    role = uReader.GetString(3);
                    isActive = uReader.GetBoolean(4);
                }
            }

            // 3. Password & Active status match + Audit Log entry
            if (foundUserId == null || !isActive || dbHash != inputHash)
            {
                await LogAuditAsync(conn, tenantId.Value, foundUserId, "LOGIN_FAILED", $"Failed login attempt for username: {username}");
                return null;
            }

            await LogAuditAsync(conn, tenantId.Value, foundUserId, "LOGIN_SUCCESS", $"User '{username}' logged in as {role}");

            return new UserSession
            {
                UserId = foundUserId.Value,
                TenantId = tenantId.Value,
                TenantCode = tenantCode.Trim().ToUpperInvariant(),
                TenantName = tenantName,
                FullName = fullName,
                Username = username.Trim(),
                Role = role
            };
        }

        private async Task LogAuditAsync(NpgsqlConnection conn, int tenantId, int? userId, string actionType, string details)
        {
            string logSql = @"
                INSERT INTO audit_logs (tenant_id, user_id, file_id, action_type, details)
                VALUES (@tid, @uid, NULL, @action, @details);";

            await using var cmd = new NpgsqlCommand(logSql, conn);
            cmd.Parameters.AddWithValue("tid", tenantId);
            cmd.Parameters.AddWithValue("uid", (object?)userId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("action", actionType);
            cmd.Parameters.AddWithValue("details", details);

            await cmd.ExecuteNonQueryAsync();
        }
    }
}