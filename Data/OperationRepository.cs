using WarehouseModule.Utils;
using Microsoft.Data.SqlClient;
using WarehouseModule.Models;

namespace WarehouseModule.Data
{
    public class OperationRepository
    {
        public int ExecuteOperation(
    string operationType,
    int productId,
    int quantity,
    decimal unitPrice,
    int ignoredUserId,
    int? supplierId,
    string? comment)
        {
            string operatorRole = CurrentSession.CurrentUser?.RoleDisplayName ?? "Кладовщик";
            return ExecuteOperation(operationType, productId, supplierId, operatorRole, quantity, unitPrice, comment);
        }
        public int ExecuteOperation(
            string operationType,
            int productId,
            int? supplierId,
            string operatorRole,
            int quantity,
            decimal unitPrice,
            string? comment)
        {
            if (quantity <= 0)
                throw new ArgumentException("Количество товара должно быть больше нуля.");

            if (unitPrice < 0)
                throw new ArgumentException("Цена не может быть отрицательной.");

            int delta = operationType == "Приход" ? quantity : -quantity;

            using var conn = DatabaseHelper.GetConnection();
            using var tx = conn.BeginTransaction();

            try
            {
                // 1. Блокируем строку товара на время транзакции и проверяем остаток
                const string selectSql = @"
                    SELECT Name, Quantity
                    FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
                    WHERE Id = @ProductId;";

                string productName;
                int currentQty;

                using (var selectCmd = new SqlCommand(selectSql, conn, tx))
                {
                    selectCmd.Parameters.AddWithValue("@ProductId", productId);
                    using var reader = selectCmd.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("Выбранный товар не найден в базе данных.");

                    productName = reader.GetString(0);
                    currentQty = reader.GetInt32(1);
                }

                if (currentQty + delta < 0)
                {
                    throw new InvalidOperationException(
                        $"Недостаточно товара «{productName}» на складе.\nДоступно: {currentQty}, запрошено: {quantity}.");
                }

                // 2. Обновляем остаток товара
                const string updateSql = @"
                    UPDATE dbo.Products
                    SET Quantity = Quantity + @Delta
                    WHERE Id = @ProductId;";

                using (var updateCmd = new SqlCommand(updateSql, conn, tx))
                {
                    updateCmd.Parameters.AddWithValue("@Delta", delta);
                    updateCmd.Parameters.AddWithValue("@ProductId", productId);
                    updateCmd.ExecuteNonQuery();
                }

                // 3. Добавляем запись в журнал операций (без FK на Users — только OperatorRole)
                const string insertSql = @"
                    INSERT INTO dbo.Operations
                        (OperationType, ProductId, SupplierId, OperatorRole, QuantityDelta, UnitPrice, Comment)
                    VALUES
                        (@OperationType, @ProductId, @SupplierId, @OperatorRole, @QuantityDelta, @UnitPrice, @Comment);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int operationId;
                using (var insertCmd = new SqlCommand(insertSql, conn, tx))
                {
                    insertCmd.Parameters.AddWithValue("@OperationType", operationType);
                    insertCmd.Parameters.AddWithValue("@ProductId", productId);
                    insertCmd.Parameters.AddWithValue("@SupplierId",
                        supplierId.HasValue && supplierId.Value > 0 ? supplierId.Value : DBNull.Value);
                    insertCmd.Parameters.AddWithValue("@OperatorRole", operatorRole);
                    insertCmd.Parameters.AddWithValue("@QuantityDelta", delta);
                    insertCmd.Parameters.AddWithValue("@UnitPrice", unitPrice);
                    insertCmd.Parameters.AddWithValue("@Comment",
                        string.IsNullOrWhiteSpace(comment) ? DBNull.Value : comment.Trim());

                    operationId = (int)insertCmd.ExecuteScalar()!;
                }

                tx.Commit();
                return operationId;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        public List<StockOperation> GetOperations(
            DateTime? from = null,
            DateTime? to = null,
            string? operationType = null)
        {
            var list = new List<StockOperation>();
            using var conn = DatabaseHelper.GetConnection();

            var sql = @"
                SELECT o.Id, o.OperationType, o.ProductId, p.Sku, p.Name,
                       o.SupplierId, s.Name AS SupplierName,
                       o.OperatorRole, o.QuantityDelta, o.UnitPrice,
                       o.CreatedAt, o.Comment,
                       o.InvoiceId, ISNULL(i.InvoiceNumber, N'') AS InvoiceNumber
                FROM dbo.Operations o
                INNER JOIN dbo.Products p ON p.Id = o.ProductId
                LEFT JOIN dbo.Suppliers s ON s.Id = o.SupplierId
                LEFT JOIN dbo.Invoices i ON i.Id = o.InvoiceId
                WHERE 1 = 1";

            using var cmd = new SqlCommand();
            cmd.Connection = conn;

            if (from.HasValue)
            {
                sql += " AND o.CreatedAt >= @From";
                cmd.Parameters.AddWithValue("@From", from.Value.Date);
            }

            if (to.HasValue)
            {
                sql += " AND o.CreatedAt < @To";
                cmd.Parameters.AddWithValue("@To", to.Value.Date.AddDays(1));
            }

            if (!string.IsNullOrWhiteSpace(operationType) && operationType != "Все")
            {
                sql += " AND o.OperationType = @OperationType";
                cmd.Parameters.AddWithValue("@OperationType", operationType);
            }

            sql += " ORDER BY o.CreatedAt DESC, o.Id DESC;";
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
                    SupplierName = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                    OperatorRole = reader.GetString(7),
                    QuantityDelta = reader.GetInt32(8),
                    UnitPrice = reader.GetDecimal(9),
                    CreatedAt = reader.GetDateTime(10),
                    Comment = reader.IsDBNull(11) ? string.Empty : reader.GetString(11),
                    InvoiceId = reader.IsDBNull(12) ? null : reader.GetInt32(12),
                    InvoiceNumber = reader.GetString(13)
                });
            }
            return list;
        }

