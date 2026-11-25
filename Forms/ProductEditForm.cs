using Microsoft.Data.Sqlite;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms;

public class ProductEditForm : Form
{
    private readonly CatalogRepository _catalogRepo = new();
    private readonly AuditRepository _auditRepo = new();
    private readonly Product? _editingProduct;

    private readonly TextBox _txtSku;
    private readonly TextBox _txtName;
    private readonly ComboBox _cmbCategory;
    private readonly TextBox _txtUnit;
    private readonly NumericUpDown _numPrice;
    private readonly NumericUpDown _numQuantity;
    private readonly NumericUpDown _numMinQuantity;
    private readonly TextBox _txtLocation;

    public ProductEditForm(List<Category> categories, Product? editingProduct = null)
    {
        _editingProduct = editingProduct;
        bool isEdit = editingProduct is not null;

        Text = isEdit ? $"Редактирование товара [{editingProduct!.Sku}]" : "Добавление нового товара";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(460, 400);
        Font = new Font("Segoe UI", 9.5F);

        int y = 16;

        var lblSku = new Label { Text = "Артикул (уникальный):", Location = new Point(20, y), AutoSize = true };
        var lblUnit = new Label { Text = "Ед. изм.:", Location = new Point(310, y), AutoSize = true };
        y += 22;

        _txtSku = new TextBox { Location = new Point(20, y), Size = new Size(275, 26) };
        _txtUnit = new TextBox { Location = new Point(310, y), Size = new Size(130, 26), Text = "шт." };
        y += 34;

        var lblName = new Label { Text = "Наименование товара:", Location = new Point(20, y), AutoSize = true };
        y += 22;
        _txtName = new TextBox { Location = new Point(20, y), Size = new Size(420, 26) };
        y += 34;

        var lblCat = new Label { Text = "Категория:", Location = new Point(20, y), AutoSize = true };
        y += 22;
        _cmbCategory = new ComboBox
        {
            Location = new Point(20, y),
            Size = new Size(420, 26),
            DropDownStyle = ComboBoxStyle.DropDownList,
            DataSource = categories,
            DisplayMember = nameof(Category.Name),
            ValueMember = nameof(Category.Id)
        };
        y += 36;

        var lblPrice = new Label { Text = "Цена, ₽:", Location = new Point(20, y), AutoSize = true };
        var lblQty = new Label { Text = isEdit ? "Текущий остаток:" : "Начальный остаток:", Location = new Point(170, y), AutoSize = true };
        var lblMin = new Label { Text = "Мин. порог:", Location = new Point(315, y), AutoSize = true };
        y += 22;

        _numPrice = new NumericUpDown
        {
            Location = new Point(20, y),
            Size = new Size(135, 26),
            Minimum = 0,
            Maximum = 100_000_000,
            DecimalPlaces = 2,
            ThousandsSeparator = true
        };

        _numQuantity = new NumericUpDown
        {
            Location = new Point(170, y),
            Size = new Size(130, 26),
            Minimum = 0,
            Maximum = 1_000_000,
            Enabled = !isEdit
        };

        _numMinQuantity = new NumericUpDown
        {
            Location = new Point(315, y),
            Size = new Size(125, 26),
            Minimum = 0,
            Maximum = 1_000_000
        };
        y += 36;

        var lblLoc = new Label { Text = "Место хранения (стеллаж / ячейка):", Location = new Point(20, y), AutoSize = true };
        y += 22;
        _txtLocation = new TextBox { Location = new Point(20, y), Size = new Size(420, 26) };
        y += 46;

        var btnSave = new Button
        {
            Text = "Сохранить",
            AutoSize = true,
            MinimumSize = new Size(115, 32),
            Location = new Point(215, y)
        };
        btnSave.Click += BtnSave_Click;

        var btnCancel = new Button
        {
            Text = "Отмена",
            AutoSize = true,
            MinimumSize = new Size(100, 32),
            Location = new Point(340, y),
            DialogResult = DialogResult.Cancel
        };

        Controls.AddRange(new Control[]
        {
            lblSku, _txtSku, lblUnit, _txtUnit,
            lblName, _txtName, lblCat, _cmbCategory,
            lblPrice, _numPrice, lblQty, _numQuantity, lblMin, _numMinQuantity,
            lblLoc, _txtLocation, btnSave, btnCancel
        });

        AcceptButton = btnSave;
        CancelButton = btnCancel;

        if (isEdit && editingProduct is not null)
        {
            _txtSku.Text = editingProduct.Sku;
            _txtName.Text = editingProduct.Name;
            _txtUnit.Text = editingProduct.Unit;
            _numPrice.Value = Math.Clamp(editingProduct.Price, _numPrice.Minimum, _numPrice.Maximum);
            _numQuantity.Value = Math.Clamp(editingProduct.Quantity, _numQuantity.Minimum, _numQuantity.Maximum);
            _numMinQuantity.Value = Math.Clamp(editingProduct.MinQuantity, _numMinQuantity.Minimum, _numMinQuantity.Maximum);
            _txtLocation.Text = editingProduct.Location;
            _cmbCategory.SelectedValue = editingProduct.CategoryId;
        }
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_txtSku.Text) || string.IsNullOrWhiteSpace(_txtName.Text))
        {
            MessageBox.Show("Заполните артикул и наименование товара.", "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_cmbCategory.SelectedItem is not Category cat)
        {
            MessageBox.Show("Выберите категорию товара.", "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var product = new Product
        {
            Id = _editingProduct?.Id ?? 0,
            Sku = _txtSku.Text.Trim(),
            Name = _txtName.Text.Trim(),
            CategoryId = cat.Id,
            Unit = string.IsNullOrWhiteSpace(_txtUnit.Text) ? "шт." : _txtUnit.Text.Trim(),
            Price = _numPrice.Value,
            Quantity = (int)_numQuantity.Value,
            MinQuantity = (int)_numMinQuantity.Value,
            Location = _txtLocation.Text.Trim()
        };

        try
        {
            if (_editingProduct is null)
            {
                _catalogRepo.AddProduct(product);
                _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Добавление товара", $"[{product.Sku}] {product.Name}");
            }
            else
            {
                _catalogRepo.UpdateProduct(product);
                _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Редактирование товара", $"[{product.Sku}] {product.Name}");
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show("Товар с таким артикулом уже существует в базе данных.", "Дубликат артикула", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Ошибка сохранения товара:\n{ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}