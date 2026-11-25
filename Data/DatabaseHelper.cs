using Microsoft.Data.Sqlite;
using WarehouseModule.Services;

namespace WarehouseModule.Data;

public static class DatabaseHelper
{
    public static string DbPath => Path.Combine(AppContext.BaseDirectory, "warehouse.db");

    public static string ConnectionString => $"Data Source={DbPath};Foreign Keys=True;";

    public static SqliteConnection GetConnection()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();

        return connection;
    }

    public static void InitializeDatabase()
    {
        using var conn = GetConnection();
        using var transaction = conn.BeginTransaction();

        string ddl = """
            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Login TEXT NOT NULL UNIQUE,
                PasswordHash TEXT NOT NULL,
                PasswordEncrypted TEXT NOT NULL DEFAULT '',
                FullName TEXT NOT NULL,
                Role TEXT NOT NULL CHECK (Role IN ('SuperAdmin', 'Admin', 'User')),
                IsActive INTEGER NOT NULL DEFAULT 1
            );

            CREATE TABLE IF NOT EXISTS Categories (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE,
                Description TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS Suppliers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE,
                Phone TEXT NOT NULL DEFAULT '',
                Email TEXT NOT NULL DEFAULT '',
                Address TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS Products (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Sku TEXT NOT NULL UNIQUE,
                Name TEXT NOT NULL,
                CategoryId INTEGER NOT NULL,
                Unit TEXT NOT NULL DEFAULT 'шт.',
                Price REAL NOT NULL DEFAULT 0 CHECK (Price >= 0),
                Quantity INTEGER NOT NULL DEFAULT 0 CHECK (Quantity >= 0),
                MinQuantity INTEGER NOT NULL DEFAULT 0 CHECK (MinQuantity >= 0),
                Location TEXT NOT NULL DEFAULT '',
                FOREIGN KEY (CategoryId) REFERENCES Categories(Id) ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS Operations (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OperationType TEXT NOT NULL CHECK (OperationType IN ('Приход', 'Расход', 'Списание')),
                ProductId INTEGER NOT NULL,
                SupplierId INTEGER NULL,
                UserId INTEGER NOT NULL,
                QuantityDelta INTEGER NOT NULL,
                UnitPrice REAL NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL,
                Comment TEXT NOT NULL DEFAULT '',
                FOREIGN KEY (ProductId) REFERENCES Products(Id) ON DELETE RESTRICT,
                FOREIGN KEY (SupplierId) REFERENCES Suppliers(Id) ON DELETE SET NULL,
                FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE RESTRICT
            );

            CREATE TABLE IF NOT EXISTS AuditLog (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NULL,
                Action TEXT NOT NULL,
                Details TEXT NOT NULL DEFAULT '',
                CreatedAt TEXT NOT NULL,
                FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE SET NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Products_CategoryId ON Products(CategoryId);
            CREATE INDEX IF NOT EXISTS IX_Operations_ProductId ON Operations(ProductId);
            CREATE INDEX IF NOT EXISTS IX_Operations_CreatedAt ON Operations(CreatedAt);
            """;

        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = ddl;
            cmd.ExecuteNonQuery();
        }

        SeedInitialData(conn, transaction);
        transaction.Commit();
    }

    private static void SeedInitialData(SqliteConnection conn, SqliteTransaction transaction)
    {
        using var checkCmd = conn.CreateCommand();
        checkCmd.Transaction = transaction;
        checkCmd.CommandText = "SELECT COUNT(*) FROM Users;";
        long usersCount = Convert.ToInt64(checkCmd.ExecuteScalar());
        if (usersCount > 0)
            return;

        string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        // 1. Пользователи (главный админ, обычный админ и кладовщик)
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = """
                INSERT INTO Users (Login, PasswordHash, PasswordEncrypted, FullName, Role, IsActive) VALUES
                ('admin',   @saHash,  @saEnc,  'Главный администратор склада', 'SuperAdmin', 1),
                ('manager', @admHash, @admEnc, 'Сидоров Алексей (администратор)', 'Admin', 1),
                ('user',    @usrHash, @usrEnc, 'Иванов Иван (кладовщик)', 'User', 1);
                """;
            cmd.Parameters.AddWithValue("@saHash", PasswordHasher.ComputeSha256("admin123"));
            cmd.Parameters.AddWithValue("@saEnc", PasswordHasher.Encrypt("admin123"));
            cmd.Parameters.AddWithValue("@admHash", PasswordHasher.ComputeSha256("manager123"));
            cmd.Parameters.AddWithValue("@admEnc", PasswordHasher.Encrypt("manager123"));
            cmd.Parameters.AddWithValue("@usrHash", PasswordHasher.ComputeSha256("user123"));
            cmd.Parameters.AddWithValue("@usrEnc", PasswordHasher.Encrypt("user123"));
            cmd.ExecuteNonQuery();
        }

        // 2. Категории товаров
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = """
                INSERT INTO Categories (Name, Description) VALUES
                ('Комплектующие ПК', 'Процессоры, накопители, оперативная память и материнские платы'),
                ('Периферия', 'Клавиатуры, мыши, мониторы и гарнитуры'),
                ('Сетевое оборудование', 'Маршрутизаторы, коммутаторы, патчи и кабели'),
                ('Расходные материалы', 'Термопаста, стяжки, чистящие средства и упаковка');
                """;
            cmd.ExecuteNonQuery();
        }

        // 3. Поставщики
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = """
                INSERT INTO Suppliers (Name, Phone, Email, Address) VALUES
                ('ООО «ТехноСнаб»', '+7 (978) 111-22-33', 'sales@tehnosnab.ru', 'г. Симферополь, ул. Киевская, 44'),
                ('АО «КрымЭлектроника»', '+7 (978) 444-55-66', 'info@krymelectro.ru', 'г. Феодосия, ул. Земская, 12'),
                ('ИП Смирнов А.В.', '+7 (978) 777-88-99', 'smirnov.opt@mail.ru', 'г. Севастополь, пр. Генерала Острякова, 78');
                """;
            cmd.ExecuteNonQuery();
        }

        // 4. Демонстрационная номенклатура
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = """
                INSERT INTO Products (Sku, Name, CategoryId, Unit, Price, Quantity, MinQuantity, Location) VALUES
                ('CMP-001', 'SSD-накопитель NVMe 1 ТБ', 1, 'шт.', 6490.00, 18, 5, 'Стеллаж А-1'),
                ('CMP-002', 'Оперативная память DDR4 16 ГБ', 1, 'шт.', 3850.00, 4, 6, 'Стеллаж А-2'),
                ('CMP-003', 'Блок питания 650 Вт 80+ Bronze', 1, 'шт.', 5200.00, 0, 3, 'Стеллаж А-3'),
                ('PER-001', 'Клавиатура механическая проводная', 2, 'шт.', 4100.00, 12, 4, 'Стеллаж Б-1'),
                ('PER-002', 'Мышь оптическая беспроводная', 2, 'шт.', 1650.00, 25, 10, 'Стеллаж Б-2'),
                ('NET-001', 'Маршрутизатор Wi-Fi 6 двухдиапазонный', 3, 'шт.', 4900.00, 3, 5, 'Стеллаж В-1'),
                ('NET-002', 'Патч-корд UTP Cat.5e 3 м', 3, 'шт.', 190.00, 80, 20, 'Стеллаж В-2'),
                ('CON-001', 'Термопаста шприц 4 г', 4, 'шт.', 450.00, 15, 5, 'Стеллаж Г-1');
                """;
            cmd.ExecuteNonQuery();
        }

        // 5. Начальная запись в журнале операций и аудите
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = """
                INSERT INTO Operations (OperationType, ProductId, SupplierId, UserId, QuantityDelta, UnitPrice, CreatedAt, Comment)
                VALUES ('Приход', 1, 1, 1, 18, 6490.00, @now, 'Начальный ввод остатков');

                INSERT INTO AuditLog (UserId, Action, Details, CreatedAt)
                VALUES (1, 'Инициализация БД', 'Создана структура базы данных и загружены начальные справочники', @now);
                """;
            cmd.Parameters.AddWithValue("@now", now);
            cmd.ExecuteNonQuery();
        }
    }
}