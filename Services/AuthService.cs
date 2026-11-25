using WarehouseModule.Data;
using WarehouseModule.Models;

namespace WarehouseModule.Services;

public class AuthService
{
    private readonly UserRepository _userRepo = new();
    private readonly AuditRepository _auditRepo = new();

    public (bool Success, User? User, string ErrorMessage) Login(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            return (false, null, "Введите логин и пароль.");

        var user = _userRepo.GetByLogin(login);
        if (user is null)
            return (false, null, "Неверный логин или пароль.");

        if (!user.IsActive)
        {
            _auditRepo.Log(user.Id, "Отказ входа", "Попытка входа в заблокированную учётную запись");
            return (false, null, "Учётная запись заблокирована администратором.");
        }

        if (!PasswordHasher.Verify(password, user.PasswordHash))
        {
            _auditRepo.Log(user.Id, "Отказ входа", "Введён неверный пароль");
            return (false, null, "Неверный логин или пароль.");
        }

        _auditRepo.Log(user.Id, "Вход в систему", $"Роль: {user.Role}");
        return (true, user, string.Empty);
    }

    public (bool Success, string ErrorMessage) ChangeOwnPassword(User user, string oldPassword, string newPassword)
    {
        if (!user.IsSuperAdmin)
            return (false, "Смена пароля разрешена только главному администратору.");

        if (!PasswordHasher.Verify(oldPassword, user.PasswordHash))
            return (false, "Текущий пароль введён неверно.");

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 4)
            return (false, "Новый пароль должен содержать не менее 4 символов.");

        _userRepo.UpdatePassword(user.Id, newPassword);
        user.PasswordHash = PasswordHasher.ComputeSha256(newPassword);
        user.PasswordEncrypted = PasswordHasher.Encrypt(newPassword);
        _auditRepo.Log(user.Id, "Смена пароля", "Главный администратор изменил свой пароль");
        return (true, string.Empty);
    }
}