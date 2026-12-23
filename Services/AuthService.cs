using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Utils;

namespace WarehouseModule.Services
{
    public class AuthService
    {
        private readonly UserRepository _userRepo = new();
        private readonly AuditRepository _auditRepo = new();

        public (bool Success, User? User, string ErrorMessage) Login(string login, string password)
        {
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            {
                _auditRepo.Log("Гость", "Ошибка входа", "Пустой логин или пароль");
                return (false, null, "Введите логин и пароль.");
            }

            User? user = _userRepo.GetByLogin(login);
            if (user == null)
            {
                _auditRepo.Log("Гость", "Ошибка входа", $"Неизвестный логин: {login.Trim()}");
                return (false, null, "Неверный логин или пароль.");
            }

            if (!user.IsActive)
            {
                _auditRepo.Log(user.RoleDisplayName, "Отказ входа", $"Учётная запись «{user.Login}» заблокирована");
                return (false, null, "Учётная запись заблокирована администратором.");
            }

            if (!PasswordHasher.VerifyPassword(password, user.PasswordHash))
            {
                _auditRepo.Log(user.RoleDisplayName, "Ошибка входа", $"Неверный пароль для логина «{user.Login}»");
                return (false, null, "Неверный логин или пароль.");
            }

            CurrentSession.CurrentUser = user;
            _auditRepo.Log(user.RoleDisplayName, "Вход в систему", $"Успешный вход под учётной записью «{user.Login}»");
            return (true, user, string.Empty);
        }

        public void Logout()
        {
            if (CurrentSession.IsAuthenticated && CurrentSession.CurrentUser != null)
            {
                string roleLabel = CurrentSession.CurrentUser.RoleDisplayName;
                string login = CurrentSession.CurrentUser.Login;
                CurrentSession.CurrentUser = null;
                _auditRepo.Log(roleLabel, "Выход из системы", $"Завершение сеанса логина «{login}»");
            }
        }

        public (bool Success, string ErrorMessage) ChangeOwnPassword(User user, string currentPassword, string newPassword)
        {
            User? dbUser = _userRepo.GetById(user.Id);
            if (dbUser == null)
                return (false, "Пользователь не найден.");

            if (!PasswordHasher.VerifyPassword(currentPassword, dbUser.PasswordHash))
                return (false, "Текущий пароль указан неверно.");

            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 4)
                return (false, "Новый пароль должен содержать не менее 4 символов.");

            string newHash = PasswordHasher.HashPassword(newPassword);
            _userRepo.UpdatePasswordHash(dbUser.Id, newHash);

            string actorRole = CurrentSession.CurrentUser?.RoleDisplayName ?? dbUser.RoleDisplayName;
            _auditRepo.Log(actorRole, "Смена пароля", $"Изменён пароль учётной записи «{dbUser.Login}»");
            return (true, string.Empty);
        }
    }
}