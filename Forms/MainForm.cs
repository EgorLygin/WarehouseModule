using Microsoft.Data.Sqlite;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms;

public class MainForm : Form
{
    private readonly CatalogRepository _catalogRepo = new();
    private readonly AuditRepository _auditRepo = new();

    private readonly TabControl _tabs;
    private readonly TextBox _txtSearch;
    private readonly ComboBox _cmbCategoryFilter;
    private readonly CheckBox _chkLowStock;
    private readonly DataGridView _gridProducts;
    private readonly Label _lblSummary;

    private readonly HistoryTabControl _historyTab;
    private readonly ReportsTabControl _reportsTab;
    private readonly CatalogsTabControl? _catalogsTab;
    private readonly AdminTabControl? _adminTab;

    public bool SwitchUserRequested { get; private set; }

    public MainForm()
    {
        var user = CurrentSession.CurrentUser
            ?? throw new InvalidOperationException("Пользователь не авторизован.");

        string roleCaption = user.RoleDisplayName;

        Text = $"Программный модуль «Склад» — {user.FullName} ({roleCaption})";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1020, 640);
        Size = new Size(1200, 740);
        Font = new Font("Segoe UI", 9.5F);

        // ===== ВЕРХНЯЯ ПАНЕЛЬ СТАТУСА =====
        var topBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.FromArgb(242, 245, 249),
            Padding = new Padding(12, 6, 12, 6)
        };
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblUser = new Label
        {
            Text = $"Пользователь: {user.FullName}  |  Логин: {user.Login}  |  Роль: {roleCaption}",
            AutoSize = true,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 0, 0)
        };

        var topButtons = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0)
        };

        // Смена собственного пароля — ТОЛЬКО для главного администратора
        if (user.IsSuperAdmin)
        {
            var btnChangePassword = new Button
            {
                Text = "Сменить пароль",
                AutoSize = true,
                MinimumSize = new Size(130, 32),
                Padding = new Padding(6, 0, 6, 0),
                Margin = new Padding(0, 0, 8, 0)
            };
            btnChangePassword.Click += (_, _) =>
            {
                using var dlg = new ChangePasswordForm();
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    _adminTab?.LoadAll();
            };
            topButtons.Controls.Add(btnChangePassword);
        }

        var btnSwitchUser = new Button
        {
            Text = "Сменить пользователя",
            AutoSize = true,
            MinimumSize = new Size(165, 32),
            Padding = new Padding(6, 0, 6, 0),
            Margin = new Padding(0)
        };
        btnSwitchUser.Click += (_, _) =>
        {
            _auditRepo.Log(user.Id, "Выход из системы", "Переключение пользователя");
            SwitchUserRequested = true;
            Close();
        };

        topButtons.Controls.Add(btnSwitchUser);
        topBar.Controls.Add(lblUser, 0, 0);
        topBar.Controls.Add(topButtons, 1, 0);

        // ===== ВКЛАДКИ =====
        _tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(12, 6)
        };

        var tabStock = new TabPage("Склад (Остатки)");
        var tabHistory = new TabPage("История операций");
        var tabReports = new TabPage("Отчёты");

        // Фильтры на вкладке «Склад»
        var filterPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(8, 8, 8, 4)
        };

        _txtSearch = new TextBox
        {
            PlaceholderText = "Поиск по артикулу, названию, ячейке...",
            Width = 280,
            Margin = new Padding(0, 3, 10, 3)
        };
        _txtSearch.TextChanged += (_, _) => LoadProducts();

        _cmbCategoryFilter = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 210,
            Margin = new Padding(0, 3, 10, 3)
        };
        _cmbCategoryFilter.SelectedIndexChanged += (_, _) => LoadProducts();

        _chkLowStock = new CheckBox
        {
            Text = "Только заканчивающиеся",
            AutoSize = true,
            Margin = new Padding(0, 6, 12, 3)
        };
        _chkLowStock.CheckedChanged += (_, _) => LoadProducts();

        var btnResetFilters = new Button
        {
            Text = "Сбросить фильтры",
            AutoSize = true,
            MinimumSize = new Size(125, 28),
            Margin = new Padding(0, 1, 6, 1)
        };
        btnResetFilters.Click += (_, _) =>
        {
            _txtSearch.Clear();
            if (_cmbCategoryFilter.Items.Count > 0)
                _cmbCategoryFilter.SelectedIndex = 0;
            _chkLowStock.Checked = false;
            LoadProducts();
        };

        var btnRefresh = new Button
        {
            Text = "Обновить",
            AutoSize = true,
            MinimumSize = new Size(90, 28),
            Margin = new Padding(0, 1, 0, 1)
        };
        btnRefresh.Click += (_, _) =>
        {
            LoadCategoryFilter();
            LoadProducts();
        };

        filterPanel.Controls.AddRange(new Control[]
        {
            _txtSearch, _cmbCategoryFilter, _chkLowStock, btnResetFilters, btnRefresh
        });

        // Панель действий на вкладке «Склад»
        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(8, 4, 8, 8)
        };

        var btnIncoming = CreateActionButton("+ Приход", Color.FromArgb(226, 245, 233));
        btnIncoming.Click += (_, _) => OpenOperationDialog("Приход");

        var btnOutgoing = CreateActionButton("− Расход", Color.FromArgb(230, 240, 255));
        btnOutgoing.Click += (_, _) => OpenOperationDialog("Расход");

        var btnWriteOff = CreateActionButton("Списание", Color.FromArgb(255, 236, 236));
        btnWriteOff.Click += (_, _) => OpenOperationDialog("Списание");

        actionPanel.Controls.AddRange(new Control[] { btnIncoming, btnOutgoing, btnWriteOff });

        // Кнопки управления номенклатурой — ТОЛЬКО для администраторов
        if (user.IsAdmin)
        {
            var sep = new Label { Text = "|", AutoSize = true, Margin = new Padding(8, 7, 8, 0), ForeColor = Color.Gray };

            var btnAddProduct = CreateActionButton("Добавить товар", SystemColors.Control);
            btnAddProduct.Click += (_, _) => OpenProductDialog(null);

            var btnEditProduct = CreateActionButton("Редактировать", SystemColors.Control);
            btnEditProduct.Click += (_, _) =>
            {
                if (_gridProducts.CurrentRow?.DataBoundItem is Product p)
                    OpenProductDialog(p);
                else
                    MessageBox.Show("Выберите товар для редактирования.", "Нет выбора", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            var btnDeleteProduct = CreateActionButton("Удалить товар", SystemColors.Control);
            btnDeleteProduct.Click += (_, _) => DeleteSelectedProduct();

            actionPanel.Controls.AddRange(new Control[] { sep, btnAddProduct, btnEditProduct, btnDeleteProduct });
        }

        // Таблица остатков
        _gridProducts = new DataGridView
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
        ConfigureProductsGridColumns();
        _gridProducts.DataBindingComplete += (_, _) => ApplyLowStockHighlighting();

        // Нижняя строка сводки
        var summaryPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 32,
            BackColor = Color.FromArgb(245, 245, 245),
            Padding = new Padding(10, 6, 10, 6)
        };

        _lblSummary = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
        };
        summaryPanel.Controls.Add(_lblSummary);

        tabStock.Controls.Add(_gridProducts);
        tabStock.Controls.Add(actionPanel);
        tabStock.Controls.Add(filterPanel);
        tabStock.Controls.Add(summaryPanel);

        // Вкладки «Отчёты» и «История операций»
        _reportsTab = new ReportsTabControl();
        tabReports.Controls.Add(_reportsTab);

        _historyTab = new HistoryTabControl(() =>
        {
            LoadProducts();
            _reportsTab.GenerateReport();
        });
        tabHistory.Controls.Add(_historyTab);

        _tabs.TabPages.Add(tabStock);
        _tabs.TabPages.Add(tabHistory);
        _tabs.TabPages.Add(tabReports);

        // Вкладки администратора
        TabPage? tabCatalogs = null;
        TabPage? tabAdmin = null;

        if (user.IsAdmin)
        {
            tabCatalogs = new TabPage("Справочники");
            _catalogsTab = new CatalogsTabControl(() =>
            {
                LoadCategoryFilter();
                LoadProducts();
            });
            tabCatalogs.Controls.Add(_catalogsTab);

            tabAdmin = new TabPage("Администрирование");
            _adminTab = new AdminTabControl(() =>
            {
                LoadCategoryFilter();
                LoadProducts();
                _historyTab.LoadOperations();
                _reportsTab.GenerateReport();
                _catalogsTab.LoadAll();
            });
            tabAdmin.Controls.Add(_adminTab);

            _tabs.TabPages.Add(tabCatalogs);
            _tabs.TabPages.Add(tabAdmin);
        }

        _tabs.SelectedIndexChanged += (_, _) =>
        {
            if (_tabs.SelectedTab == tabStock) LoadProducts();
            else if (_tabs.SelectedTab == tabHistory) _historyTab.LoadOperations();
            else if (_tabs.SelectedTab == tabReports) _reportsTab.GenerateReport();
            else if (_tabs.SelectedTab == tabCatalogs) _catalogsTab?.LoadAll();
            else if (_tabs.SelectedTab == tabAdmin) _adminTab?.LoadAll();
        };

        Controls.Add(_tabs);
        Controls.Add(topBar);

        LoadCategoryFilter();
        LoadProducts();
    }

    private static Button CreateActionButton(string text, Color backColor)
    {
        return new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(105, 32),
            Padding = new Padding(8, 0, 8, 0),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = backColor,
            UseVisualStyleBackColor = backColor == SystemColors.Control
        };
    }

    private void ConfigureProductsGridColumns()
    {
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(Product.Sku),
            HeaderText = "Артикул",
            FillWeight = 65
        });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(Product.Name),
            HeaderText = "Наименование",
            FillWeight = 165
        });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(Product.CategoryName),
            HeaderText = "Категория",
            FillWeight = 105
        });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(Product.Quantity),
            HeaderText = "Остаток",
            FillWeight = 55,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(Product.MinQuantity),
            HeaderText = "Мин. порог",
            FillWeight = 60,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(Product.Unit),
            HeaderText = "Ед.",
            FillWeight = 40,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
        });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(Product.Price),
            HeaderText = "Цена, ₽",
            FillWeight = 70,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(Product.TotalValue),
            HeaderText = "Сумма, ₽",
            FillWeight = 80,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _gridProducts.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(Product.Location),
            HeaderText = "Ячейка",
            FillWeight = 75
        });
    }

    private void LoadCategoryFilter()
    {
        int selectedId = _cmbCategoryFilter.SelectedItem is Category c ? c.Id : 0;

        var items = new List<Category> { new() { Id = 0, Name = "Все категории" } };
        items.AddRange(_catalogRepo.GetCategories());

        _cmbCategoryFilter.DataSource = items;
        _cmbCategoryFilter.DisplayMember = nameof(Category.Name);
        _cmbCategoryFilter.ValueMember = nameof(Category.Id);

        int idx = items.FindIndex(x => x.Id == selectedId);
        _cmbCategoryFilter.SelectedIndex = idx >= 0 ? idx : 0;
    }

    private void LoadProducts()
    {
        int? categoryId = _cmbCategoryFilter.SelectedItem is Category c && c.Id > 0 ? c.Id : null;
        var products = _catalogRepo.GetProducts(_txtSearch.Text, categoryId, _chkLowStock.Checked);

        _gridProducts.DataSource = null;
        _gridProducts.DataSource = products;

        int lowCount = products.Count(p => p.Quantity <= p.MinQuantity);
        int totalUnits = products.Sum(p => p.Quantity);
        decimal totalSum = products.Sum(p => p.TotalValue);

        _lblSummary.Text =
            $"Позиций: {products.Count}   |   Всего единиц: {totalUnits}   |   Критических остатков: {lowCount}   |   Общая стоимость: {totalSum:N2} ₽";
    }

    private void ApplyLowStockHighlighting()
    {
        foreach (DataGridViewRow row in _gridProducts.Rows)
        {
            if (row.DataBoundItem is not Product p)
                continue;

            if (p.Quantity == 0)
            {
                row.DefaultCellStyle.BackColor = Color.FromArgb(255, 224, 224);
                row.DefaultCellStyle.ForeColor = Color.DarkRed;
            }
            else if (p.Quantity <= p.MinQuantity)
            {
                row.DefaultCellStyle.BackColor = Color.FromArgb(255, 248, 210);
                row.DefaultCellStyle.ForeColor = Color.Black;
            }
            else
            {
                row.DefaultCellStyle.BackColor = Color.White;
                row.DefaultCellStyle.ForeColor = Color.Black;
            }
        }
    }

    private void OpenOperationDialog(string operationType)
    {
        var allProducts = _catalogRepo.GetProducts();
        if (allProducts.Count == 0)
        {
            MessageBox.Show("На складе пока нет ни одного товара.", "Нет данных", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int? selectedId = _gridProducts.CurrentRow?.DataBoundItem is Product current ? current.Id : null;
        var suppliers = _catalogRepo.GetSuppliers();

        using var dlg = new OperationForm(operationType, allProducts, suppliers, selectedId);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            LoadProducts();
            _historyTab.LoadOperations();
            _reportsTab.GenerateReport();
            MessageBox.Show($"Операция «{operationType}» успешно проведена.", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void OpenProductDialog(Product? editingProduct)
    {
        var categories = _catalogRepo.GetCategories();
        if (categories.Count == 0)
        {
            MessageBox.Show("Сначала добавьте хотя бы одну категорию на вкладке «Справочники».", "Нет категорий", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new ProductEditForm(categories, editingProduct);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            LoadProducts();
            _reportsTab.GenerateReport();
        }
    }

    private void DeleteSelectedProduct()
    {
        if (_gridProducts.CurrentRow?.DataBoundItem is not Product p)
        {
            MessageBox.Show("Выберите товар для удаления.", "Нет выбора", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (MessageBox.Show($"Удалить товар «[{p.Sku}] {p.Name}»?", "Подтверждение удаления", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            _catalogRepo.DeleteProduct(p.Id);
            _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Удаление товара", $"[{p.Sku}] {p.Name}");
            LoadProducts();
            _reportsTab.GenerateReport();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show("Нельзя удалить товар, по которому уже есть записи в истории операций.", "Ограничение целостности", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}