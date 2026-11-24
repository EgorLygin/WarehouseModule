using System.Globalization;
using WarehouseModule.Models;

namespace WarehouseModule.Data;

public class AuditRepository
{
    public void Log(int? userId, string action, string details = "")
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO AuditLog (UserId, Action, Details, CreatedAt)
            VALUES (@userId, @action, @details, @createdAt);
            """;
        cmd.Parameters.AddWithValue("@userId", userId.HasValue ? userId.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@action", action);
        cmd.Parameters.AddWithValue("@details", details);
        cmd.Parameters.AddWithValue("@createdAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        cmd.ExecuteNonQuery();
    }

    public List<AuditEntry> GetLogs(string? loginFilter = null, DateTime? from = null, DateTime? to = null)
    {
        var list = new List<AuditEntry>();
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();

        var sql = """
            SELECT a.Id, a.UserId, COALESCE(u.Login, 'система') AS UserLogin,
                   a.Action, a.Details, a.CreatedAt
            FROM AuditLog a
            LEFT JOIN Users u ON u.Id = a.UserId
            WHERE 1 = 1
            """;

        if (!string.IsNullOrWhiteSpace(loginFilter))
        {
            sql += " AND LOWER(COALESCE(u.Login, '')) LIKE @login";
            cmd.Parameters.AddWithValue("@login", $"%{loginFilter.Trim().ToLowerInvariant()}%");
        }

        if (from.HasValue)
        {
            sql += " AND a.CreatedAt >= @from";
            cmd.Parameters.AddWithValue("@from", from.Value.Date.ToString("yyyy-MM-dd 00:00:00"));
        }

        if (to.HasValue)
        {
            sql += " AND a.CreatedAt <= @to";
            cmd.Parameters.AddWithValue("@to", to.Value.Date.ToString("yyyy-MM-dd 23:59:59"));
        }

        sql += " ORDER BY a.Id DESC LIMIT 500;";
        cmd.CommandText = sql;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new AuditEntry
            {
                Id = reader.GetInt32(0),
                UserId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                UserLogin = reader.GetString(2),
                Action = reader.GetString(3),
                Details = reader.GetString(4),
                CreatedAt = DateTime.ParseExact(reader.GetString(5), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            });
        }

        return list;
    }
}