        public void CancelOperation(int operationId)
        {
            using var conn = DatabaseHelper.GetConnection();
            using var tx = conn.BeginTransaction();

            try
            {
                const string selectSql = @"
                    SELECT o.ProductId, o.QuantityDelta, p.Name, p.Quantity
                    FROM dbo.Operations o
                    INNER JOIN dbo.Products p WITH (UPDLOCK, ROWLOCK) ON p.Id = o.ProductId
                    WHERE o.Id = @Id;";

                int productId;
                int delta;
                string productName;
                int currentQty;

                using (var selectCmd = new SqlCommand(selectSql, conn, tx))
                {
                    selectCmd.Parameters.AddWithValue("@Id", operationId);
                    using var reader = selectCmd.ExecuteReader();
                    if (!reader.Read())
                        throw new InvalidOperationException("Операция не найдена или уже отменена.");

                    productId = reader.GetInt32(0);
                    delta = reader.GetInt32(1);
                    productName = reader.GetString(2);
                    currentQty = reader.GetInt32(3);
                }

                // Откат операции: вычитаем ранее применённое изменение
                if (currentQty - delta < 0)
                {
                    throw new InvalidOperationException(
                        $"Невозможно сторнировать операцию: остаток товара «{productName}» уйдёт в минус.");
                }

                const string updateSql = @"
                    UPDATE dbo.Products
                    SET Quantity = Quantity - @Delta
                    WHERE Id = @ProductId;";

                using (var updateCmd = new SqlCommand(updateSql, conn, tx))
                {
                    updateCmd.Parameters.AddWithValue("@Delta", delta);
                    updateCmd.Parameters.AddWithValue("@ProductId", productId);
                    updateCmd.ExecuteNonQuery();
                }

                const string deleteSql = "DELETE FROM dbo.Operations WHERE Id = @Id;";
                using (var deleteCmd = new SqlCommand(deleteSql, conn, tx))
                {
                    deleteCmd.Parameters.AddWithValue("@Id", operationId);
                    deleteCmd.ExecuteNonQuery();
                }

                tx.Commit();
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
        public (int AdjustedCount, int SurplusUnits, int ShortageUnits) ApplyInventoryAdjustments(
            List<(int ProductId, int FactQuantity, decimal UnitPrice)> items,
            string operatorRole,
            string baseComment)
        {
            if (items == null || items.Count == 0)
                return (0, 0, 0);

            int adjustedCount = 0;
            int surplusUnits = 0;
            int shortageUnits = 0;

            using var conn = DatabaseHelper.GetConnection();
            using var tx = conn.BeginTransaction();

            try
            {
                const string selectSql = @"
                    SELECT Quantity
                    FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
                    WHERE Id = @ProductId;";

                const string updateSql = @"
                    UPDATE dbo.Products
                    SET Quantity = @FactQty
                    WHERE Id = @ProductId;";

                const string insertOpSql = @"
                    INSERT INTO dbo.Operations
                        (OperationType, ProductId, SupplierId, OperatorRole, QuantityDelta, UnitPrice, Comment)
                    VALUES
                        (@OperationType, @ProductId, NULL, @OperatorRole, @QuantityDelta, @UnitPrice, @Comment);";

                string role = string.IsNullOrWhiteSpace(operatorRole) ? "Администратор" : operatorRole.Trim();

                foreach (var item in items)
                {
                    if (item.FactQuantity < 0)
                        throw new ArgumentException("Фактический остаток не может быть отрицательным.");

                    int currentQty;
                    using (var selCmd = new SqlCommand(selectSql, conn, tx))
                    {
                        selCmd.Parameters.AddWithValue("@ProductId", item.ProductId);
                        object? result = selCmd.ExecuteScalar();
                        if (result == null || result == DBNull.Value)
                            throw new InvalidOperationException($"Товар (ID={item.ProductId}) не найден в базе данных.");
                        currentQty = Convert.ToInt32(result);
                    }

                    int delta = item.FactQuantity - currentQty;
                    if (delta == 0) continue;

                    string opType = delta > 0 ? "Приход" : "Списание";
                    string opComment = delta > 0
                        ? $"{baseComment} (излишек)"
                        : $"{baseComment} (недостача)";

                    using (var updCmd = new SqlCommand(updateSql, conn, tx))
                    {
                        updCmd.Parameters.AddWithValue("@FactQty", item.FactQuantity);
                        updCmd.Parameters.AddWithValue("@ProductId", item.ProductId);
                        updCmd.ExecuteNonQuery();
                    }

                    using (var opCmd = new SqlCommand(insertOpSql, conn, tx))
                    {
                        opCmd.Parameters.AddWithValue("@OperationType", opType);
                        opCmd.Parameters.AddWithValue("@ProductId", item.ProductId);
                        opCmd.Parameters.AddWithValue("@OperatorRole", role);
                        opCmd.Parameters.AddWithValue("@QuantityDelta", delta);
                        opCmd.Parameters.AddWithValue("@UnitPrice", item.UnitPrice);
                        opCmd.Parameters.AddWithValue("@Comment", opComment);
                        opCmd.ExecuteNonQuery();
                    }

                    adjustedCount++;
                    if (delta > 0) surplusUnits += delta;
                    else shortageUnits += Math.Abs(delta);
                }

                tx.Commit();
                return (adjustedCount, surplusUnits, shortageUnits);
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
    }
}