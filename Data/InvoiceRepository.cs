using Microsoft.Data.SqlClient;
using WarehouseModule.Models;

namespace WarehouseModule.Data
{
    public class InvoiceRepository
    {
        public const int MaxLinesPerInvoice = 1000;

        public Invoice CreateInvoice(
            string invoiceType,
            int? supplierId,
            string? recipient,
            string operatorRole,
            string? comment,
            List<InvoiceLine> lines)
        {
            if (invoiceType is not ("Приход" or "Расход"))
                throw new ArgumentException("Тип накладной должен быть «Приход» или «Расход».");

            if (lines == null || lines.Count == 0)
                throw new ArgumentException("Добавьте хотя бы одну позицию в накладную.");

            if (lines.Count > MaxLinesPerInvoice)
                throw new ArgumentException($"Превышен лимит позиций в одной накладной (максимум {MaxLinesPerInvoice}).");

            foreach (InvoiceLine line in lines)
            {
                if (line.Quantity <= 0)
                    throw new ArgumentException($"Количество для товара «{line.ProductName}» должно быть больше нуля.");
                if (line.UnitPrice < 0)
                    throw new ArgumentException($"Цена для товара «{line.ProductName}» не может быть отрицательной.");
            }

            decimal totalAmount = lines.Sum(l => l.LineTotal);
            string prefix = invoiceType == "Приход" ? "ПН" : "РН";

            using var conn = DatabaseHelper.GetConnection();
            using var tx = conn.BeginTransaction();

            try
            {
                // 1. Создаём шапку накладной с временным уникальным номером
                string tempNumber = $"TMP-{Guid.NewGuid():N}"[..24];
                const string insertHeaderSql = @"
                    INSERT INTO dbo.Invoices
                        (InvoiceNumber, InvoiceType, SupplierId, Recipient, OperatorRole, TotalItems, TotalAmount, Comment)
                    VALUES
                        (@InvoiceNumber, @InvoiceType, @SupplierId, @Recipient, @OperatorRole, @TotalItems, @TotalAmount, @Comment);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int invoiceId;
                using (var headerCmd = new SqlCommand(insertHeaderSql, conn, tx))
                {
                    headerCmd.Parameters.AddWithValue("@InvoiceNumber", tempNumber);
                    headerCmd.Parameters.AddWithValue("@InvoiceType", invoiceType);
                    headerCmd.Parameters.AddWithValue("@SupplierId",
                        supplierId.HasValue && supplierId.Value > 0 ? supplierId.Value : DBNull.Value);
                    headerCmd.Parameters.AddWithValue("@Recipient",
                        string.IsNullOrWhiteSpace(recipient) ? DBNull.Value : recipient.Trim());
                    headerCmd.Parameters.AddWithValue("@OperatorRole",
                        string.IsNullOrWhiteSpace(operatorRole) ? "Кладовщик" : operatorRole.Trim());
                    headerCmd.Parameters.AddWithValue("@TotalItems", lines.Count);
                    headerCmd.Parameters.AddWithValue("@TotalAmount", totalAmount);
                    headerCmd.Parameters.AddWithValue("@Comment",
                        string.IsNullOrWhiteSpace(comment) ? DBNull.Value : comment.Trim());

                    invoiceId = (int)headerCmd.ExecuteScalar()!;
                }

                // 2. Присваиваем читаемый сквозной номер (например, ПН-00001 / РН-00002)
                string finalNumber = $"{prefix}-{invoiceId:D5}";
                using (var numCmd = new SqlCommand(
                    "UPDATE dbo.Invoices SET InvoiceNumber = @Num WHERE Id = @Id;", conn, tx))
                {
                    numCmd.Parameters.AddWithValue("@Num", finalNumber);
                    numCmd.Parameters.AddWithValue("@Id", invoiceId);
                    numCmd.ExecuteNonQuery();
                }

                // 3. Проводим каждую строку: проверяем остаток, обновляем Products, пишем в Operations
                const string selectProductSql = @"
                    SELECT Name, Quantity
                    FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
                    WHERE Id = @ProductId;";

                const string updateProductSql = @"
                    UPDATE dbo.Products
                    SET Quantity = Quantity + @Delta
                    WHERE Id = @ProductId;";

                const string insertOpSql = @"
                    INSERT INTO dbo.Operations
                        (OperationType, ProductId, SupplierId, OperatorRole, QuantityDelta, UnitPrice, Comment, InvoiceId)
                    VALUES
                        (@OperationType, @ProductId, @SupplierId, @OperatorRole, @QuantityDelta, @UnitPrice, @Comment, @InvoiceId);";

                string lineComment = string.IsNullOrWhiteSpace(comment)
                    ? $"Накладная {finalNumber}"
                    : $"Накладная {finalNumber}: {comment.Trim()}";

                if (invoiceType == "Расход" && !string.IsNullOrWhiteSpace(recipient))
                {
                    lineComment = $"Получатель: {recipient.Trim()} | {lineComment}";
                }

                foreach (InvoiceLine line in lines)
                {
                    int delta = invoiceType == "Приход" ? line.Quantity : -line.Quantity;

                    string prodName;
                    int currentQty;
                    using (var selCmd = new SqlCommand(selectProductSql, conn, tx))
                    {
                        selCmd.Parameters.AddWithValue("@ProductId", line.ProductId);
                        using var reader = selCmd.ExecuteReader();
                        if (!reader.Read())
                            throw new InvalidOperationException($"Товар (ID={line.ProductId}) не найден в базе данных.");

                        prodName = reader.GetString(0);
                        currentQty = reader.GetInt32(1);
                    }

                    if (currentQty + delta < 0)
                    {
                        throw new InvalidOperationException(
                            $"Недостаточно товара «{prodName}» на складе.\nДоступно: {currentQty}, запрошено: {line.Quantity}.");
                    }

                    using (var updCmd = new SqlCommand(updateProductSql, conn, tx))
                    {
                        updCmd.Parameters.AddWithValue("@Delta", delta);
                        updCmd.Parameters.AddWithValue("@ProductId", line.ProductId);
                        updCmd.ExecuteNonQuery();
                    }

                    using (var opCmd = new SqlCommand(insertOpSql, conn, tx))
                    {
                        opCmd.Parameters.AddWithValue("@OperationType", invoiceType);
                        opCmd.Parameters.AddWithValue("@ProductId", line.ProductId);
                        opCmd.Parameters.AddWithValue("@SupplierId",
                            supplierId.HasValue && supplierId.Value > 0 ? supplierId.Value : DBNull.Value);
                        opCmd.Parameters.AddWithValue("@OperatorRole",
                            string.IsNullOrWhiteSpace(operatorRole) ? "Кладовщик" : operatorRole.Trim());
                        opCmd.Parameters.AddWithValue("@QuantityDelta", delta);
                        opCmd.Parameters.AddWithValue("@UnitPrice", line.UnitPrice);
                        opCmd.Parameters.AddWithValue("@Comment", lineComment);
                        opCmd.Parameters.AddWithValue("@InvoiceId", invoiceId);
                        opCmd.ExecuteNonQuery();
                    }
                }

                tx.Commit();
                return GetInvoiceById(invoiceId)
                    ?? throw new InvalidOperationException("Накладная создана, но не удалось прочитать её из БД.");
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        public Invoice? GetInvoiceById(int invoiceId)
        {
            using var conn = DatabaseHelper.GetConnection();
            const string headerSql = @"
                SELECT i.Id, i.InvoiceNumber, i.InvoiceType, i.SupplierId,
                       ISNULL(s.Name, N'') AS SupplierName,
                       ISNULL(i.Recipient, N'') AS Recipient,
                       i.OperatorRole, i.TotalItems, i.TotalAmount, i.CreatedAt,
                       ISNULL(i.Comment, N'') AS Comment
                FROM dbo.Invoices i
                LEFT JOIN dbo.Suppliers s ON s.Id = i.SupplierId
                WHERE i.Id = @Id;";

            Invoice? invoice = null;
            using (var cmd = new SqlCommand(headerSql, conn))
            {
                cmd.Parameters.AddWithValue("@Id", invoiceId);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    invoice = new Invoice
                    {
                        Id = r.GetInt32(0),
                        InvoiceNumber = r.GetString(1),
                        InvoiceType = r.GetString(2),
                        SupplierId = r.IsDBNull(3) ? null : r.GetInt32(3),
                        SupplierName = r.GetString(4),
                        Recipient = r.GetString(5),
                        OperatorRole = r.GetString(6),
                        TotalItems = r.GetInt32(7),
                        TotalAmount = r.GetDecimal(8),
                        CreatedAt = r.GetDateTime(9),
                        Comment = r.GetString(10)
                    };
                }
            }

            if (invoice == null) return null;

            const string linesSql = @"
                SELECT o.ProductId, p.Sku, p.Name, p.Unit, ABS(o.QuantityDelta) AS Qty, o.UnitPrice
                FROM dbo.Operations o
                INNER JOIN dbo.Products p ON p.Id = o.ProductId
                WHERE o.InvoiceId = @InvoiceId
                ORDER BY o.Id;";

            using (var lineCmd = new SqlCommand(linesSql, conn))
            {
                lineCmd.Parameters.AddWithValue("@InvoiceId", invoiceId);
                using var r = lineCmd.ExecuteReader();
                while (r.Read())
                {
                    invoice.Lines.Add(new InvoiceLine
                    {
                        ProductId = r.GetInt32(0),
                        ProductSku = r.GetString(1),
                        ProductName = r.GetString(2),
                        Unit = r.GetString(3),
                        Quantity = r.GetInt32(4),
                        UnitPrice = r.GetDecimal(5)
                    });
                }
            }

            return invoice;
        }
    }
}