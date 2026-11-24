namespace WarehouseModule.Models;

public class AuditEntry
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string UserLogin { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}