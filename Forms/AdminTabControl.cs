using Microsoft.Data.Sqlite;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms;

public class AdminTabControl : UserControl
{
    private readonly UserRepository _userRepo = new();
    private readonly AuditRepository _auditRepo = new();
    private readonly BackupService _backupService = new();
    private readonly Action _onDatabaseRestored;

    private readonly DataGridView _gridUsers;
    private readonly DataGridView _gridAudit;
    private readonly TextBox _txtAuditLogin;

    public AdminTabControl(Action onDatabaseRestored)
    {
        _onDatabaseRestored = onDatabaseRestored;
        Dock = DockStyle.Fill;

        // ===== ПАНЕЛЬ РЕЗЕРВНОГО КОПИРОВАНИЯ БД =====
        var backupBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(8, 8, 8, 4),
            BackColor = Color.FromArgb(247, 249, 252)
        };

        var lblDb = new Label
        {
            Text = "База данных (SQLite):",
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Margin = new Padding(0, 7, 10, 0)
        };

        var btnBackup = MakeBtn("Создать резервную копию БД", Color.FromArgb(226, 245, 233));
        btnBackup.Click += BtnBackup_Click;

        var btnRestore = MakeBtn("Восстановить БД из копии", Color.FromArgb(255, 245, 224));
        btnRestore.Click += BtnRestore_Click;

        backupBar.Controls.AddRange(new Control[] { lblDb, btnBackup, btnRestore });

