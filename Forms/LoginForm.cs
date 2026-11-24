using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms;

public class LoginForm : Form
{
    private readonly AuthService _authService = new();

    private readonly TextBox _txtLogin;
    private readonly TextBox _txtPassword;
    private readonly CheckBox _chkShowPassword;
    private readonly Label _lblError;
    private readonly Button _btnLogin;
    private readonly Button _btnCancel;

    public LoginForm()
    {
        Text = "Модуль «Склад» — Авторизация";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(380, 265);
        Font = new Font("Segoe UI", 10F);

        var lblTitle = new Label
        {
            Text = "Вход в программный модуль «Склад»",
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(20, 16),
            Size = new Size(340, 44)
        };

        var lblLogin = new Label
        {
            Text = "Логин:",
            Location = new Point(25, 60),
            AutoSize = true
        };

        _txtLogin = new TextBox
        {
            Location = new Point(25, 84),
            Size = new Size(330, 27)
        };

        var lblPassword = new Label
        {
            Text = "Пароль:",
            Location = new Point(25, 118),
            AutoSize = true
        };

        _txtPassword = new TextBox
        {
            Location = new Point(25, 142),
            Size = new Size(330, 27),
            UseSystemPasswordChar = true
        };

        _chkShowPassword = new CheckBox
        {
            Text = "Показать пароль",
            Location = new Point(25, 174),
            AutoSize = true
        };
        _chkShowPassword.CheckedChanged += (_, _) =>
        {
            _txtPassword.UseSystemPasswordChar = !_chkShowPassword.Checked;
        };

        _lblError = new Label
        {
            Text = string.Empty,
            ForeColor = Color.Firebrick,
            AutoSize = false,
            Location = new Point(25, 198),
            Size = new Size(330, 22)
        };

        _btnLogin = new Button
        {
            Text = "Войти",
            Location = new Point(155, 224),
            Size = new Size(95, 30)
        };
        _btnLogin.Click += BtnLogin_Click;

        _btnCancel = new Button
        {
            Text = "Выход",
            Location = new Point(260, 224),
            Size = new Size(95, 30),
            DialogResult = DialogResult.Cancel
        };

        Controls.AddRange(new Control[]
        {
            lblTitle, lblLogin, _txtLogin, lblPassword, _txtPassword,
            _chkShowPassword, _lblError, _btnLogin, _btnCancel
        });

        AcceptButton = _btnLogin;
        CancelButton = _btnCancel;
    }

    private void BtnLogin_Click(object? sender, EventArgs e)
    {
        _lblError.Text = string.Empty;

        var result = _authService.Login(_txtLogin.Text, _txtPassword.Text);
        if (!result.Success || result.User is null)
        {
            _lblError.Text = result.ErrorMessage;
            _txtPassword.SelectAll();
            _txtPassword.Focus();
            return;
        }

        CurrentSession.Login(result.User);
        DialogResult = DialogResult.OK;
        Close();
    }
}