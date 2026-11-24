using WarehouseModule.Data;
using WarehouseModule.Forms;
using WarehouseModule.Utils;

namespace WarehouseModule;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        try
        {
            DatabaseHelper.InitializeDatabase();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Ошибка инициализации базы данных:\n{ex.Message}",
                "Критическая ошибка",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        while (true)
        {
            using var loginForm = new LoginForm();
            if (loginForm.ShowDialog() != DialogResult.OK || !CurrentSession.IsAuthenticated)
                break;

            using var mainForm = new MainForm();
            Application.Run(mainForm);

            bool switchUser = mainForm.SwitchUserRequested;
            CurrentSession.Logout();

            if (!switchUser)
                break;
        }
    }
}