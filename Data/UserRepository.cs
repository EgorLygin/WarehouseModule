using WarehouseModule.Models;
using WarehouseModule.Services;

namespace WarehouseModule.Data;

public class UserRepository
{
    public User? GetByLogin(string login)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, Login, PasswordHash, PasswordEncrypted, FullName, Role, IsActive
            FROM Users
            WHERE LOWER(Login) = LOWER(@login)
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("@login", login.Trim());

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        return new User
        {
            Id = reader.GetInt32(0),
            Login = reader.GetString(1),
            PasswordHash = reader.GetString(2),
            PasswordEncrypted = reader.GetString(3),
            FullName = reader.GetString(4),
            Role = reader.GetString(5),
            IsActive = reader.GetInt32(6) == 1
        };
    }

    public List<User> GetAll()
    {
        var list = new List<User>();
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, Login, PasswordHash, PasswordEncrypted, FullName, Role, IsActive
            FROM Users
            ORDER BY Id;
            """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new User
            {
                Id = reader.GetInt32(0),
                Login = reader.GetString(1),
                PasswordHash = reader.GetString(2),
                PasswordEncrypted = reader.GetString(3),
                FullName = reader.GetString(4),
                Role = reader.GetString(5),
                IsActive = reader.GetInt32(6) == 1
            });
        }

        return list;
    }

    public void CreateUser(string login, string plainPassword, string fullName, string role)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Users (Login, PasswordHash, PasswordEncrypted, FullName, Role, IsActive)
            VALUES (@login, @hash, @enc, @fullName, @role, 1);
            """;
        cmd.Parameters.AddWithValue("@login", login.Trim());
        cmd.Parameters.AddWithValue("@hash", PasswordHasher.ComputeSha256(plainPassword));
        cmd.Parameters.AddWithValue("@enc", PasswordHasher.Encrypt(plainPassword));
        cmd.Parameters.AddWithValue("@fullName", fullName.Trim());
        cmd.Parameters.AddWithValue("@role", role);
        cmd.ExecuteNonQuery();
    }

    public void UpdatePassword(int userId, string newPlainPassword)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Users SET PasswordHash = @hash, PasswordEncrypted = @enc WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@hash", PasswordHasher.ComputeSha256(newPlainPassword));
        cmd.Parameters.AddWithValue("@enc", PasswordHasher.Encrypt(newPlainPassword));
        cmd.Parameters.AddWithValue("@id", userId);
        cmd.ExecuteNonQuery();
    }

    public void UpdateRole(int userId, string newRole)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Users SET Role = @role WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@role", newRole);
        cmd.Parameters.AddWithValue("@id", userId);
        cmd.ExecuteNonQuery();
    }

    public void SetActive(int userId, bool isActive)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Users SET IsActive = @active WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@active", isActive ? 1 : 0);
        cmd.Parameters.AddWithValue("@id", userId);
        cmd.ExecuteNonQuery();
    }

    public void DeleteUser(int userId)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Users WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", userId);
        cmd.ExecuteNonQuery();
    }
}