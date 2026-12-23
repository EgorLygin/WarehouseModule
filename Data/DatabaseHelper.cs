using Microsoft.Data.SqlClient;

namespace WarehouseModule.Data
{
    public static class DatabaseHelper
    {
        public static string ConnectionString { get; } =
            @"Server=.\SQLEXPRESS;Database=WarehouseDB;Trusted_Connection=True;TrustServerCertificate=True;";

        public static string MasterConnectionString { get; } =
            @"Server=.\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True;";

        public static SqlConnection GetConnection()
        {
            var conn = new SqlConnection(ConnectionString);
            conn.Open();
            return conn;
        }

        public static void InitializeDatabase()
        {
            // Проверяем доступность сервера и базы WarehouseDB (схема уже создана в SSMS 22)
            using var conn = GetConnection();
            using var cmd = new SqlCommand("SELECT 1;", conn);
            cmd.ExecuteScalar();
        }
    }
}