        // ===== РАЗДЕЛИТЕЛЬ: ПОЛЬЗОВАТЕЛИ / АУДИТ =====
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 240,
            Padding = new Padding(8)
        };

        // --- ВЕРХ: УПРАВЛЕНИЕ ПОЛЬЗОВАТЕЛЯМИ ---
        var grpUsers = new GroupBox { Text = "Учётные записи пользователей", Dock = DockStyle.Fill, Padding = new Padding(8) };

        var userButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(0, 0, 0, 6) };
        var btnAddUser = MakeBtn("Добавить пользователя", Color.FromArgb(226, 245, 233));
        btnAddUser.Click += BtnAddUser_Click;
        userButtons.Controls.Add(btnAddUser);

        // Смена ролей, смена и просмотр паролей — ТОЛЬКО для главного администратора
        if (CurrentSession.IsSuperAdmin)
        {
            var btnToggleRole = MakeBtn("Сменить роль", SystemColors.Control);
            btnToggleRole.Click += BtnToggleRole_Click;

            var btnResetPwd = MakeBtn("Сбросить пароль", SystemColors.Control);
            btnResetPwd.Click += BtnResetPwd_Click;

            var btnShowPwd = MakeBtn("Показать пароль", Color.FromArgb(230, 240, 255));
            btnShowPwd.Click += BtnShowPwd_Click;

            userButtons.Controls.AddRange(new Control[] { btnToggleRole, btnResetPwd, btnShowPwd });
        }

        var btnToggleActive = MakeBtn("Заблокировать / Разблокировать", Color.FromArgb(255, 245, 224));
        btnToggleActive.Click += BtnToggleActive_Click;

        var btnDeleteUser = MakeBtn("Удалить пользователя", Color.FromArgb(255, 236, 236));
        btnDeleteUser.Click += BtnDeleteUser_Click;

        userButtons.Controls.AddRange(new Control[] { btnToggleActive, btnDeleteUser });

        _gridUsers = CreateGrid();
        _gridUsers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(User.Id), HeaderText = "ID", FillWeight = 30 });
        _gridUsers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(User.Login), HeaderText = "Логин", FillWeight = 80 });
        _gridUsers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(User.FullName), HeaderText = "ФИО", FillWeight = 150 });
        _gridUsers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(User.RoleDisplayName), HeaderText = "Роль", FillWeight = 105 });
        _gridUsers.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(User.IsActive), HeaderText = "Активен", FillWeight = 50 });

        grpUsers.Controls.Add(_gridUsers);
        grpUsers.Controls.Add(userButtons);
        split.Panel1.Controls.Add(grpUsers);

        // --- НИЗ: ЖУРНАЛ АУДИТА ---
        var grpAudit = new GroupBox { Text = "Журнал аудита действий", Dock = DockStyle.Fill, Padding = new Padding(8) };

        var auditFilter = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
        _txtAuditLogin = new TextBox
        {
            PlaceholderText = "Фильтр по логину...",
            Width = 200,
            Margin = new Padding(0, 2, 8, 2)
        };
        _txtAuditLogin.TextChanged += (_, _) => LoadAudit();

        var btnRefreshAudit = MakeBtn("Обновить журнал", SystemColors.Control);
        btnRefreshAudit.Click += (_, _) => LoadAudit();

        auditFilter.Controls.AddRange(new Control[] { _txtAuditLogin, btnRefreshAudit });

        _gridAudit = CreateGrid();
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AuditEntry.Id), HeaderText = "№", FillWeight = 35 });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AuditEntry.CreatedAt), HeaderText = "Дата и время", FillWeight = 95, DefaultCellStyle = new DataGridViewCellStyle { Format = "dd.MM.yyyy HH:mm:ss" } });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AuditEntry.UserLogin), HeaderText = "Пользователь", FillWeight = 80 });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AuditEntry.Action), HeaderText = "Действие", FillWeight = 115 });
        _gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AuditEntry.Details), HeaderText = "Подробности", FillWeight = 200 });

        grpAudit.Controls.Add(_gridAudit);
        grpAudit.Controls.Add(auditFilter);
        split.Panel2.Controls.Add(grpAudit);

        Controls.Add(split);
        Controls.Add(backupBar);

        LoadAll();
    }

    private static Button MakeBtn(string text, Color bg) => new()
    {
        Text = text,
        AutoSize = true,
        MinimumSize = new Size(110, 30),
        Padding = new Padding(8, 0, 8, 0),
        Margin = new Padding(0, 0, 8, 0),
        BackColor = bg,
        UseVisualStyleBackColor = bg == SystemColors.Control
    };

    private static DataGridView CreateGrid() => new()
    {
        Dock = DockStyle.Fill,
        AutoGenerateColumns = false,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        RowHeadersVisible = false,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };

    public void LoadAll()
    {
        _gridUsers.DataSource = null;
        _gridUsers.DataSource = _userRepo.GetAll();
        LoadAudit();
    }

    private void LoadAudit()
    {
        _gridAudit.DataSource = null;
        _gridAudit.DataSource = _auditRepo.GetLogs(_txtAuditLogin.Text);
    }

    /// <summary>
    /// Проверяет иерархию прав: SuperAdmin управляет User и Admin; обычный Admin — только User.
    /// </summary>
    private static bool CanManageTarget(User target, out string reason)
    {
        var current = CurrentSession.CurrentUser;
        if (current is null)
        {
            reason = "Сессия не активна.";
            return false;
        }

        if (target.Id == current.Id)
        {
            reason = "Нельзя выполнить это действие над собственной учётной записью.";
            return false;
        }

        if (target.IsSuperAdmin)
        {
            reason = "Учётная запись главного администратора защищена от изменений.";
            return false;
        }

        if (!current.IsSuperAdmin && target.IsAdmin)
        {
            reason = "Обычный администратор не может управлять учётными записями других администраторов. Обратитесь к главному администратору.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private void BtnAddUser_Click(object? sender, EventArgs e)
    {
        using var dlg = new Form
        {
            Text = "Создание пользователя",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(380, 305),
            Font = new Font("Segoe UI", 9.5F)
        };

        var lblLogin = new Label { Text = "Логин:", Location = new Point(18, 14), AutoSize = true };
        var txtLogin = new TextBox { Location = new Point(18, 36), Size = new Size(344, 26) };
        var lblName = new Label { Text = "ФИО сотрудника:", Location = new Point(18, 70), AutoSize = true };
        var txtName = new TextBox { Location = new Point(18, 92), Size = new Size(344, 26) };
        var lblPwd = new Label { Text = "Пароль (от 4 символов):", Location = new Point(18, 126), AutoSize = true };
        var txtPwd = new TextBox { Location = new Point(18, 148), Size = new Size(344, 26), UseSystemPasswordChar = true };
        var lblRole = new Label { Text = "Роль:", Location = new Point(18, 182), AutoSize = true };
        var cmbRole = new ComboBox { Location = new Point(18, 204), Size = new Size(344, 26), DropDownStyle = ComboBoxStyle.DropDownList };

        cmbRole.Items.Add("User");
        if (CurrentSession.IsSuperAdmin)
            cmbRole.Items.Add("Admin");
        cmbRole.SelectedIndex = 0;

        var btnOk = new Button { Text = "Создать", AutoSize = true, MinimumSize = new Size(105, 30), Location = new Point(150, 254) };
        var btnCancel = new Button { Text = "Отмена", AutoSize = true, MinimumSize = new Size(95, 30), Location = new Point(265, 254), DialogResult = DialogResult.Cancel };

        btnOk.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtLogin.Text) || string.IsNullOrWhiteSpace(txtName.Text) || txtPwd.Text.Length < 4)
            {
                MessageBox.Show("Заполните логин, ФИО и пароль (не менее 4 символов).", "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                string role = cmbRole.SelectedItem?.ToString() ?? "User";
                _userRepo.CreateUser(txtLogin.Text, txtPwd.Text, txtName.Text, role);
                _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Создание пользователя", $"Логин: {txtLogin.Text.Trim()}, роль: {role}");
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                MessageBox.Show("Пользователь с таким логином уже существует.", "Дубликат", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        dlg.Controls.AddRange(new Control[] { lblLogin, txtLogin, lblName, txtName, lblPwd, txtPwd, lblRole, cmbRole, btnOk, btnCancel });
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;

        if (dlg.ShowDialog(this) == DialogResult.OK)
            LoadAll();
    }

    private void BtnToggleRole_Click(object? sender, EventArgs e)
    {
        if (!CurrentSession.IsSuperAdmin)
        {
            MessageBox.Show("Менять роли пользователей может только главный администратор.", "Недостаточно прав", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_gridUsers.CurrentRow?.DataBoundItem is not User target) return;

        if (!CanManageTarget(target, out string reason))
        {
            MessageBox.Show(reason, "Ограничение безопасности", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string newRole = target.Role == "Admin" ? "User" : "Admin";
        string newRoleCaption = newRole == "Admin" ? "Администратор" : "Кладовщик";

        if (MessageBox.Show($"Изменить роль пользователя «{target.Login}» на «{newRoleCaption}»?", "Смена роли", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _userRepo.UpdateRole(target.Id, newRole);
        _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Смена роли", $"Пользователь {target.Login} -> {newRole}");
        LoadAll();
    }

    private void BtnResetPwd_Click(object? sender, EventArgs e)
    {
        if (!CurrentSession.IsSuperAdmin)
        {
            MessageBox.Show("Сбрасывать пароли пользователей может только главный администратор.", "Недостаточно прав", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_gridUsers.CurrentRow?.DataBoundItem is not User target) return;

        if (!CanManageTarget(target, out string reason))
        {
            MessageBox.Show(reason, "Ограничение безопасности", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new Form
        {
            Text = $"Сброс пароля: {target.Login}",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(340, 145),
            Font = new Font("Segoe UI", 9.5F)
        };

        var lbl = new Label { Text = "Новый пароль (от 4 символов):", Location = new Point(18, 16), AutoSize = true };
        var txt = new TextBox { Location = new Point(18, 40), Size = new Size(304, 26), UseSystemPasswordChar = true };
        var btnOk = new Button { Text = "Сохранить", AutoSize = true, MinimumSize = new Size(105, 30), Location = new Point(110, 92) };
        var btnCancel = new Button { Text = "Отмена", AutoSize = true, MinimumSize = new Size(95, 30), Location = new Point(225, 92), DialogResult = DialogResult.Cancel };

        btnOk.Click += (_, _) =>
        {
            if (txt.Text.Length < 4)
            {
                MessageBox.Show("Пароль должен быть не короче 4 символов.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _userRepo.UpdatePassword(target.Id, txt.Text);
            _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Сброс пароля", $"Главный администратор сбросил пароль пользователю {target.Login}");
            dlg.DialogResult = DialogResult.OK;
            dlg.Close();
        };

        dlg.Controls.AddRange(new Control[] { lbl, txt, btnOk, btnCancel });
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;

        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            LoadAll();
            MessageBox.Show($"Пароль для «{target.Login}» обновлён.", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void BtnShowPwd_Click(object? sender, EventArgs e)
    {
        if (!CurrentSession.IsSuperAdmin)
        {
            MessageBox.Show("Просмотр паролей доступен только главному администратору.", "Недостаточно прав", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_gridUsers.CurrentRow?.DataBoundItem is not User target) return;

        try
        {
            string plainPassword = PasswordHasher.Decrypt(target.PasswordEncrypted);
            _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Просмотр пароля", $"Просмотрен пароль пользователя {target.Login}");
            LoadAudit();

            MessageBox.Show(
                $"Логин: {target.Login}\nФИО: {target.FullName}\nРоль: {target.RoleDisplayName}\nПароль: {plainPassword}",
                "Просмотр пароля (только главный администратор)",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось расшифровать пароль:\n{ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BtnToggleActive_Click(object? sender, EventArgs e)
    {
        if (_gridUsers.CurrentRow?.DataBoundItem is not User target) return;

        if (!CanManageTarget(target, out string reason))
        {
            MessageBox.Show(reason, "Ограничение безопасности", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        bool newState = !target.IsActive;
        string actionName = newState ? "Разблокировать" : "Заблокировать";
        if (MessageBox.Show($"{actionName} пользователя «{target.Login}»?", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _userRepo.SetActive(target.Id, newState);
        _auditRepo.Log(CurrentSession.CurrentUser?.Id, newState ? "Разблокировка пользователя" : "Блокировка пользователя", target.Login);
        LoadAll();
    }

    private void BtnDeleteUser_Click(object? sender, EventArgs e)
    {
        if (_gridUsers.CurrentRow?.DataBoundItem is not User target) return;

        if (!CanManageTarget(target, out string reason))
        {
            MessageBox.Show(reason, "Ограничение безопасности", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            $"Удалить учётную запись «{target.Login}» ({target.FullName}) без возможности восстановления?",
            "Подтверждение удаления",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            _userRepo.DeleteUser(target.Id);
            _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Удаление пользователя", $"Удалён пользователь {target.Login} ({target.Role})");
            LoadAll();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show(
                "Нельзя удалить пользователя, за которым числятся проведённые складские операции.\nВы можете заблокировать его учётную запись.",
                "Ограничение целостности",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void BtnBackup_Click(object? sender, EventArgs e)
    {
        using var sfd = new SaveFileDialog
        {
            Title = "Сохранить резервную копию базы данных",
            Filter = "База данных SQLite (*.db)|*.db",
            FileName = $"warehouse_backup_{DateTime.Now:yyyyMMdd_HHmm}.db"
        };

        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            _backupService.CreateBackup(sfd.FileName);
            _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Резервное копирование БД", Path.GetFileName(sfd.FileName));
            LoadAudit();
            MessageBox.Show($"Резервная копия сохранена:\n{sfd.FileName}", "Бэкап создан", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Ошибка создания копии:\n{ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BtnRestore_Click(object? sender, EventArgs e)
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Выберите файл резервной копии БД",
            Filter = "База данных SQLite (*.db)|*.db"
        };

        if (ofd.ShowDialog(this) != DialogResult.OK)
            return;

        var confirm = MessageBox.Show(
            "Текущая база данных будет полностью заменена выбранной копией. Продолжить?",
            "Восстановление БД",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            _backupService.RestoreBackup(ofd.FileName);
            _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Восстановление БД", Path.GetFileName(ofd.FileName));
            LoadAll();
            _onDatabaseRestored();
            MessageBox.Show("База данных успешно восстановлена из резервной копии.", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Ошибка восстановления БД:\n{ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}