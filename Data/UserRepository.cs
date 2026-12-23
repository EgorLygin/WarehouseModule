using Microsoft.Data.SqlClient;
using WarehouseModule.Models;

namespace WarehouseModule.Data
{
    public class UserRepository
    {
        public List<User> GetAll()
        {
            var list = new List<User>();
            using var conn = DatabaseHelper.GetConnection();
            const string sql = @"
                SELECT Id, Login, PasswordHash, FullName, Role, IsActive
                FROM dbo.Users
                ORDER BY Id;";

            using var cmd = new SqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(MapUser(reader));
            }
            return list;
        }

        public User? GetByLogin(string login)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string sql = @"
                SELECT Id, Login, PasswordHash, FullName, Role, IsActive
                FROM dbo.Users
                WHERE Login = @Login;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Login", login.Trim());

            using var reader = cmd.ExecuteReader();
            return reader.Read() ? MapUser(reader) : null;
        }

        public User? GetById(int id)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string sql = @"
                SELECT Id, Login, PasswordHash, FullName, Role, IsActive
                FROM dbo.Users
                WHERE Id = @Id;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);

            using var reader = cmd.ExecuteReader();
            return reader.Read() ? MapUser(reader) : null;
        }

        public int Add(User user)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                const string sql = @"
                    INSERT INTO dbo.Users (Login, PasswordHash, FullName, Role, IsActive)
                    VALUES (@Login, @PasswordHash, @FullName, @Role, @IsActive);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Login", user.Login.Trim());
                cmd.Parameters.AddWithValue("@PasswordHash", user.PasswordHash);
                cmd.Parameters.AddWithValue("@FullName", user.FullName.Trim());
                cmd.Parameters.AddWithValue("@Role", user.Role);
                cmd.Parameters.AddWithValue("@IsActive", user.IsActive);

                return (int)cmd.ExecuteScalar()!;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                throw new InvalidOperationException($"Пользователь с логином «{user.Login}» уже существует.");
            }
        }

        public void UpdateRole(int userId, string newRole)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string sql = "UPDATE dbo.Users SET Role = @Role WHERE Id = @Id;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Role", newRole);
            cmd.Parameters.AddWithValue("@Id", userId);
            cmd.ExecuteNonQuery();
        }

        public void UpdatePasswordHash(int userId, string newPasswordHash)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string sql = "UPDATE dbo.Users SET PasswordHash = @PasswordHash WHERE Id = @Id;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@PasswordHash", newPasswordHash);
            cmd.Parameters.AddWithValue("@Id", userId);
            cmd.ExecuteNonQuery();
        }

        public void SetActive(int userId, bool isActive)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string sql = "UPDATE dbo.Users SET IsActive = @IsActive WHERE Id = @Id;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@IsActive", isActive);
            cmd.Parameters.AddWithValue("@Id", userId);
            cmd.ExecuteNonQuery();
        }

        public void Delete(int userId)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string sql = "DELETE FROM dbo.Users WHERE Id = @Id;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", userId);
            cmd.ExecuteNonQuery();
        }

        private static User MapUser(SqlDataReader reader) => new()
        {
            Id = reader.GetInt32(0),
            Login = reader.GetString(1),
            PasswordHash = reader.GetString(2),
            FullName = reader.GetString(3),
            Role = reader.GetString(4),
            IsActive = reader.GetBoolean(5)
        };
    }
}