using System.Globalization;
using WarehouseModule.Models;

namespace WarehouseModule.Data;

public class OperationRepository
{
    public List<StockOperation> GetOperations(DateTime? from = null, DateTime? to = null, string? operationType = null)
    {
        var list = new List<StockOperation>();
        using var conn = DatabaseHelper.GetConnection();
        using var cmd = conn.CreateCommand();

        var sql = """
            SELECT o.Id, o.OperationType, o.ProductId, p.Sku, p.Name,
                   o.SupplierId, COALESCE(s.Name, '—') AS SupplierName,
                   o.UserId, u.FullName, o.QuantityDelta, o.UnitPrice, o.CreatedAt, o.Comment
            FROM Operations o
            INNER JOIN Products p ON p.Id = o.ProductId
            INNER JOIN Users u ON u.Id = o.UserId
            LEFT JOIN Suppliers s ON s.Id = o.SupplierId
            WHERE 1 = 1
            """;

        if (from.HasValue)
        {
            sql += " AND o.CreatedAt >= @from";
            cmd.Parameters.AddWithValue("@from", from.Value.Date.ToString("yyyy-MM-dd 00:00:00"));
        }

        if (to.HasValue)
        {
            sql += " AND o.CreatedAt <= @to";
            cmd.Parameters.AddWithValue("@to", to.Value.Date.ToString("yyyy-MM-dd 23:59:59"));
        }

        if (!string.IsNullOrWhiteSpace(operationType) && operationType != "Все")
        {
            sql += " AND o.OperationType = @opType";
            cmd.Parameters.AddWithValue("@opType", operationType);
        }

        sql += " ORDER BY o.Id DESC;";
        cmd.CommandText = sql;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new StockOperation
            {
                Id = reader.GetInt32(0),
                OperationType = reader.GetString(1),
                ProductId = reader.GetInt32(2),
                ProductSku = reader.GetString(3),
                ProductName = reader.GetString(4),
                SupplierId = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                SupplierName = reader.GetString(6),
                UserId = reader.GetInt32(7),
                UserFullName = reader.GetString(8),
                QuantityDelta = reader.GetInt32(9),
                UnitPrice = reader.GetDecimal(10),
                CreatedAt = DateTime.ParseExact(reader.GetString(11), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                Comment = reader.GetString(12)
            });
        }

        return list;
    }

    /// <summary>
    /// Проводит складскую операцию (Приход / Расход / Списание) атомарно внутри SQL-транзакции.
    /// </summary>
    public void ExecuteOperation(
        string operationType,
        int productId,
        int quantity,
        decimal unitPrice,
        int userId,
        int? supplierId = null,
        string comment = "")
    {
        if (quantity <= 0)
            throw new ArgumentException("Количество должно быть больше нуля.");

        int delta = operationType == "Приход" ? quantity : -quantity;

        using var conn = DatabaseHelper.GetConnection();
        using var transaction = conn.BeginTransaction();

        // 1. Проверяем текущий остаток товара
        using (var checkCmd = conn.CreateCommand())
        {
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Quantity, Name FROM Products WHERE Id = @id;";
            checkCmd.Parameters.AddWithValue("@id", productId);

            using var reader = checkCmd.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("Товар не найден в базе данных.");

            int currentQty = reader.GetInt32(0);
            string productName = reader.GetString(1);

            if (currentQty + delta < 0)
                throw new InvalidOperationException(
                    $"Недостаточно товара «{productName}» на складе. Доступно: {currentQty}, запрошено: {quantity}.");
        }

        // 2. Обновляем остаток в таблице Products
        using (var updateCmd = conn.CreateCommand())
        {
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = "UPDATE Products SET Quantity = Quantity + @delta WHERE Id = @id;";
            updateCmd.Parameters.AddWithValue("@delta", delta);
            updateCmd.Parameters.AddWithValue("@id", productId);
            updateCmd.ExecuteNonQuery();
        }

        // 3. Добавляем запись в журнал Operations
        using (var insertCmd = conn.CreateCommand())
        {
            insertCmd.Transaction = transaction;
            insertCmd.CommandText = """
                INSERT INTO Operations (OperationType, ProductId, SupplierId, UserId, QuantityDelta, UnitPrice, CreatedAt, Comment)
                VALUES (@type, @prodId, @supId, @userId, @delta, @price, @createdAt, @comment);
                """;
            insertCmd.Parameters.AddWithValue("@type", operationType);
            insertCmd.Parameters.AddWithValue("@prodId", productId);
            insertCmd.Parameters.AddWithValue("@supId", supplierId.HasValue ? supplierId.Value : DBNull.Value);
            insertCmd.Parameters.AddWithValue("@userId", userId);
            insertCmd.Parameters.AddWithValue("@delta", delta);
            insertCmd.Parameters.AddWithValue("@price", unitPrice);
            insertCmd.Parameters.AddWithValue("@createdAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            insertCmd.Parameters.AddWithValue("@comment", comment.Trim());
            insertCmd.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    /// <summary>
    /// Сторно (отмена) операции администратором с обратным пересчётом остатка.
    /// </summary>
    public void CancelOperation(int operationId, int adminUserId)
    {
        using var conn = DatabaseHelper.GetConnection();
        using var transaction = conn.BeginTransaction();

        int productId;
        int oldDelta;
        string opType;

        using (var getCmd = conn.CreateCommand())
        {
            getCmd.Transaction = transaction;
            getCmd.CommandText = "SELECT ProductId, QuantityDelta, OperationType FROM Operations WHERE Id = @id;";
            getCmd.Parameters.AddWithValue("@id", operationId);

            using var reader = getCmd.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("Операция не найдена.");

            productId = reader.GetInt32(0);
            oldDelta = reader.GetInt32(1);
            opType = reader.GetString(2);
        }

        int reverseDelta = -oldDelta;

        using (var checkCmd = conn.CreateCommand())
        {
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Quantity FROM Products WHERE Id = @id;";
            checkCmd.Parameters.AddWithValue("@id", productId);
            int currentQty = Convert.ToInt32(checkCmd.ExecuteScalar());

            if (currentQty + reverseDelta < 0)
                throw new InvalidOperationException(
                    "Невозможно отменить приход: часть этого товара уже была отгружена, остаток станет отрицательным.");
        }

        using (var updCmd = conn.CreateCommand())
        {
            updCmd.Transaction = transaction;
            updCmd.CommandText = "UPDATE Products SET Quantity = Quantity + @rev WHERE Id = @id;";
            updCmd.Parameters.AddWithValue("@rev", reverseDelta);
            updCmd.Parameters.AddWithValue("@id", productId);
            updCmd.ExecuteNonQuery();
        }

        using (var delCmd = conn.CreateCommand())
        {
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM Operations WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", operationId);
            delCmd.ExecuteNonQuery();
        }

        using (var auditCmd = conn.CreateCommand())
        {
            auditCmd.Transaction = transaction;
            auditCmd.CommandText = """
                INSERT INTO AuditLog (UserId, Action, Details, CreatedAt)
                VALUES (@uid, 'Отмена операции', @details, @now);
                """;
            auditCmd.Parameters.AddWithValue("@uid", adminUserId);
            auditCmd.Parameters.AddWithValue("@details", $"Сторно операции #{operationId} ({opType}, изменение {oldDelta})");
            auditCmd.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            auditCmd.ExecuteNonQuery();
        }

        transaction.Commit();
    }
}