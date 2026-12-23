using Microsoft.Data.SqlClient;
using WarehouseModule.Models;
using WarehouseModule.Utils;

namespace WarehouseModule.Data
{
    public class AuditRepository
    {
        public void Log(int? ignoredUserId, string action, string? details = null)
        {
            string role = CurrentSession.CurrentUser?.RoleDisplayName ?? "Система";
            Log(role, action, details);
        }

        public void Log(string actorRole, string action, string? details = null)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string sql = @"
                INSERT INTO dbo.AuditLog (ActorRole, Action, Details)
                VALUES (@ActorRole, @Action, @Details);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@ActorRole",
                string.IsNullOrWhiteSpace(actorRole) ? "Система" : actorRole.Trim());
            cmd.Parameters.AddWithValue("@Action", action.Trim());
            cmd.Parameters.AddWithValue("@Details",
                string.IsNullOrWhiteSpace(details) ? DBNull.Value : details.Trim());
            cmd.ExecuteNonQuery();
        }

        public List<AuditEntry> GetEntries(string? roleFilter = null, int limit = 500)
        {
            var list = new List<AuditEntry>();
            using var conn = DatabaseHelper.GetConnection();

            var sql = @"
                SELECT TOP (@Limit) Id, ActorRole, Action, Details, CreatedAt
                FROM dbo.AuditLog
                WHERE 1 = 1";

            using var cmd = new SqlCommand();
            cmd.Connection = conn;
            cmd.Parameters.AddWithValue("@Limit", limit);

            if (!string.IsNullOrWhiteSpace(roleFilter))
            {
                sql += " AND (ActorRole LIKE @Filter OR Action LIKE @Filter OR ISNULL(Details, N'') LIKE @Filter)";
                cmd.Parameters.AddWithValue("@Filter", $"%{roleFilter.Trim()}%");
            }

            sql += " ORDER BY CreatedAt DESC, Id DESC;";
            cmd.CommandText = sql;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new AuditEntry
                {
                    Id = reader.GetInt32(0),
                    ActorRole = reader.GetString(1),
                    Action = reader.GetString(2),
                    Details = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                    CreatedAt = reader.GetDateTime(4)
                });
            }
            return list;
        }
    }
}