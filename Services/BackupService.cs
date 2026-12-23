using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Data.SqlClient;
using WarehouseModule.Data;

namespace WarehouseModule.Services
{
    public static class BackupService
    {
        private static readonly string StagingDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "WarehouseModule",
            "SqlStaging");

        private static string PrepareStagingFolder()
        {
            var dirInfo = Directory.CreateDirectory(StagingDirectory);

            // Выдаём службе SQL Server (NT AUTHORITY\SERVICE и Authenticated Users) права на буферную папку
            try
            {
                DirectorySecurity security = dirInfo.GetAccessControl();
                var serviceSid = new SecurityIdentifier(WellKnownSidType.ServiceSid, null);
                var authUsersSid = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);

                var flags = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
                security.AddAccessRule(new FileSystemAccessRule(
                    serviceSid, FileSystemRights.Modify, flags, PropagationFlags.None, AccessControlType.Allow));
                security.AddAccessRule(new FileSystemAccessRule(
                    authUsersSid, FileSystemRights.Modify, flags, PropagationFlags.None, AccessControlType.Allow));

                dirInfo.SetAccessControl(security);
            }
            catch
            {
                // Если права уже выданы ранее, продолжаем штатно
            }

            return StagingDirectory;
        }

        public static void CreateBackup(string targetBackupPath)
        {
            string stagingDir = PrepareStagingFolder();
            string tempBakPath = Path.Combine(stagingDir, $"WarehouseDB_{Guid.NewGuid():N}.bak");

            try
            {
                using var conn = new SqlConnection(DatabaseHelper.MasterConnectionString);
                conn.Open();

                const string sql = @"
                    BACKUP DATABASE [WarehouseDB]
                    TO DISK = @path
                    WITH FORMAT, INIT, NAME = N'WarehouseDB-Full Backup';";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@path", tempBakPath);
                cmd.ExecuteNonQuery();

                string? targetDir = Path.GetDirectoryName(targetBackupPath);
                if (!string.IsNullOrEmpty(targetDir))
                    Directory.CreateDirectory(targetDir);

                File.Copy(tempBakPath, targetBackupPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempBakPath))
                {
                    try { File.Delete(tempBakPath); } catch { }
                }
            }
        }

        public static void RestoreBackup(string sourceBackupPath)
        {
            if (!File.Exists(sourceBackupPath))
                throw new FileNotFoundException("Файл резервной копии не найден.", sourceBackupPath);

            string stagingDir = PrepareStagingFolder();
            string tempBakPath = Path.Combine(stagingDir, $"WarehouseDB_restore_{Guid.NewGuid():N}.bak");

            try
            {
                File.Copy(sourceBackupPath, tempBakPath, overwrite: true);
                SqlConnection.ClearAllPools();

                using var conn = new SqlConnection(DatabaseHelper.MasterConnectionString);
                conn.Open();

                const string sql = @"
                    ALTER DATABASE [WarehouseDB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    RESTORE DATABASE [WarehouseDB] FROM DISK = @path WITH REPLACE;
                    ALTER DATABASE [WarehouseDB] SET MULTI_USER;";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@path", tempBakPath);
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // На случай сбоя возвращаем БД в многопользовательский режим
                try
                {
                    using var conn = new SqlConnection(DatabaseHelper.MasterConnectionString);
                    conn.Open();
                    using var cmd = new SqlCommand("ALTER DATABASE [WarehouseDB] SET MULTI_USER;", conn);
                    cmd.ExecuteNonQuery();
                }
                catch { }
                throw;
            }
            finally
            {
                if (File.Exists(tempBakPath))
                {
                    try { File.Delete(tempBakPath); } catch { }
                }
            }
        }
    }
}