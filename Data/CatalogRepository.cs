using WarehouseModule.Models;

namespace WarehouseModule.Data;

public class CatalogRepository
{
    // ================= КАТЕГОРИИ =================

    public List<Category> GetCategories()
    {
        var list = new List<Category>();
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, Description FROM Categories ORDER BY Name;";

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Category
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Description = reader.GetString(2)
            });
        }

        return list;
    }

    public void AddCategory(string name, string description)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO Categories (Name, Description) VALUES (@name, @desc);";
        cmd.Parameters.AddWithValue("@name", name.Trim());
        cmd.Parameters.AddWithValue("@desc", description.Trim());
        cmd.ExecuteNonQuery();
    }

    public void UpdateCategory(int id, string name, string description)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Categories SET Name = @name, Description = @desc WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@name", name.Trim());
        cmd.Parameters.AddWithValue("@desc", description.Trim());
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    public void DeleteCategory(int id)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Categories WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    // ================= ПОСТАВЩИКИ =================

    public List<Supplier> GetSuppliers()
    {
        var list = new List<Supplier>();
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, Phone, Email, Address FROM Suppliers ORDER BY Name;";

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Supplier
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Phone = reader.GetString(2),
                Email = reader.GetString(3),
                Address = reader.GetString(4)
            });
        }

        return list;
    }

    public void AddSupplier(Supplier supplier)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Suppliers (Name, Phone, Email, Address)
            VALUES (@name, @phone, @email, @address);
            """;
        cmd.Parameters.AddWithValue("@name", supplier.Name.Trim());
        cmd.Parameters.AddWithValue("@phone", supplier.Phone.Trim());
        cmd.Parameters.AddWithValue("@email", supplier.Email.Trim());
        cmd.Parameters.AddWithValue("@address", supplier.Address.Trim());
        cmd.ExecuteNonQuery();
    }

    public void UpdateSupplier(Supplier supplier)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Suppliers
            SET Name = @name, Phone = @phone, Email = @email, Address = @address
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@name", supplier.Name.Trim());
        cmd.Parameters.AddWithValue("@phone", supplier.Phone.Trim());
        cmd.Parameters.AddWithValue("@email", supplier.Email.Trim());
        cmd.Parameters.AddWithValue("@address", supplier.Address.Trim());
        cmd.Parameters.AddWithValue("@id", supplier.Id);
        cmd.ExecuteNonQuery();
    }

    public void DeleteSupplier(int id)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Suppliers WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    // ================= ТОВАРЫ =================

    public List<Product> GetProducts(string? search = null, int? categoryId = null, bool onlyLowStock = false)
    {
        var list = new List<Product>();
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();

        var sql = """
            SELECT p.Id, p.Sku, p.Name, p.CategoryId, c.Name AS CategoryName,
                   p.Unit, p.Price, p.Quantity, p.MinQuantity, p.Location
            FROM Products p
            INNER JOIN Categories c ON c.Id = p.CategoryId
            WHERE 1 = 1
            """;

        if (!string.IsNullOrWhiteSpace(search))
        {
            sql += " AND (LOWER(p.Sku) LIKE @q OR LOWER(p.Name) LIKE @q OR LOWER(p.Location) LIKE @q)";
            cmd.Parameters.AddWithValue("@q", $"%{search.Trim().ToLowerInvariant()}%");
        }

        if (categoryId.HasValue && categoryId.Value > 0)
        {
            sql += " AND p.CategoryId = @catId";
            cmd.Parameters.AddWithValue("@catId", categoryId.Value);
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
            list.Add(new Product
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
                Location = reader.GetString(9)
            });
        }

        return list;
    }

    public void AddProduct(Product product)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Products (Sku, Name, CategoryId, Unit, Price, Quantity, MinQuantity, Location)
            VALUES (@sku, @name, @catId, @unit, @price, @qty, @minQty, @loc);
            """;
        cmd.Parameters.AddWithValue("@sku", product.Sku.Trim());
        cmd.Parameters.AddWithValue("@name", product.Name.Trim());
        cmd.Parameters.AddWithValue("@catId", product.CategoryId);
        cmd.Parameters.AddWithValue("@unit", product.Unit.Trim());
        cmd.Parameters.AddWithValue("@price", product.Price);
        cmd.Parameters.AddWithValue("@qty", product.Quantity);
        cmd.Parameters.AddWithValue("@minQty", product.MinQuantity);
        cmd.Parameters.AddWithValue("@loc", product.Location.Trim());
        cmd.ExecuteNonQuery();
    }

    public void UpdateProduct(Product product)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Products
            SET Sku = @sku, Name = @name, CategoryId = @catId, Unit = @unit,
                Price = @price, MinQuantity = @minQty, Location = @loc
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@sku", product.Sku.Trim());
        cmd.Parameters.AddWithValue("@name", product.Name.Trim());
        cmd.Parameters.AddWithValue("@catId", product.CategoryId);
        cmd.Parameters.AddWithValue("@unit", product.Unit.Trim());
        cmd.Parameters.AddWithValue("@price", product.Price);
        cmd.Parameters.AddWithValue("@minQty", product.MinQuantity);
        cmd.Parameters.AddWithValue("@loc", product.Location.Trim());
        cmd.Parameters.AddWithValue("@id", product.Id);
        cmd.ExecuteNonQuery();
    }

    public void DeleteProduct(int id)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Products WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }
}