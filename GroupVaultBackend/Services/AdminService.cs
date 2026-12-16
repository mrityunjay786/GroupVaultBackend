using GroupVaultBackend.Data;
using GroupVaultBackend.Models;
using Npgsql;

namespace GroupVaultBackend.Services
{
    public class AdminService
    {
        // 1. Naya User ya Admin create karna (Strictly inside Admin's Tenant)
        public async Task<bool> CreateUserAsync(
            UserSession adminSession,
            string fullName,
            string username,
            string plainPassword,
            string role)
        {
            if (adminSession.Role != "ADMIN")
            {
                Console.WriteLine("Access Denied: Only ADMIN can create users.");
                return false;
            }

            string normalizedRole = role.Trim().ToUpperInvariant();
            if (normalizedRole != "ADMIN" && normalizedRole != "USER")
            {
                Console.WriteLine("Invalid role. Must be 'ADMIN' or 'USER'.");
                return false;
            }

            string passwordHash = SecurityHelper.HashPassword(plainPassword);

            await using var conn = await DbConnectionFactory.CreateOpenConnectionAsync();

            // Transaction shuru karo taaki User creation + Audit Log dono ek saath commit hon
            await using var tx = await conn.BeginTransactionAsync();

            try
            {
                string insertSql = @"
                    INSERT INTO users (tenant_id, full_name, username, password_hash, role)
                    VALUES (@tid, @fname, @uname, @phash, @role)
                    RETURNING user_id;";

                int newUserId;
                await using (var cmd = new NpgsqlCommand(insertSql, conn, tx))
                {
                    cmd.Parameters.AddWithValue("tid", adminSession.TenantId);
                    cmd.Parameters.AddWithValue("fname", fullName.Trim());
                    cmd.Parameters.AddWithValue("uname", username.Trim());
                    cmd.Parameters.AddWithValue("phash", passwordHash);
                    cmd.Parameters.AddWithValue("role", normalizedRole);

                    object? result = await cmd.ExecuteScalarAsync();
                    newUserId = Convert.ToInt32(result);
                }

                string logSql = @"
                    INSERT INTO audit_logs (tenant_id, user_id, file_id, action_type, details)
                    VALUES (@tid, @adminId, NULL, 'USER_CREATED', @details);";

                await using (var logCmd = new NpgsqlCommand(logSql, conn, tx))
                {
                    logCmd.Parameters.AddWithValue("tid", adminSession.TenantId);
                    logCmd.Parameters.AddWithValue("adminId", adminSession.UserId);
                    logCmd.Parameters.AddWithValue(
                        "details",
                        $"Admin '{adminSession.Username}' created {normalizedRole} '{username.Trim()}' (ID: {newUserId})"
                    );

                    await logCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                Console.WriteLine($"\nUser '{username.Trim()}' created successfully (ID: {newUserId}, Role: {normalizedRole}).");
                return true;
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                await tx.RollbackAsync();
                Console.WriteLine($"\nError: Username '{username.Trim()}' already exists in {adminSession.TenantCode}.");
                return false;
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                Console.WriteLine($"\nDatabase Error: {ex.Message}");
                return false;
            }
        }

        // 2. Tenant ke saare Users list karna
        public async Task ListTenantUsersAsync(UserSession adminSession)
        {
            await using var conn = await DbConnectionFactory.CreateOpenConnectionAsync();

            string sql = @"
                SELECT user_id, full_name, username, role, is_active
                FROM users
                WHERE tenant_id = @tid
                ORDER BY user_id;";

            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("tid", adminSession.TenantId);

            await using var reader = await cmd.ExecuteReaderAsync();

            Console.WriteLine($"\n--- Users in {adminSession.TenantName} ({adminSession.TenantCode}) ---");
            Console.WriteLine($"{"ID",-5} | {"Username",-15} | {"Full Name",-22} | {"Role",-8} | {"Status",-8}");
            Console.WriteLine(new string('-', 68));

            while (await reader.ReadAsync())
            {
                int id = reader.GetInt32(0);
                string fname = reader.GetString(1);
                string uname = reader.GetString(2);
                string role = reader.GetString(3);
                string status = reader.GetBoolean(4) ? "Active" : "Disabled";

                Console.WriteLine($"{id,-5} | {uname,-15} | {fname,-22} | {role,-8} | {status,-8}");
            }
        }

        // 3. Tenant ke Audit Logs dekhna (Latest 20 entries)
        public async Task ViewAuditLogsAsync(UserSession adminSession)
        {
            await using var conn = await DbConnectionFactory.CreateOpenConnectionAsync();

            string sql = @"
                SELECT l.log_id,
                       l.action_timestamp,
                       COALESCE(u.username, 'SYSTEM/UNKNOWN') AS actor,
                       l.action_type,
                       l.details
                FROM audit_logs l
                LEFT JOIN users u ON l.user_id = u.user_id
                WHERE l.tenant_id = @tid
                ORDER BY l.log_id DESC
                LIMIT 20;";

            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("tid", adminSession.TenantId);

            await using var reader = await cmd.ExecuteReaderAsync();

            Console.WriteLine($"\n--- Recent Audit Logs ({adminSession.TenantCode}) ---");
            while (await reader.ReadAsync())
            {
                long logId = reader.GetInt64(0);
                DateTime ts = reader.GetDateTime(1).ToLocalTime();
                string actor = reader.GetString(2);
                string action = reader.GetString(3);
                string details = reader.IsDBNull(4) ? "" : reader.GetString(4);

                Console.WriteLine($"[#{logId}] {ts:dd-MMM-yyyy HH:mm:ss} | {action,-15} | By: {actor,-12} | {details}");
            }
        }
        // 4. File Upload & Assign karna (Simple Synchronous C#)
        public void UploadAndAssignFile(UserSession adminSession, string sourceFilePath, int assignedToUserId)
        {
            // 1. Check karo file PC par exist karti hai ya nahi
            if (!File.Exists(sourceFilePath))
            {
                Console.WriteLine("Error: File not found at given path!");
                return;
            }

            // 2. Vault folder banao: C:\GroupVaultStorage\tenant_1
            string vaultFolder = Path.Combine(@"C:\GroupVaultStorage", $"tenant_{adminSession.TenantId}");
            Directory.CreateDirectory(vaultFolder);

            // 3. Unique filename banao aur vault mein copy karo
            string originalFileName = Path.GetFileName(sourceFilePath);
            string storedFileName = $"{Guid.NewGuid()}_{originalFileName}";
            string destinationPath = Path.Combine(vaultFolder, storedFileName);

            File.Copy(sourceFilePath, destinationPath);

            // 4. File ka SHA-256 hash aur size nikaalo
            string fileHash = SecurityHelper.ComputeFileHash(destinationPath);
            long fileSize = new FileInfo(destinationPath).Length;

            using var conn = DbConnectionFactory.CreateOpenConnection();

            // 5. 'files' table mein save karo aur naya file_id wapas lo
            string fileSql = @"
                INSERT INTO files (tenant_id, uploaded_by, assigned_to, file_name, stored_file_path, file_size_bytes, file_hash)
                VALUES (@tid, @upBy, @assignTo, @origName, @path, @size, @hash)
                RETURNING file_id;";

            using var cmd = new NpgsqlCommand(fileSql, conn);
            cmd.Parameters.AddWithValue("tid", adminSession.TenantId);
            cmd.Parameters.AddWithValue("upBy", adminSession.UserId);
            cmd.Parameters.AddWithValue("assignTo", assignedToUserId);
            cmd.Parameters.AddWithValue("origName", originalFileName);
            cmd.Parameters.AddWithValue("path", destinationPath);
            cmd.Parameters.AddWithValue("size", fileSize);
            cmd.Parameters.AddWithValue("hash", fileHash);

            int newFileId = Convert.ToInt32(cmd.ExecuteScalar());

            // 6. 'audit_logs' mein FILE_UPLOADED entry daalo
            string logSql = @"
                INSERT INTO audit_logs (tenant_id, user_id, file_id, action_type, details)
                VALUES (@tid, @uid, @fid, 'FILE_UPLOADED', @details);";

            using var logCmd = new NpgsqlCommand(logSql, conn);
            logCmd.Parameters.AddWithValue("tid", adminSession.TenantId);
            logCmd.Parameters.AddWithValue("uid", adminSession.UserId);
            logCmd.Parameters.AddWithValue("fid", newFileId);
            logCmd.Parameters.AddWithValue("details", $"Uploaded '{originalFileName}' and assigned to User ID {assignedToUserId}");

            logCmd.ExecuteNonQuery();

            Console.WriteLine($"\nSuccess! File '{originalFileName}' uploaded (File ID: {newFileId}).");
            Console.WriteLine($"SHA-256 Hash: {fileHash}");
        }
    }
}