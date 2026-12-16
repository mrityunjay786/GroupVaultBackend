using GroupVaultBackend.Data;
using GroupVaultBackend.Models;
using Npgsql;

namespace GroupVaultBackend.Services
{
    public class FileService
    {
        // 1. Current User ko assigned active files list karna
        public void ListMyFiles(UserSession userSession)
        {
            using var conn = DbConnectionFactory.CreateOpenConnection();

            string sql = @"
                SELECT file_id, file_name, file_size_bytes, uploaded_at
                FROM files
                WHERE tenant_id = @tid
                  AND assigned_to = @uid
                  AND is_deleted = FALSE
                ORDER BY file_id;";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("tid", userSession.TenantId);
            cmd.Parameters.AddWithValue("uid", userSession.UserId);

            using var reader = cmd.ExecuteReader();

            Console.WriteLine($"\n--- My Assigned Files ({userSession.Username}) ---");
            Console.WriteLine($"{"ID",-6} | {"File Name",-30} | {"Size (Bytes)",-14} | {"Uploaded At"}");
            Console.WriteLine(new string('-', 76));

            bool hasFiles = false;
            while (reader.Read())
            {
                hasFiles = true;
                int id = reader.GetInt32(0);
                string name = reader.GetString(1);
                long size = reader.GetInt64(2);
                DateTime uploaded = reader.GetDateTime(3).ToLocalTime();

                Console.WriteLine($"{id,-6} | {name,-30} | {size,-14} | {uploaded:dd-MMM-yyyy HH:mm}");
            }

            if (!hasFiles)
            {
                Console.WriteLine("No files assigned to you yet.");
            }
        }

        // 2. File Download + SHA-256 Tamper Verification + Audit Log
        public void DownloadFile(UserSession userSession, int fileId, string destinationFolder)
        {
            using var conn = DbConnectionFactory.CreateOpenConnection();

            string sql = @"
                SELECT file_name, stored_file_path, file_hash
                FROM files
                WHERE file_id = @fid
                  AND tenant_id = @tid
                  AND assigned_to = @uid
                  AND is_deleted = FALSE;";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("fid", fileId);
            cmd.Parameters.AddWithValue("tid", userSession.TenantId);
            cmd.Parameters.AddWithValue("uid", userSession.UserId);

            using var reader = cmd.ExecuteReader();

            if (!reader.Read())
            {
                Console.WriteLine("Error: File not found or you do not have access.");
                return;
            }

            string fileName = reader.GetString(0);
            string storedPath = reader.GetString(1);
            string expectedHash = reader.GetString(2);

            // Reader band karo taaki isi connection par aage audit log insert ho sake
            reader.Close();

            if (!File.Exists(storedPath))
            {
                Console.WriteLine("Critical Error: Physical file missing from vault storage!");
                return;
            }

            // SHA-256 Tamper Check
            string actualHash = SecurityHelper.ComputeFileHash(storedPath);
            if (!string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase))
            {
                LogEvent(conn, userSession, fileId, "TAMPER_ALERT",
                    $"Hash mismatch detected on '{fileName}' during download attempt!");

                Console.WriteLine("\nSECURITY ALERT: File integrity check FAILED! File may have been tampered with. Download blocked.");
                return;
            }

            Directory.CreateDirectory(destinationFolder);
            string outputPath = Path.Combine(destinationFolder, fileName);
            File.Copy(storedPath, outputPath, overwrite: true);

            LogEvent(conn, userSession, fileId, "FILE_DOWNLOADED",
                $"Downloaded '{fileName}' to '{outputPath}' (SHA-256 verified)");

            Console.WriteLine($"\nVerified & Downloaded: '{outputPath}'");
        }

        private void LogEvent(NpgsqlConnection conn, UserSession session, int fileId, string actionType, string details)
        {
            string logSql = @"
                INSERT INTO audit_logs (tenant_id, user_id, file_id, action_type, details)
                VALUES (@tid, @uid, @fid, @action, @details);";

            using var logCmd = new NpgsqlCommand(logSql, conn);
            logCmd.Parameters.AddWithValue("tid", session.TenantId);
            logCmd.Parameters.AddWithValue("uid", session.UserId);
            logCmd.Parameters.AddWithValue("fid", fileId);
            logCmd.Parameters.AddWithValue("action", actionType);
            logCmd.Parameters.AddWithValue("details", details);

            logCmd.ExecuteNonQuery();
        }
    }
}