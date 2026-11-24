using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms;

public class ChangePasswordForm : Form
{
    private readonly AuthService _authService = new();

    private readonly TextBox _txtOldPassword;
    private readonly TextBox _txtNewPassword;
    private readonly TextBox _txtConfirmPassword;
    private readonly Label _lblError;

    public ChangePasswordForm()
    {
        Text = "Смена пароля";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(360, 275);
        Font = new Font("Segoe UI", 10F);

        var lblOld = new Label { Text = "Текущий пароль:", Location = new Point(20, 18), AutoSize = true };
        _txtOldPassword = new TextBox { Location = new Point(20, 42), Size = new Size(320, 27), UseSystemPasswordChar = true };

        var lblNew = new Label { Text = "Новый пароль (от 4 символов):", Location = new Point(20, 76), AutoSize = true };
        _txtNewPassword = new TextBox { Location = new Point(20, 100), Size = new Size(320, 27), UseSystemPasswordChar = true };

        var lblConfirm = new Label { Text = "Подтвердите новый пароль:", Location = new Point(20, 134), AutoSize = true };
        _txtConfirmPassword = new TextBox { Location = new Point(20, 158), Size = new Size(320, 27), UseSystemPasswordChar = true };

        _lblError = new Label
        {
            Text = string.Empty,
            ForeColor = Color.Firebrick,
            AutoSize = false,
            Location = new Point(20, 192),
            Size = new Size(320, 32)
        };

        var btnSave = new Button { Text = "Сохранить", Location = new Point(125, 232), Size = new Size(110, 30) };
        btnSave.Click += BtnSave_Click;

        var btnCancel = new Button { Text = "Отмена", Location = new Point(245, 232), Size = new Size(95, 30), DialogResult = DialogResult.Cancel };

        Controls.AddRange(new Control[]
        {
            lblOld, _txtOldPassword, lblNew, _txtNewPassword,
            lblConfirm, _txtConfirmPassword, _lblError, btnSave, btnCancel
        });

        AcceptButton = btnSave;
        CancelButton = btnCancel;
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        _lblError.Text = string.Empty;

        if (CurrentSession.CurrentUser is null)
        {
            _lblError.Text = "Сессия не найдена.";
            return;
        }

        if (_txtNewPassword.Text != _txtConfirmPassword.Text)
        {
            _lblError.Text = "Новые пароли не совпадают.";
            return;
        }

        var result = _authService.ChangeOwnPassword(
            CurrentSession.CurrentUser,
            _txtOldPassword.Text,
            _txtNewPassword.Text);

        if (!result.Success)
        {
            _lblError.Text = result.ErrorMessage;
            return;
        }

        MessageBox.Show("Пароль успешно изменён.", "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
        DialogResult = DialogResult.OK;
        Close();
    }
}