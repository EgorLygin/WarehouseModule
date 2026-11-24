namespace WarehouseModule.Models;

public class User
{
    public int Id { get; set; }
    public string Login { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = "User"; // "Admin" или "User"
    public bool IsActive { get; set; } = true;

    public bool IsAdmin => Role == "Admin";
}