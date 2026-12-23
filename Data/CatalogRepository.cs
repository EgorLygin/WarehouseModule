using Microsoft.Data.SqlClient;
using WarehouseModule.Models;

namespace WarehouseModule.Data
{
    public class CatalogRepository
    {
        // ==================== КАТЕГОРИИ ====================

        public List<Category> GetCategories()
        {
            var list = new List<Category>();
            using var conn = DatabaseHelper.GetConnection();
            const string sql = "SELECT Id, Name, Description FROM dbo.Categories ORDER BY Name;";

            using var cmd = new SqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Category
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Description = reader.IsDBNull(2) ? string.Empty : reader.GetString(2)
                });
            }
            return list;
        }

        public int AddCategory(Category category)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                const string sql = @"
                    INSERT INTO dbo.Categories (Name, Description)
                    VALUES (@Name, @Description);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Name", category.Name.Trim());
                cmd.Parameters.AddWithValue("@Description",
                    string.IsNullOrWhiteSpace(category.Description) ? DBNull.Value : category.Description.Trim());

                return (int)cmd.ExecuteScalar()!;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                throw new InvalidOperationException($"Категория «{category.Name}» уже существует.");
            }
        }

        public void UpdateCategory(Category category)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                const string sql = @"
                    UPDATE dbo.Categories
                    SET Name = @Name, Description = @Description
                    WHERE Id = @Id;";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Name", category.Name.Trim());
                cmd.Parameters.AddWithValue("@Description",
                    string.IsNullOrWhiteSpace(category.Description) ? DBNull.Value : category.Description.Trim());
                cmd.Parameters.AddWithValue("@Id", category.Id);
                cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                throw new InvalidOperationException($"Категория «{category.Name}» уже существует.");
            }
        }

        public int AddCategory(string name, string? description)
            => AddCategory(new Category { Name = name, Description = description ?? string.Empty });

        public void UpdateCategory(int id, string name, string? description)
            => UpdateCategory(new Category { Id = id, Name = name, Description = description ?? string.Empty });
        public void DeleteCategory(int id)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                const string sql = "DELETE FROM dbo.Categories WHERE Id = @Id;";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Id", id);
                cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException("Нельзя удалить категорию, к которой привязаны товары.");
            }
        }

        // ==================== ПОСТАВЩИКИ ====================

        public List<Supplier> GetSuppliers()
        {
            var list = new List<Supplier>();
            using var conn = DatabaseHelper.GetConnection();
            const string sql = "SELECT Id, Name, Phone, Email, Address FROM dbo.Suppliers ORDER BY Name;";

            using var cmd = new SqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new Supplier
                {
                    Id = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    Phone = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    Email = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                    Address = reader.IsDBNull(4) ? string.Empty : reader.GetString(4)
                });
            }
            return list;
        }

        public int AddSupplier(Supplier supplier)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                const string sql = @"
                    INSERT INTO dbo.Suppliers (Name, Phone, Email, Address)
                    VALUES (@Name, @Phone, @Email, @Address);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Name", supplier.Name.Trim());
                cmd.Parameters.AddWithValue("@Phone",
                    string.IsNullOrWhiteSpace(supplier.Phone) ? DBNull.Value : supplier.Phone.Trim());
                cmd.Parameters.AddWithValue("@Email",
                    string.IsNullOrWhiteSpace(supplier.Email) ? DBNull.Value : supplier.Email.Trim());
                cmd.Parameters.AddWithValue("@Address",
                    string.IsNullOrWhiteSpace(supplier.Address) ? DBNull.Value : supplier.Address.Trim());

                return (int)cmd.ExecuteScalar()!;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                throw new InvalidOperationException($"Поставщик «{supplier.Name}» уже существует.");
            }
        }

        public void UpdateSupplier(Supplier supplier)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                const string sql = @"
                    UPDATE dbo.Suppliers
                    SET Name = @Name, Phone = @Phone, Email = @Email, Address = @Address
                    WHERE Id = @Id;";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Name", supplier.Name.Trim());
                cmd.Parameters.AddWithValue("@Phone",
                    string.IsNullOrWhiteSpace(supplier.Phone) ? DBNull.Value : supplier.Phone.Trim());
                cmd.Parameters.AddWithValue("@Email",
                    string.IsNullOrWhiteSpace(supplier.Email) ? DBNull.Value : supplier.Email.Trim());
                cmd.Parameters.AddWithValue("@Address",
                    string.IsNullOrWhiteSpace(supplier.Address) ? DBNull.Value : supplier.Address.Trim());
                cmd.Parameters.AddWithValue("@Id", supplier.Id);
                cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                throw new InvalidOperationException($"Поставщик «{supplier.Name}» уже существует.");
            }
        }

        public void DeleteSupplier(int id)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string sql = "DELETE FROM dbo.Suppliers WHERE Id = @Id;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.ExecuteNonQuery();
        }

        // ==================== ТОВАРЫ ====================

        public List<Product> GetProducts(string? search = null, int? categoryId = null, bool onlyLowStock = false)
        {
            var list = new List<Product>();
            using var conn = DatabaseHelper.GetConnection();

            var sql = @"
                SELECT p.Id, p.Sku, p.Name, p.CategoryId, c.Name AS CategoryName,
                       p.Unit, p.Price, p.Quantity, p.MinQuantity, p.Location
                FROM dbo.Products p
                INNER JOIN dbo.Categories c ON c.Id = p.CategoryId
                WHERE 1 = 1";

            using var cmd = new SqlCommand();
            cmd.Connection = conn;

            if (!string.IsNullOrWhiteSpace(search))
            {
                sql += @" AND (p.Sku LIKE @Search OR p.Name LIKE @Search OR ISNULL(p.Location, N'') LIKE @Search)";
                cmd.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");
            }

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                sql += " AND p.CategoryId = @CategoryId";
                cmd.Parameters.AddWithValue("@CategoryId", categoryId.Value);
            }

            if (onlyLowStock)
            {
                sql += " AND p.Quantity <= p.MinQuantity";
            }

            sql += " ORDER BY p.Name;";
            cmd.CommandText = sql;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(MapProduct(reader));
            }
            return list;
        }

        public Product? GetProductById(int id)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string sql = @"
                SELECT p.Id, p.Sku, p.Name, p.CategoryId, c.Name AS CategoryName,
                       p.Unit, p.Price, p.Quantity, p.MinQuantity, p.Location
                FROM dbo.Products p
                INNER JOIN dbo.Categories c ON c.Id = p.CategoryId
                WHERE p.Id = @Id;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);

            using var reader = cmd.ExecuteReader();
            return reader.Read() ? MapProduct(reader) : null;
        }

        public int AddProduct(Product product)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                const string sql = @"
                    INSERT INTO dbo.Products (Sku, Name, CategoryId, Unit, Price, Quantity, MinQuantity, Location)
                    VALUES (@Sku, @Name, @CategoryId, @Unit, @Price, @Quantity, @MinQuantity, @Location);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Sku", product.Sku.Trim());
                cmd.Parameters.AddWithValue("@Name", product.Name.Trim());
                cmd.Parameters.AddWithValue("@CategoryId", product.CategoryId);
                cmd.Parameters.AddWithValue("@Unit", string.IsNullOrWhiteSpace(product.Unit) ? "шт." : product.Unit.Trim());
                cmd.Parameters.AddWithValue("@Price", product.Price);
                cmd.Parameters.AddWithValue("@Quantity", product.Quantity);
                cmd.Parameters.AddWithValue("@MinQuantity", product.MinQuantity);
                cmd.Parameters.AddWithValue("@Location",
                    string.IsNullOrWhiteSpace(product.Location) ? DBNull.Value : product.Location.Trim());

                return (int)cmd.ExecuteScalar()!;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                throw new InvalidOperationException($"Товар с артикулом «{product.Sku}» уже существует.");
            }
        }

        public void UpdateProduct(Product product)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                const string sql = @"
                    UPDATE dbo.Products
                    SET Sku = @Sku,
                        Name = @Name,
                        CategoryId = @CategoryId,
                        Unit = @Unit,
                        Price = @Price,
                        MinQuantity = @MinQuantity,
                        Location = @Location
                    WHERE Id = @Id;";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Sku", product.Sku.Trim());
                cmd.Parameters.AddWithValue("@Name", product.Name.Trim());
                cmd.Parameters.AddWithValue("@CategoryId", product.CategoryId);
                cmd.Parameters.AddWithValue("@Unit", string.IsNullOrWhiteSpace(product.Unit) ? "шт." : product.Unit.Trim());
                cmd.Parameters.AddWithValue("@Price", product.Price);
                cmd.Parameters.AddWithValue("@MinQuantity", product.MinQuantity);
                cmd.Parameters.AddWithValue("@Location",
                    string.IsNullOrWhiteSpace(product.Location) ? DBNull.Value : product.Location.Trim());
                cmd.Parameters.AddWithValue("@Id", product.Id);
                cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                throw new InvalidOperationException($"Товар с артикулом «{product.Sku}» уже существует.");
            }
        }

        public void DeleteProduct(int id)
        {
            try
            {
                using var conn = DatabaseHelper.GetConnection();
                const string sql = "DELETE FROM dbo.Products WHERE Id = @Id;";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Id", id);
                cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 547)
            {
                throw new InvalidOperationException("Нельзя удалить товар, по которому есть записи в истории операций.");
            }
        }

        private static Product MapProduct(SqlDataReader reader) => new()
        {
            Id = reader.GetInt32(0),
            Sku = reader.GetString(1),
            Name = reader.GetString(2),
            CategoryId = reader.GetInt32(3),
            CategoryName = reader.GetString(4),
            Unit = reader.GetString(5),
            Price = reader.GetDecimal(6),
            Quantity = reader.GetInt32(7),
            MinQuantity = reader.GetInt32(8),
            Location = reader.IsDBNull(9) ? string.Empty : reader.GetString(9)
        };
    }
}