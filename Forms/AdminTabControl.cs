using System.Globalization;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms
{
    public class AdminTabControl : UserControl

    {
        private readonly Action? _onDataChanged;

        public AdminTabControl(Action? onDataChanged) : this()
        {
            _onDataChanged = onDataChanged;
        }

        public void LoadAll() => RefreshAll();
        private readonly UserRepository _userRepo = new();
        private readonly AuditRepository _auditRepo = new();

        private readonly Button _btnBackup = new();
        private readonly Button _btnRestore = new();

        private readonly TextBox _txtNewLogin = new();
        private readonly TextBox _txtNewFullName = new();
        private readonly TextBox _txtNewPassword = new();
        private readonly ComboBox _cmbNewRole = new();
        private readonly Button _btnAddUser = new();

        private readonly DataGridView _usersGrid = new();
        private readonly Button _btnChangeRole = new();
        private readonly Button _btnResetPassword = new();
        private readonly Button _btnToggleActive = new();
        private readonly Button _btnDeleteUser = new();

        private readonly TextBox _txtAuditFilter = new();
        private readonly Button _btnRefreshAudit = new();
        private readonly DataGridView _auditGrid = new();

        public AdminTabControl()
        {
            Dock = DockStyle.Fill;
            BuildUi();
            RefreshAll();
        }

        private string CurrentActorRole => CurrentSession.CurrentUser?.RoleDisplayName ?? "Администратор";

        private void BuildUi()
        {
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 3,
                ColumnCount = 1,
                Padding = new Padding(10)
            };
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));

            // 1. Резервное копирование БД (MS SQL Server 2025 Express)
            var grpBackup = new GroupBox
            {
                Text = "База данных (MS SQL Server):",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(8)
            };
            var backupFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true
            };
            _btnBackup.Text = "Создать резервную копию БД";
            _btnBackup.AutoSize = true;
            _btnBackup.Padding = new Padding(8, 3, 8, 3);
            _btnBackup.Click += BtnBackup_Click;

            _btnRestore.Text = "Восстановить БД из копии";
            _btnRestore.AutoSize = true;
            _btnRestore.Padding = new Padding(8, 3, 8, 3);
            _btnRestore.Click += BtnRestore_Click;

            backupFlow.Controls.AddRange([_btnBackup, _btnRestore]);
            grpBackup.Controls.Add(backupFlow);

            // 2. Учётные записи пользователей
            var grpUsers = new GroupBox
            {
                Text = "Учётные записи пользователей",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            var usersLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 3,
                ColumnCount = 1
            };
            usersLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            usersLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            usersLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var addUserFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 6)
            };
            _txtNewLogin.PlaceholderText = "Логин";
            _txtNewLogin.Width = 115;

            _txtNewFullName.PlaceholderText = "ФИО сотрудника";
            _txtNewFullName.Width = 190;

            _txtNewPassword.PlaceholderText = "Пароль";
            _txtNewPassword.PasswordChar = '●';
            _txtNewPassword.Width = 120;

            _cmbNewRole.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbNewRole.Width = 175;
            _cmbNewRole.Items.AddRange(["Кладовщик", "Администратор"]);
            _cmbNewRole.SelectedIndex = 0;

            _btnAddUser.Text = "Добавить пользователя";
            _btnAddUser.AutoSize = true;
            _btnAddUser.Padding = new Padding(8, 2, 8, 2);
            _btnAddUser.BackColor = Color.Honeydew;
            _btnAddUser.Click += BtnAddUser_Click;

            addUserFlow.Controls.AddRange(
            [
                _txtNewLogin,
                _txtNewFullName,
                _txtNewPassword,
                _cmbNewRole,
                _btnAddUser
            ]);

            var userActionsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            _btnChangeRole.Text = "Сменить роль";
            _btnChangeRole.AutoSize = true;
            _btnChangeRole.Padding = new Padding(8, 2, 8, 2);
            _btnChangeRole.Click += BtnChangeRole_Click;

            _btnResetPassword.Text = "Сбросить пароль";
            _btnResetPassword.AutoSize = true;
            _btnResetPassword.Padding = new Padding(8, 2, 8, 2);
            _btnResetPassword.Click += BtnResetPassword_Click;

            _btnToggleActive.Text = "Заблокировать / Разблокировать";
            _btnToggleActive.AutoSize = true;
            _btnToggleActive.Padding = new Padding(8, 2, 8, 2);
            _btnToggleActive.Click += BtnToggleActive_Click;

            _btnDeleteUser.Text = "Удалить пользователя";
            _btnDeleteUser.AutoSize = true;
            _btnDeleteUser.Padding = new Padding(8, 2, 8, 2);
            _btnDeleteUser.BackColor = Color.MistyRose;
            _btnDeleteUser.Click += BtnDeleteUser_Click;

            userActionsFlow.Controls.AddRange(
            [
                _btnChangeRole,
                _btnResetPassword,
                _btnToggleActive,
                _btnDeleteUser
            ]);

            _usersGrid.Dock = DockStyle.Fill;
            _usersGrid.ReadOnly = true;
            _usersGrid.AllowUserToAddRows = false;
            _usersGrid.AllowUserToDeleteRows = false;
            _usersGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _usersGrid.MultiSelect = false;
            _usersGrid.AutoGenerateColumns = false;
            _usersGrid.RowHeadersVisible = false;
            _usersGrid.BackgroundColor = SystemColors.Window;
            _usersGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            _usersGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", FillWeight = 50 });
            _usersGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Login", HeaderText = "Логин", FillWeight = 120 });
            _usersGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "FullName", HeaderText = "ФИО", FillWeight = 220 });
            _usersGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Role", HeaderText = "Роль", FillWeight = 170 });
            _usersGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "IsActive", HeaderText = "Активен", FillWeight = 80 });

            usersLayout.Controls.Add(addUserFlow, 0, 0);
            usersLayout.Controls.Add(userActionsFlow, 0, 1);
            usersLayout.Controls.Add(_usersGrid, 0, 2);
            grpUsers.Controls.Add(usersLayout);

            // 3. Журнал аудита действий
            var grpAudit = new GroupBox
            {
                Text = "Журнал аудита действий",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            var auditLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 2,
                ColumnCount = 1
            };
            auditLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            auditLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var auditFilterFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 6)
            };
            _txtAuditFilter.PlaceholderText = "Фильтр по роли...";
            _txtAuditFilter.Width = 180;
            _txtAuditFilter.TextChanged += (_, _) => LoadAudit();

            _btnRefreshAudit.Text = "Обновить журнал";
            _btnRefreshAudit.AutoSize = true;
            _btnRefreshAudit.Padding = new Padding(8, 2, 8, 2);
            _btnRefreshAudit.Click += (_, _) => LoadAudit();

            auditFilterFlow.Controls.AddRange([_txtAuditFilter, _btnRefreshAudit]);

            _auditGrid.Dock = DockStyle.Fill;
            _auditGrid.ReadOnly = true;
            _auditGrid.AllowUserToAddRows = false;
            _auditGrid.AllowUserToDeleteRows = false;
            _auditGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _auditGrid.MultiSelect = false;
            _auditGrid.AutoGenerateColumns = false;
            _auditGrid.RowHeadersVisible = false;
            _auditGrid.BackgroundColor = SystemColors.Window;
            _auditGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "№", FillWeight = 55 });
            _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CreatedAt", HeaderText = "Дата и время", FillWeight = 145 });
            _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ActorRole", HeaderText = "Роль", FillWeight = 160 });
            _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Action", HeaderText = "Действие", FillWeight = 170 });
            _auditGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Details", HeaderText = "Подробности", FillWeight = 310 });

            auditLayout.Controls.Add(auditFilterFlow, 0, 0);
            auditLayout.Controls.Add(_auditGrid, 0, 1);
            grpAudit.Controls.Add(auditLayout);

            mainLayout.Controls.Add(grpBackup, 0, 0);
            mainLayout.Controls.Add(grpUsers, 0, 1);
            mainLayout.Controls.Add(grpAudit, 0, 2);
            Controls.Add(mainLayout);
        }

        public void RefreshAll()
        {
            ApplyRolePermissions();
            LoadUsers();
            LoadAudit();
        }

        private void ApplyRolePermissions()
        {
            bool isSuperAdmin = CurrentSession.IsSuperAdmin;
            bool isAdmin = CurrentSession.IsAdmin;

            _btnBackup.Enabled = isAdmin;
            _btnRestore.Enabled = isAdmin;
            _btnAddUser.Enabled = isAdmin;

            _btnChangeRole.Visible = isSuperAdmin;
            _btnResetPassword.Visible = isSuperAdmin;
            _btnDeleteUser.Visible = isSuperAdmin;
            _btnToggleActive.Enabled = isAdmin;
        }

        private void LoadUsers()
        {
            _usersGrid.Rows.Clear();
            foreach (User u in _userRepo.GetAll())
            {
                int idx = _usersGrid.Rows.Add(u.Id, u.Login, u.FullName, u.RoleDisplayName, u.IsActive);
                _usersGrid.Rows[idx].Tag = u;
            }
        }

        private void LoadAudit()
        {
            _auditGrid.Rows.Clear();
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            foreach (AuditEntry entry in _auditRepo.GetEntries(_txtAuditFilter.Text))
            {
                _auditGrid.Rows.Add(
                    entry.Id,
                    entry.CreatedAt.ToString("dd.MM.yyyy HH:mm:ss", culture),
                    entry.ActorRole,
                    entry.Action,
                    entry.Details
                );
            }
        }

        private void BtnAddUser_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsAdmin) return;

            string login = _txtNewLogin.Text.Trim();
            string fullName = _txtNewFullName.Text.Trim();
            string password = _txtNewPassword.Text;
            string roleDisplay = _cmbNewRole.SelectedItem?.ToString() ?? "Кладовщик";

            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Заполните логин, ФИО и пароль пользователя.", "Проверка данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (password.Length < 4)
            {
                MessageBox.Show("Пароль должен содержать не менее 4 символов.", "Проверка данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string roleCode = roleDisplay == "Администратор" ? "Admin" : "User";
            if (roleCode == "Admin" && !CurrentSession.IsSuperAdmin)
            {
                MessageBox.Show("Создавать учётные записи администраторов может только главный администратор.",
                    "Доступ ограничен", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var user = new User
                {
                    Login = login,
                    FullName = fullName,
                    PasswordHash = PasswordHasher.HashPassword(password),
                    Role = roleCode,
                    IsActive = true
                };

                _userRepo.Add(user);
                _auditRepo.Log(CurrentActorRole, "Создание пользователя",
                    $"Создана учётная запись «{login}» с ролью «{roleDisplay}»");

                _txtNewLogin.Clear();
                _txtNewFullName.Clear();
                _txtNewPassword.Clear();
                LoadUsers();
                LoadAudit();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка создания пользователя", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnChangeRole_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsSuperAdmin) return;
            if (_usersGrid.CurrentRow?.Tag is not User target) return;

            if (target.Role == "SuperAdmin")
            {
                MessageBox.Show("Роль главного администратора изменить нельзя.", "Ограничение",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string newRole = target.Role == "Admin" ? "User" : "Admin";
            string newRoleDisplay = newRole == "Admin" ? "Администратор" : "Кладовщик";

            _userRepo.UpdateRole(target.Id, newRole);
            _auditRepo.Log(CurrentActorRole, "Смена роли",
                $"Пользователю «{target.Login}» назначена роль «{newRoleDisplay}»");

            LoadUsers();
            LoadAudit();
        }

        private void BtnResetPassword_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsSuperAdmin) return;
            if (_usersGrid.CurrentRow?.Tag is not User target) return;

            string defaultPass = $"{target.Login}123";
            var confirm = MessageBox.Show(
                $"Сбросить пароль пользователя «{target.Login}» на значение по умолчанию «{defaultPass}»?\n" +
                "В базе данных будет сохранён новый хэш SHA-256.",
                "Сброс пароля",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            _userRepo.UpdatePasswordHash(target.Id, PasswordHasher.HashPassword(defaultPass));
            _auditRepo.Log(CurrentActorRole, "Сброс пароля",
                $"Выполнен сброс пароля пользователя «{target.Login}» (обновлён хэш SHA-256)");

            LoadAudit();
            MessageBox.Show($"Пароль для «{target.Login}» сброшен на «{defaultPass}».", "Готово",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void BtnToggleActive_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsAdmin) return;
            if (_usersGrid.CurrentRow?.Tag is not User target) return;

            if (target.Role == "SuperAdmin")
            {
                MessageBox.Show("Нельзя заблокировать учётную запись главного администратора.", "Ограничение",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (target.Role == "Admin" && !CurrentSession.IsSuperAdmin)
            {
                MessageBox.Show("Блокировать администраторов может только главный администратор.", "Доступ ограничен",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool nextState = !target.IsActive;
            _userRepo.SetActive(target.Id, nextState);
            _auditRepo.Log(CurrentActorRole, nextState ? "Разблокировка пользователя" : "Блокировка пользователя",
                $"Учётная запись «{target.Login}» {(nextState ? "активирована" : "заблокирована")}");

            LoadUsers();
            LoadAudit();
        }

        private void BtnDeleteUser_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsSuperAdmin) return;
            if (_usersGrid.CurrentRow?.Tag is not User target) return;

            if (target.Role == "SuperAdmin" || target.Id == CurrentSession.CurrentUser?.Id)
            {
                MessageBox.Show("Удаление главного администратора или текущей активной учётной записи запрещено.",
                    "Ограничение", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Удалить учётную запись пользователя «{target.Login}» ({target.FullName})?",
                "Подтверждение удаления",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            _userRepo.Delete(target.Id);
            _auditRepo.Log(CurrentActorRole, "Удаление пользователя",
                $"Удалена учётная запись «{target.Login}» ({target.FullName})");

            LoadUsers();
            LoadAudit();
        }

        private void BtnBackup_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsAdmin) return;

            using var dlg = new SaveFileDialog
            {
                Filter = "Резервная копия SQL Server (*.bak)|*.bak",
                FileName = $"WarehouseDB_{DateTime.Now:yyyyMMdd_HHmm}.bak",
                InitialDirectory = @"C:\WarehouseBackups"
            };

            if (dlg.ShowDialog() != DialogResult.OK) return;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dlg.FileName)!);
                BackupService.CreateBackup(dlg.FileName);
                _auditRepo.Log(CurrentActorRole, "Резервное копирование БД",
                    $"Создана резервная копия: {dlg.FileName}");
                LoadAudit();
                MessageBox.Show($"Резервная копия успешно сохранена:\n{dlg.FileName}", "Готово",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка резервного копирования", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnRestore_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsAdmin) return;

            using var dlg = new OpenFileDialog
            {
                Filter = "Резервная копия SQL Server (*.bak)|*.bak",
                InitialDirectory = @"C:\WarehouseBackups"
            };

            if (dlg.ShowDialog() != DialogResult.OK) return;

            var confirm = MessageBox.Show(
                "Восстановление перезапишет текущие данные базы WarehouseDB.\nПродолжить?",
                "Подтверждение восстановления",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            try
            {
                BackupService.RestoreBackup(dlg.FileName);
                _auditRepo.Log(CurrentActorRole, "Восстановление БД",
                    $"База данных восстановлена из файла: {dlg.FileName}");
                LoadUsers();
                LoadAudit();
                _onDataChanged?.Invoke();
                MessageBox.Show("База данных успешно восстановлена.", "Готово",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка восстановления БД", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}