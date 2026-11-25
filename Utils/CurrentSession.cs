using WarehouseModule.Models;

namespace WarehouseModule.Utils;

public static class CurrentSession
{
    public static User? CurrentUser { get; private set; }

    public static bool IsAuthenticated => CurrentUser is not null;

    public static bool IsAdmin => CurrentUser?.IsAdmin ?? false;

    public static bool IsSuperAdmin => CurrentUser?.IsSuperAdmin ?? false;

    public static void Login(User user)
    {
        CurrentUser = user;
    }

    public static void Logout()
    {
        CurrentUser = null;
    }
}