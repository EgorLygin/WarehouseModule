namespace WarehouseModule.Models;

public class StockOperation
{
    public int Id { get; set; }
    public string OperationType { get; set; } = string.Empty; // "Приход", "Расход", "Списание"
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string OperatorRole { get; set; } = string.Empty;
    public int QuantityDelta { get; set; }
    public decimal UnitPrice { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Comment { get; set; } = string.Empty;
    public int? InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
}