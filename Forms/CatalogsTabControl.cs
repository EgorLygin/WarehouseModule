using Microsoft.Data.Sqlite;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms;

public class CatalogsTabControl : UserControl
{
    private readonly CatalogRepository _catalogRepo = new();
    private readonly AuditRepository _auditRepo = new();
    private readonly Action _onCatalogsChanged;

    private readonly DataGridView _gridCategories;
    private readonly DataGridView _gridSuppliers;

    public CatalogsTabControl(Action onCatalogsChanged)
    {
        _onCatalogsChanged = onCatalogsChanged;
        Dock = DockStyle.Fill;

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 260,
            Padding = new Padding(8)
        };

        // ===== ВЕРХ: КАТЕГОРИИ =====
        var grpCat = new GroupBox { Text = "Категории товаров", Dock = DockStyle.Fill, Padding = new Padding(8) };

        var catButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
        var btnAddCat = MakeBtn("Добавить категорию", Color.FromArgb(226, 245, 233));
        btnAddCat.Click += (_, _) => EditCategory(null);
        var btnEditCat = MakeBtn("Редактировать", SystemColors.Control);
        btnEditCat.Click += (_, _) =>
        {
            if (_gridCategories.CurrentRow?.DataBoundItem is Category c) EditCategory(c);
        };
        var btnDelCat = MakeBtn("Удалить", Color.FromArgb(255, 236, 236));
        btnDelCat.Click += BtnDelCat_Click;
        catButtons.Controls.AddRange(new Control[] { btnAddCat, btnEditCat, btnDelCat });

