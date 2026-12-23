namespace WarehouseModule.Models
{
    public class Invoice
    {
        public int Id { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public string InvoiceType { get; set; } = "Приход"; // "Приход" или "Расход"
        public int? SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string Recipient { get; set; } = string.Empty;
        public string OperatorRole { get; set; } = string.Empty;
        public int TotalItems { get; set; }
        public decimal TotalAmount { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Comment { get; set; } = string.Empty;

        public List<InvoiceLine> Lines { get; set; } = new();
    }

    public class InvoiceLine
    {
        public int ProductId { get; set; }
        public string ProductSku { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Unit { get; set; } = "шт.";
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }

        public decimal LineTotal => Quantity * UnitPrice;
    }
}