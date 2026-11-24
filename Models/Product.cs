namespace WarehouseModule.Models;

public class Product
{
    public int Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty; // для отображения через JOIN
    public string Unit { get; set; } = "шт.";
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public int MinQuantity { get; set; }
    public string Location { get; set; } = string.Empty;

    public decimal TotalValue => Price * Quantity;
}