using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms;

public class OperationForm : Form
{
    private readonly OperationRepository _operationRepo = new();
    private readonly AuditRepository _auditRepo = new();
    private readonly string _operationType;

    private readonly ComboBox _cmbProduct;
    private readonly Label _lblStockInfo;
    private readonly NumericUpDown _numQuantity;
    private readonly NumericUpDown _numPrice;
    private readonly Label _lblSupplier;
    private readonly ComboBox _cmbSupplier;
    private readonly TextBox _txtComment;

    private sealed class ProductComboItem(Product product)
    {
        public Product Product { get; } = product;
        public override string ToString() => $"[{Product.Sku}] {Product.Name} (остаток: {Product.Quantity} {Product.Unit})";
    }

    public OperationForm(
        string operationType,
        List<Product> products,
        List<Supplier> suppliers,
        int? preselectedProductId = null)
    {
        _operationType = operationType;

        Text = $"Оформление операции: {operationType}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Font = new Font("Segoe UI", 9.5F);

        bool isIncoming = operationType == "Приход";
        ClientSize = new Size(470, isIncoming ? 385 : 325);

        int y = 16;

        var lblHeader = new Label
        {
            Text = operationType switch
            {
                "Приход" => "Приёмка товара на склад",
                "Расход" => "Отгрузка (расход) товара со склада",
                _ => "Списание товара со склада"
            },
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            Location = new Point(20, y),
            AutoSize = true
        };
        y += 34;

        var lblProduct = new Label { Text = "Товар:", Location = new Point(20, y), AutoSize = true };
        y += 22;

        _cmbProduct = new ComboBox
        {
            Location = new Point(20, y),
            Size = new Size(430, 26),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        foreach (var p in products)
            _cmbProduct.Items.Add(new ProductComboItem(p));
        y += 30;

        _lblStockInfo = new Label
        {
            Location = new Point(20, y),
            AutoSize = true,
            ForeColor = Color.DimGray
        };
        y += 26;

        var lblQty = new Label { Text = "Количество:", Location = new Point(20, y), AutoSize = true };
        var lblPrice = new Label { Text = "Цена за единицу (₽):", Location = new Point(235, y), AutoSize = true };
        y += 22;

        _numQuantity = new NumericUpDown
        {
            Location = new Point(20, y),
            Size = new Size(195, 26),
            Minimum = 1,
            Maximum = 1_000_000,
            Value = 1
        };

        _numPrice = new NumericUpDown
        {
            Location = new Point(235, y),
            Size = new Size(215, 26),
            Minimum = 0,
            Maximum = 100_000_000,
            DecimalPlaces = 2,
            ThousandsSeparator = true
        };
        y += 34;

        _lblSupplier = new Label
        {
            Text = "Поставщик:",
            Location = new Point(20, y),
            AutoSize = true,
            Visible = isIncoming
        };

        _cmbSupplier = new ComboBox
        {
            Location = new Point(20, y + 22),
            Size = new Size(430, 26),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Visible = isIncoming
        };

        var supplierItems = new List<Supplier> { new() { Id = 0, Name = "— Не указан —" } };
        supplierItems.AddRange(suppliers);
        _cmbSupplier.DataSource = supplierItems;
        _cmbSupplier.DisplayMember = nameof(Supplier.Name);
        _cmbSupplier.ValueMember = nameof(Supplier.Id);

        if (isIncoming)
            y += 60;

        var lblComment = new Label
        {
            Text = "Комментарий (номер накладной / причина):",
            Location = new Point(20, y),
            AutoSize = true
        };
        y += 22;

        _txtComment = new TextBox
        {
            Location = new Point(20, y),
            Size = new Size(430, 56),
            Multiline = true
        };
        y += 70;

        var btnOk = new Button
        {
            Text = "Провести операцию",
            AutoSize = true,
            MinimumSize = new Size(150, 32),
            Location = new Point(195, y)
        };
        btnOk.Click += BtnOk_Click;

        var btnCancel = new Button
        {
            Text = "Отмена",
            AutoSize = true,
            MinimumSize = new Size(95, 32),
            Location = new Point(355, y),
            DialogResult = DialogResult.Cancel
        };

        Controls.AddRange(new Control[]
        {
            lblHeader, lblProduct, _cmbProduct, _lblStockInfo,
            lblQty, _numQuantity, lblPrice, _numPrice,
            _lblSupplier, _cmbSupplier, lblComment, _txtComment,
            btnOk, btnCancel
        });

        AcceptButton = btnOk;
        CancelButton = btnCancel;

        _cmbProduct.SelectedIndexChanged += (_, _) => UpdateSelectedProductInfo();

        if (_cmbProduct.Items.Count > 0)
        {
            int targetIndex = 0;
            if (preselectedProductId.HasValue)
            {
                for (int i = 0; i < _cmbProduct.Items.Count; i++)
                {
                    if (((ProductComboItem)_cmbProduct.Items[i]!).Product.Id == preselectedProductId.Value)
                    {
                        targetIndex = i;
                        break;
                    }
                }
            }
            _cmbProduct.SelectedIndex = targetIndex;
        }
    }

    private void UpdateSelectedProductInfo()
    {
        if (_cmbProduct.SelectedItem is not ProductComboItem item)
            return;

        var p = item.Product;
        _lblStockInfo.Text = $"Текущий остаток: {p.Quantity} {p.Unit}  |  Мин. порог: {p.MinQuantity} {p.Unit}  |  Ячейка: {p.Location}";
        _lblStockInfo.ForeColor = p.Quantity <= p.MinQuantity ? Color.Firebrick : Color.DimGray;
        _numPrice.Value = Math.Clamp(p.Price, _numPrice.Minimum, _numPrice.Maximum);
    }

    private void BtnOk_Click(object? sender, EventArgs e)
    {
        if (_cmbProduct.SelectedItem is not ProductComboItem item)
        {
            MessageBox.Show("Выберите товар.", "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (CurrentSession.CurrentUser is null)
            return;

        int qty = (int)_numQuantity.Value;
        decimal price = _numPrice.Value;
        int? supplierId = null;

        if (_operationType == "Приход" && _cmbSupplier.SelectedItem is Supplier sup && sup.Id > 0)
            supplierId = sup.Id;

        try
        {
            _operationRepo.ExecuteOperation(
                _operationType,
                item.Product.Id,
                qty,
                price,
                CurrentSession.CurrentUser.Id,
                supplierId,
                _txtComment.Text);

            _auditRepo.Log(
                CurrentSession.CurrentUser.Id,
                $"Операция: {_operationType}",
                $"Товар [{item.Product.Sku}] {item.Product.Name}, кол-во: {qty} {item.Product.Unit}");

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Не удалось провести операцию", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}