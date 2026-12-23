using System.Globalization;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms
{
    public class MainForm : Form
    {
        private readonly CatalogRepository _catalogRepo = new();
        private readonly AuditRepository _auditRepo = new();
        private readonly AuthService _authService = new();

        private readonly Label _lblUserInfo = new();
        private readonly Button _btnChangePassword = new();
        private readonly Button _btnSwitchUser = new();

        private readonly TabControl _tabControl = new();

        // Вкладка «Склад (Остатки)»
        private readonly TextBox _txtSearch = new();
        private readonly ComboBox _cmbCategory = new();
        private readonly CheckBox _chkLowStock = new();
        private readonly Button _btnResetFilters = new();
        private readonly Button _btnRefresh = new();

        private readonly Button _btnIncome = new();
        private readonly Button _btnOutcome = new();
        private readonly Button _btnWriteOff = new();
        private readonly Button _btnInInvoice = new();
        private readonly Button _btnOutInvoice = new();

        private readonly Button _btnAddProduct = new();
        private readonly Button _btnEditProduct = new();
        private readonly Button _btnDeleteProduct = new();

        private readonly DataGridView _productsGrid = new();
        private readonly Label _lblStockSummary = new();

        // Модульные вкладки
        private HistoryTabControl? _historyTab;
        private ReportsTabControl? _reportsTab;
        private InventoryTabControl? _inventoryTab;
        private CatalogsTabControl? _catalogsTab;
        private AdminTabControl? _adminTab;

        private bool _isLoadingFilters;

        public bool SwitchUserRequested { get; private set; }

        private string CurrentActorRole => CurrentSession.CurrentUser?.RoleDisplayName ?? "Пользователь";

        public MainForm()
        {
            var user = CurrentSession.CurrentUser;
            string fullName = user?.FullName ?? "Пользователь";
            string roleName = user?.RoleDisplayName ?? "Кладовщик";

            Text = $"Программный модуль «Склад» — {fullName} ({roleName})";
            Size = new Size(1220, 760);
            MinimumSize = new Size(1020, 640);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);

            BuildUi();
            LoadCategoryFilter();
            LoadProducts();
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 2,
                ColumnCount = 1,
                Padding = new Padding(8)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // ==================== ВЕРХНЯЯ ПАНЕЛЬ ====================
            var headerPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                Padding = new Padding(4, 2, 4, 8)
            };
            headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var user = CurrentSession.CurrentUser;
            _lblUserInfo.Text =
                $"Пользователь: {user?.FullName ?? "—"}  |  Логин: {user?.Login ?? "—"}  |  Роль: {user?.RoleDisplayName ?? "—"}";
            _lblUserInfo.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _lblUserInfo.AutoSize = true;
            _lblUserInfo.Anchor = AnchorStyles.Left;
            _lblUserInfo.Padding = new Padding(0, 5, 10, 0);

            var headerButtons = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0)
            };

            _btnChangePassword.Text = "Сменить пароль";
            _btnChangePassword.AutoSize = true;
            _btnChangePassword.Padding = new Padding(8, 3, 8, 3);
            _btnChangePassword.Visible = CurrentSession.IsSuperAdmin;
            _btnChangePassword.Click += BtnChangePassword_Click;

            _btnSwitchUser.Text = "Сменить пользователя";
            _btnSwitchUser.AutoSize = true;
            _btnSwitchUser.Padding = new Padding(8, 3, 8, 3);
            _btnSwitchUser.Click += BtnSwitchUser_Click;

            headerButtons.Controls.AddRange([_btnChangePassword, _btnSwitchUser]);

            headerPanel.Controls.Add(_lblUserInfo, 0, 0);
            headerPanel.Controls.Add(headerButtons, 1, 0);

            // ==================== ВКЛАДКИ ====================
            _tabControl.Dock = DockStyle.Fill;
            _tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;

            // 1. Вкладка «Склад (Остатки)»
            var stockPage = new TabPage("Склад (Остатки)");
            stockPage.Controls.Add(BuildStockTab());
            _tabControl.TabPages.Add(stockPage);

            // 2. Вкладка «История операций»
            _historyTab = new HistoryTabControl(OnExternalDataChanged);
            var historyPage = new TabPage("История операций");
            historyPage.Controls.Add(_historyTab);
            _tabControl.TabPages.Add(historyPage);

            // 3. Вкладка «Отчёты»
            _reportsTab = new ReportsTabControl();
            var reportsPage = new TabPage("Отчёты");
            reportsPage.Controls.Add(_reportsTab);
            _tabControl.TabPages.Add(reportsPage);
            // 4. Вкладка «Инвентаризация»
            _inventoryTab = new InventoryTabControl(OnExternalDataChanged);
            var inventoryPage = new TabPage("Инвентаризация");
            inventoryPage.Controls.Add(_inventoryTab);
            _tabControl.TabPages.Add(inventoryPage);

            // 4 и 5. Вкладки для администраторов
            if (CurrentSession.IsAdmin)
            {
                _catalogsTab = new CatalogsTabControl(OnCatalogsChanged);
                var catalogsPage = new TabPage("Справочники");
                catalogsPage.Controls.Add(_catalogsTab);
                _tabControl.TabPages.Add(catalogsPage);

                _adminTab = new AdminTabControl(OnExternalDataChanged);
                var adminPage = new TabPage("Администрирование");
                adminPage.Controls.Add(_adminTab);
                _tabControl.TabPages.Add(adminPage);
            }

            root.Controls.Add(headerPanel, 0, 0);
            root.Controls.Add(_tabControl, 0, 1);
            Controls.Add(root);
        }

        private Control BuildStockTab()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 4,
                ColumnCount = 1,
                Padding = new Padding(8)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Панель фильтров
            var filterFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            _txtSearch.Width = 230;
            _txtSearch.PlaceholderText = "Поиск по артикулу, названию, ячейке...";
            _txtSearch.TextChanged += (_, _) => LoadProducts();

            _cmbCategory.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbCategory.Width = 190;
            _cmbCategory.SelectedIndexChanged += (_, _) =>
            {
                if (!_isLoadingFilters) LoadProducts();
            };

            _chkLowStock.Text = "Только заканчивающиеся";
            _chkLowStock.AutoSize = true;
            _chkLowStock.Padding = new Padding(6, 4, 6, 0);
            _chkLowStock.CheckedChanged += (_, _) => LoadProducts();

            _btnResetFilters.Text = "Сбросить фильтры";
            _btnResetFilters.AutoSize = true;
            _btnResetFilters.Padding = new Padding(8, 2, 8, 2);
            _btnResetFilters.Click += (_, _) =>
            {
                _isLoadingFilters = true;
                _txtSearch.Clear();
                if (_cmbCategory.Items.Count > 0) _cmbCategory.SelectedIndex = 0;
                _chkLowStock.Checked = false;
                _isLoadingFilters = false;
                LoadProducts();
            };

            _btnRefresh.Text = "Обновить";
            _btnRefresh.AutoSize = true;
            _btnRefresh.Padding = new Padding(8, 2, 8, 2);
            _btnRefresh.Click += (_, _) => LoadProducts();

            filterFlow.Controls.AddRange(
            [
                _txtSearch,
                _cmbCategory,
                _chkLowStock,
                _btnResetFilters,
                _btnRefresh
            ]);

            // Панель операций, накладных и CRUD
            var actionsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            _btnIncome.Text = "+ Приход";
            _btnIncome.AutoSize = true;
            _btnIncome.Padding = new Padding(8, 3, 8, 3);
            _btnIncome.BackColor = Color.Honeydew;
            _btnIncome.Click += (_, _) => OpenOperationForm("Приход");

            _btnOutcome.Text = "− Расход";
            _btnOutcome.AutoSize = true;
            _btnOutcome.Padding = new Padding(8, 3, 8, 3);
            _btnOutcome.BackColor = Color.AliceBlue;
            _btnOutcome.Click += (_, _) => OpenOperationForm("Расход");

            _btnWriteOff.Text = "Списание";
            _btnWriteOff.AutoSize = true;
            _btnWriteOff.Padding = new Padding(8, 3, 8, 3);
            _btnWriteOff.BackColor = Color.MistyRose;
            _btnWriteOff.Click += (_, _) => OpenOperationForm("Списание");

            _btnInInvoice.Text = "Приходная накладная";
            _btnInInvoice.AutoSize = true;
            _btnInInvoice.Padding = new Padding(8, 3, 8, 3);
            _btnInInvoice.BackColor = Color.FromArgb(230, 245, 233);
            _btnInInvoice.Click += (_, _) => OpenInvoiceForm("Приход");

            _btnOutInvoice.Text = "Расходная накладная";
            _btnOutInvoice.AutoSize = true;
            _btnOutInvoice.Padding = new Padding(8, 3, 8, 3);
            _btnOutInvoice.BackColor = Color.FromArgb(232, 242, 255);
            _btnOutInvoice.Click += (_, _) => OpenInvoiceForm("Расход");

            actionsFlow.Controls.AddRange(
            [
                _btnIncome,
                _btnOutcome,
                _btnWriteOff,
                new Label { Text = "|", AutoSize = true, ForeColor = Color.Gray, Padding = new Padding(4, 5, 4, 0) },
                _btnInInvoice,
                _btnOutInvoice
            ]);

            if (CurrentSession.IsAdmin)
            {
                _btnAddProduct.Text = "Добавить товар";
                _btnAddProduct.AutoSize = true;
                _btnAddProduct.Padding = new Padding(8, 3, 8, 3);
                _btnAddProduct.Click += BtnAddProduct_Click;

                _btnEditProduct.Text = "Редактировать";
                _btnEditProduct.AutoSize = true;
                _btnEditProduct.Padding = new Padding(8, 3, 8, 3);
                _btnEditProduct.Click += BtnEditProduct_Click;

                _btnDeleteProduct.Text = "Удалить товар";
                _btnDeleteProduct.AutoSize = true;
                _btnDeleteProduct.Padding = new Padding(8, 3, 8, 3);
                _btnDeleteProduct.Click += BtnDeleteProduct_Click;

                actionsFlow.Controls.AddRange(
                [
                    new Label { Text = "|", AutoSize = true, ForeColor = Color.Gray, Padding = new Padding(4, 5, 4, 0) },
                    _btnAddProduct,
                    _btnEditProduct,
                    _btnDeleteProduct
                ]);
            }

            // Таблица остатков
            _productsGrid.Dock = DockStyle.Fill;
            _productsGrid.ReadOnly = true;
            _productsGrid.AllowUserToAddRows = false;
            _productsGrid.AllowUserToDeleteRows = false;
            _productsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _productsGrid.MultiSelect = false;
            _productsGrid.AutoGenerateColumns = false;
            _productsGrid.RowHeadersVisible = false;
            _productsGrid.BackgroundColor = SystemColors.Window;
            _productsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _productsGrid.CellDoubleClick += (_, _) =>
            {
                if (CurrentSession.IsAdmin) BtnEditProduct_Click(this, EventArgs.Empty);
            };

            _productsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sku", HeaderText = "Артикул", FillWeight = 85 });
            _productsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Наименование", FillWeight = 220 });
            _productsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Категория", FillWeight = 140 });
            _productsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Quantity", HeaderText = "Остаток", FillWeight = 75 });
            _productsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MinQuantity", HeaderText = "Мин. порог", FillWeight = 80 });
            _productsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Unit", HeaderText = "Ед.", FillWeight = 55 });
            _productsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Price", HeaderText = "Цена, ₽", FillWeight = 95 });
            _productsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Сумма, ₽", FillWeight = 110 });
            _productsGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Location", HeaderText = "Ячейка", FillWeight = 95 });

            // Итоги внизу
            _lblStockSummary.Dock = DockStyle.Fill;
            _lblStockSummary.AutoSize = true;
            _lblStockSummary.Font = new Font(Font, FontStyle.Bold);
            _lblStockSummary.Padding = new Padding(0, 8, 0, 0);

            layout.Controls.Add(filterFlow, 0, 0);
            layout.Controls.Add(actionsFlow, 0, 1);
            layout.Controls.Add(_productsGrid, 0, 2);
            layout.Controls.Add(_lblStockSummary, 0, 3);

            return layout;
        }

        private void LoadCategoryFilter()
        {
            _isLoadingFilters = true;
            try
            {
                int? selectedId = _cmbCategory.SelectedValue as int?;
                var categories = _catalogRepo.GetCategories();
                categories.Insert(0, new Category { Id = 0, Name = "Все категории" });

                _cmbCategory.DataSource = categories;
                _cmbCategory.DisplayMember = "Name";
                _cmbCategory.ValueMember = "Id";

                if (selectedId.HasValue && categories.Any(c => c.Id == selectedId.Value))
                    _cmbCategory.SelectedValue = selectedId.Value;
                else
                    _cmbCategory.SelectedIndex = 0;
            }
            finally
            {
                _isLoadingFilters = false;
            }
        }

        private void LoadProducts()
        {
            int? categoryId = _cmbCategory.SelectedValue is int cid && cid > 0 ? cid : null;
            List<Product> products = _catalogRepo.GetProducts(_txtSearch.Text, categoryId, _chkLowStock.Checked);

            var culture = CultureInfo.GetCultureInfo("ru-RU");
            _productsGrid.Rows.Clear();

            int totalUnits = 0;
            int lowCount = 0;
            decimal totalValue = 0;

            foreach (Product p in products)
            {
                decimal sum = p.Price * p.Quantity;
                totalUnits += p.Quantity;
                totalValue += sum;
                if (p.Quantity <= p.MinQuantity) lowCount++;

                int idx = _productsGrid.Rows.Add(
                    p.Sku,
                    p.Name,
                    p.CategoryName,
                    p.Quantity,
                    p.MinQuantity,
                    p.Unit,
                    p.Price.ToString("N2", culture),
                    sum.ToString("N2", culture),
                    p.Location);

                _productsGrid.Rows[idx].Tag = p;

                if (p.Quantity == 0)
                    _productsGrid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(255, 224, 224);
                else if (p.Quantity <= p.MinQuantity)
                    _productsGrid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(255, 249, 214);
            }

            _lblStockSummary.Text =
                $"Позиций: {products.Count}  |  Всего единиц: {totalUnits}  |  Критических остатков: {lowCount}  |  Общая стоимость: {totalValue.ToString("N2", culture)} ₽";
        }

        private Product? GetSelectedProduct() => _productsGrid.CurrentRow?.Tag as Product;

        private void OpenOperationForm(string operationType)
        {
            using var form = new OperationForm(operationType, GetSelectedProduct());
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                RefreshAllTabs();
            }
        }

        private void OpenInvoiceForm(string invoiceType)
        {
            using var form = new InvoiceForm(invoiceType);
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                RefreshAllTabs();
            }
        }

        private void BtnAddProduct_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsAdmin) return;
            var categories = _catalogRepo.GetCategories();
            using var form = new ProductEditForm(categories, null);
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                RefreshAllTabs();
            }
        }

        private void BtnEditProduct_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsAdmin) return;
            Product? product = GetSelectedProduct();
            if (product == null)
            {
                MessageBox.Show("Выберите товар в таблице для редактирования.", "Редактирование",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var categories = _catalogRepo.GetCategories();
            using var form = new ProductEditForm(categories, product);
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                RefreshAllTabs();
            }
        }

        private void BtnDeleteProduct_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsAdmin) return;
            Product? product = GetSelectedProduct();
            if (product == null)
            {
                MessageBox.Show("Выберите товар в таблице для удаления.", "Удаление",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"Удалить товар «{product.Name}» (артикул {product.Sku})?",
                "Подтверждение удаления",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            try
            {
                _catalogRepo.DeleteProduct(product.Id);
                _auditRepo.Log(CurrentActorRole, "Удаление товара",
                    $"Удалён товар «{product.Name}» ({product.Sku})");
                RefreshAllTabs();
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Удаление невозможно", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка удаления", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnChangePassword_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsSuperAdmin) return;
            using var form = new ChangePasswordForm();
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                _adminTab?.LoadAll();
            }
        }

        private void BtnSwitchUser_Click(object? sender, EventArgs e)
        {
            _authService.Logout();
            SwitchUserRequested = true;
            DialogResult = DialogResult.Retry;
            Close();
        }

        private void TabControl_SelectedIndexChanged(object? sender, EventArgs e)
        {
            TabPage? page = _tabControl.SelectedTab;
            if (page == null) return;

            if (page.Text.StartsWith("Склад")) LoadProducts();
            else if (page.Controls.Contains(_historyTab)) _historyTab?.LoadOperations();
            else if (page.Controls.Contains(_reportsTab)) _reportsTab?.RefreshReport();
            else if (page.Controls.Contains(_inventoryTab)) _inventoryTab?.ReloadFromDatabase(resetCounts: false);
            else if (page.Controls.Contains(_adminTab)) _adminTab?.LoadAll();
        }

        private void OnCatalogsChanged()
        {
            LoadCategoryFilter();
            LoadProducts();
            _reportsTab?.RefreshReport();
            _adminTab?.LoadAll();
        }

        private void OnExternalDataChanged()
        {
            LoadCategoryFilter();
            LoadProducts();
            _historyTab?.LoadOperations();
            _reportsTab?.RefreshReport();
            _adminTab?.LoadAll();
        }

        private void RefreshAllTabs()
        {
            LoadProducts();
            _historyTab?.LoadOperations();
            _reportsTab?.RefreshReport();
            _adminTab?.LoadAll();
        }
    }
}