namespace WarehouseModule.Models;

public class User
{
    public int Id { get; set; }
    public string Login { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string PasswordEncrypted { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = "User"; // "SuperAdmin", "Admin", "User"
    public bool IsActive { get; set; } = true;

    public bool IsSuperAdmin => Role == "SuperAdmin";
    public bool IsAdmin => Role is "Admin" or "SuperAdmin";

    public string RoleDisplayName => Role switch
    {
        "SuperAdmin" => "Главный администратор",
        "Admin" => "Администратор",
        _ => "Кладовщик"
    };
}