        _gridCategories = CreateGrid();
        _gridCategories.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(Category.Id), HeaderText = "ID", FillWeight = 30 });
        _gridCategories.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(Category.Name), HeaderText = "Название категории", FillWeight = 120 });
        _gridCategories.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(Category.Description), HeaderText = "Описание", FillWeight = 220 });

        grpCat.Controls.Add(_gridCategories);
        grpCat.Controls.Add(catButtons);
        split.Panel1.Controls.Add(grpCat);

        // ===== НИЗ: ПОСТАВЩИКИ =====
        var grpSup = new GroupBox { Text = "Поставщики", Dock = DockStyle.Fill, Padding = new Padding(8) };

        var supButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 6) };
        var btnAddSup = MakeBtn("Добавить поставщика", Color.FromArgb(226, 245, 233));
        btnAddSup.Click += (_, _) => EditSupplier(null);
        var btnEditSup = MakeBtn("Редактировать", SystemColors.Control);
        btnEditSup.Click += (_, _) =>
        {
            if (_gridSuppliers.CurrentRow?.DataBoundItem is Supplier s) EditSupplier(s);
        };
        var btnDelSup = MakeBtn("Удалить", Color.FromArgb(255, 236, 236));
        btnDelSup.Click += BtnDelSup_Click;
        supButtons.Controls.AddRange(new Control[] { btnAddSup, btnEditSup, btnDelSup });

        _gridSuppliers = CreateGrid();
        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(Supplier.Id), HeaderText = "ID", FillWeight = 30 });
        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(Supplier.Name), HeaderText = "Наименование", FillWeight = 120 });
        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(Supplier.Phone), HeaderText = "Телефон", FillWeight = 85 });
        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(Supplier.Email), HeaderText = "Email", FillWeight = 95 });
        _gridSuppliers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(Supplier.Address), HeaderText = "Адрес", FillWeight = 150 });

        grpSup.Controls.Add(_gridSuppliers);
        grpSup.Controls.Add(supButtons);
        split.Panel2.Controls.Add(grpSup);

        Controls.Add(split);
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
        _gridCategories.DataSource = null;
        _gridCategories.DataSource = _catalogRepo.GetCategories();

        _gridSuppliers.DataSource = null;
        _gridSuppliers.DataSource = _catalogRepo.GetSuppliers();
    }

    private void EditCategory(Category? category)
    {
        using var dlg = new Form
        {
            Text = category is null ? "Новая категория" : "Редактирование категории",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(400, 220),
            Font = new Font("Segoe UI", 9.5F)
        };

        var lblName = new Label { Text = "Название:", Location = new Point(18, 16), AutoSize = true };
        var txtName = new TextBox { Location = new Point(18, 38), Size = new Size(364, 26), Text = category?.Name ?? string.Empty };
        var lblDesc = new Label { Text = "Описание:", Location = new Point(18, 72), AutoSize = true };
        var txtDesc = new TextBox { Location = new Point(18, 94), Size = new Size(364, 62), Multiline = true, Text = category?.Description ?? string.Empty };
        var btnOk = new Button { Text = "Сохранить", AutoSize = true, MinimumSize = new Size(110, 30), Location = new Point(165, 172) };
        var btnCancel = new Button { Text = "Отмена", AutoSize = true, MinimumSize = new Size(95, 30), Location = new Point(285, 172), DialogResult = DialogResult.Cancel };

        btnOk.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                MessageBox.Show("Введите название категории.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                if (category is null)
                {
                    _catalogRepo.AddCategory(txtName.Text, txtDesc.Text);
                    _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Добавление категории", txtName.Text.Trim());
                }
                else
                {
                    _catalogRepo.UpdateCategory(category.Id, txtName.Text, txtDesc.Text);
                    _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Изменение категории", txtName.Text.Trim());
                }
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                MessageBox.Show("Категория с таким названием уже существует.", "Дубликат", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        dlg.Controls.AddRange(new Control[] { lblName, txtName, lblDesc, txtDesc, btnOk, btnCancel });
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;

        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            LoadAll();
            _onCatalogsChanged();
        }
    }

    private void BtnDelCat_Click(object? sender, EventArgs e)
    {
        if (_gridCategories.CurrentRow?.DataBoundItem is not Category cat) return;

        if (MessageBox.Show($"Удалить категорию «{cat.Name}»?", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            _catalogRepo.DeleteCategory(cat.Id);
            _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Удаление категории", cat.Name);
            LoadAll();
            _onCatalogsChanged();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show("Нельзя удалить категорию, к которой привязаны товары.", "Ограничение целостности", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void EditSupplier(Supplier? supplier)
    {
        using var dlg = new Form
        {
            Text = supplier is null ? "Новый поставщик" : "Редактирование поставщика",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(420, 305),
            Font = new Font("Segoe UI", 9.5F)
        };

        var lblName = new Label { Text = "Наименование:", Location = new Point(18, 14), AutoSize = true };
        var txtName = new TextBox { Location = new Point(18, 36), Size = new Size(384, 26), Text = supplier?.Name ?? string.Empty };
        var lblPhone = new Label { Text = "Телефон:", Location = new Point(18, 70), AutoSize = true };
        var txtPhone = new TextBox { Location = new Point(18, 92), Size = new Size(384, 26), Text = supplier?.Phone ?? string.Empty };
        var lblEmail = new Label { Text = "Email:", Location = new Point(18, 126), AutoSize = true };
        var txtEmail = new TextBox { Location = new Point(18, 148), Size = new Size(384, 26), Text = supplier?.Email ?? string.Empty };
        var lblAddr = new Label { Text = "Адрес:", Location = new Point(18, 182), AutoSize = true };
        var txtAddr = new TextBox { Location = new Point(18, 204), Size = new Size(384, 26), Text = supplier?.Address ?? string.Empty };

        var btnOk = new Button { Text = "Сохранить", AutoSize = true, MinimumSize = new Size(110, 30), Location = new Point(185, 254) };
        var btnCancel = new Button { Text = "Отмена", AutoSize = true, MinimumSize = new Size(95, 30), Location = new Point(305, 254), DialogResult = DialogResult.Cancel };

        btnOk.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                MessageBox.Show("Введите наименование поставщика.", "Проверка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var model = new Supplier
            {
                Id = supplier?.Id ?? 0,
                Name = txtName.Text.Trim(),
                Phone = txtPhone.Text.Trim(),
                Email = txtEmail.Text.Trim(),
                Address = txtAddr.Text.Trim()
            };
            try
            {
                if (supplier is null)
                {
                    _catalogRepo.AddSupplier(model);
                    _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Добавление поставщика", model.Name);
                }
                else
                {
                    _catalogRepo.UpdateSupplier(model);
                    _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Изменение поставщика", model.Name);
                }
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                MessageBox.Show("Поставщик с таким наименованием уже существует.", "Дубликат", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        dlg.Controls.AddRange(new Control[] { lblName, txtName, lblPhone, txtPhone, lblEmail, txtEmail, lblAddr, txtAddr, btnOk, btnCancel });
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;

        if (dlg.ShowDialog(this) == DialogResult.OK)
            LoadAll();
    }

    private void BtnDelSup_Click(object? sender, EventArgs e)
    {
        if (_gridSuppliers.CurrentRow?.DataBoundItem is not Supplier sup) return;

        if (MessageBox.Show($"Удалить поставщика «{sup.Name}»?\nВ старых операциях ссылка на него будет очищена.", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _catalogRepo.DeleteSupplier(sup.Id);
        _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Удаление поставщика", sup.Name);
        LoadAll();
    }
}