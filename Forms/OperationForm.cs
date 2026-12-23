using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms
{
    public class OperationForm : Form
    {
        private readonly string _operationType;
        private readonly int? _preselectedProductId;

        private readonly CatalogRepository _catalogRepo = new();
        private readonly OperationRepository _operationRepo = new();
        private readonly AuditRepository _auditRepo = new();

        private readonly ComboBox _cmbProduct = new();
        private readonly Label _lblStockInfo = new();
        private readonly NumericUpDown _numQuantity = new();
        private readonly NumericUpDown _numPrice = new();

        private readonly ComboBox _cmbSupplier = new();
        private readonly TextBox _txtRecipient = new();
        private readonly ComboBox _cmbWriteOffReason = new();
        private readonly TextBox _txtComment = new();

        private readonly Button _btnSubmit = new();
        private readonly Button _btnCancel = new();

        private List<Product> _products = new();

        public OperationForm(string operationType, Product? selectedProduct = null)
            : this(operationType, selectedProduct?.Id, isInternal: true)
        {
        }

        public OperationForm(Product selectedProduct, string operationType)
            : this(operationType, selectedProduct?.Id, isInternal: true)
        {
        }

        public OperationForm(string operationType, int selectedProductId)
            : this(operationType, selectedProductId, isInternal: true)
        {
        }

        private OperationForm(string operationType, int? preselectedProductId, bool isInternal)
        {
            _operationType = operationType;
            _preselectedProductId = preselectedProductId;

            Text = $"Оформление операции: {_operationType}";
            Size = new Size(520, 440);
            MinimumSize = new Size(480, 420);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);

            BuildUi();
            LoadData();
        }

        private void BuildUi()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 9,
                Padding = new Padding(14)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            string headerText = _operationType switch
            {
                "Приход" => "Поступление (приход) товара на склад",
                "Расход" => "Отгрузка (расход) товара со склада",
                "Списание" => "Списание товара со склада",
                _ => $"Операция: {_operationType}"
            };

            var lblHeader = new Label
            {
                Text = headerText,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 10)
            };
            layout.Controls.Add(lblHeader, 0, 0);
            layout.SetColumnSpan(lblHeader, 2);

            // Товар
            layout.Controls.Add(MakeLabel("Товар:"), 0, 1);
            _cmbProduct.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbProduct.Dock = DockStyle.Fill;
            _cmbProduct.SelectedIndexChanged += (_, _) => OnProductChanged();
            layout.Controls.Add(_cmbProduct, 1, 1);

            // Информация об остатке
            _lblStockInfo.AutoSize = true;
            _lblStockInfo.ForeColor = Color.DimGray;
            _lblStockInfo.Margin = new Padding(0, 2, 0, 8);
            layout.Controls.Add(_lblStockInfo, 1, 2);

            // Количество
            layout.Controls.Add(MakeLabel("Количество:"), 0, 3);
            _numQuantity.Minimum = 1;
            _numQuantity.Maximum = 100000;
            _numQuantity.Value = 1;
            _numQuantity.Width = 130;
            layout.Controls.Add(_numQuantity, 1, 3);

            // Цена
            layout.Controls.Add(MakeLabel("Цена за ед., ₽:"), 0, 4);
            _numPrice.Minimum = 0;
            _numPrice.Maximum = 100000000;
            _numPrice.DecimalPlaces = 2;
            _numPrice.Width = 130;
            layout.Controls.Add(_numPrice, 1, 4);

            // Контекстное поле: Поставщик / Получатель / Причина списания
            if (_operationType == "Приход")
            {
                layout.Controls.Add(MakeLabel("Поставщик:"), 0, 5);
                _cmbSupplier.DropDownStyle = ComboBoxStyle.DropDownList;
                _cmbSupplier.Dock = DockStyle.Fill;
                layout.Controls.Add(_cmbSupplier, 1, 5);
            }
            else if (_operationType == "Расход")
            {
                layout.Controls.Add(MakeLabel("Получатель / отдел:"), 0, 5);
                _txtRecipient.Dock = DockStyle.Fill;
                _txtRecipient.PlaceholderText = "Например: Цех №2 / ИП Иванов";
                layout.Controls.Add(_txtRecipient, 1, 5);
            }
            else if (_operationType == "Списание")
            {
                layout.Controls.Add(MakeLabel("Причина списания:"), 0, 5);
                _cmbWriteOffReason.DropDownStyle = ComboBoxStyle.DropDownList;
                _cmbWriteOffReason.Dock = DockStyle.Fill;
                _cmbWriteOffReason.Items.AddRange(
                [
                    "Брак",
                    "Бой / повреждение",
                    "Истечение срока годности",
                    "Недостача при инвентаризации",
                    "Пересортица",
                    "Прочее"
                ]);
                _cmbWriteOffReason.SelectedIndex = 0;
                layout.Controls.Add(_cmbWriteOffReason, 1, 5);
            }

            // Комментарий
            layout.Controls.Add(MakeLabel("Комментарий:"), 0, 6);
            _txtComment.Dock = DockStyle.Fill;
            _txtComment.Multiline = true;
            _txtComment.Height = 62;
            _txtComment.PlaceholderText = "Дополнительные сведения (необязательно)...";
            layout.Controls.Add(_txtComment, 1, 6);

            // Кнопки
            var btnPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                Padding = new Padding(0, 12, 0, 0)
            };

            _btnCancel.Text = "Отмена";
            _btnCancel.AutoSize = true;
            _btnCancel.Padding = new Padding(12, 4, 12, 4);
            _btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

            _btnSubmit.Text = "Провести операцию";
            _btnSubmit.AutoSize = true;
            _btnSubmit.Padding = new Padding(12, 4, 12, 4);
            _btnSubmit.BackColor = Color.AliceBlue;
            _btnSubmit.Click += BtnSubmit_Click;

            btnPanel.Controls.AddRange([_btnCancel, _btnSubmit]);
            layout.Controls.Add(btnPanel, 0, 7);
            layout.SetColumnSpan(btnPanel, 2);

            AcceptButton = _btnSubmit;
            CancelButton = _btnCancel;
            Controls.Add(layout);
        }

        private static Label MakeLabel(string text) => new()
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Padding = new Padding(0, 5, 0, 5)
        };

        private void LoadData()
        {
            _products = _catalogRepo.GetProducts();
            _cmbProduct.DataSource = _products;
            _cmbProduct.DisplayMember = "Name";
            _cmbProduct.ValueMember = "Id";

            if (_preselectedProductId.HasValue)
            {
                int idx = _products.FindIndex(p => p.Id == _preselectedProductId.Value);
                if (idx >= 0) _cmbProduct.SelectedIndex = idx;
            }

            if (_operationType == "Приход")
            {
                var suppliers = _catalogRepo.GetSuppliers();
                suppliers.Insert(0, new Supplier { Id = 0, Name = "— Не указан —" });
                _cmbSupplier.DataSource = suppliers;
                _cmbSupplier.DisplayMember = "Name";
                _cmbSupplier.ValueMember = "Id";
            }

            OnProductChanged();
        }

        private void OnProductChanged()
        {
            if (_cmbProduct.SelectedItem is not Product p)
            {
                _lblStockInfo.Text = string.Empty;
                return;
            }

            _numPrice.Value = Math.Min(_numPrice.Maximum, Math.Max(_numPrice.Minimum, p.Price));
            _lblStockInfo.Text = $"Артикул: {p.Sku}  |  Текущий остаток: {p.Quantity} {p.Unit}";
        }

        private void BtnSubmit_Click(object? sender, EventArgs e)
        {
            if (_cmbProduct.SelectedItem is not Product product)
            {
                MessageBox.Show("Выберите товар.", "Проверка данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int quantity = (int)_numQuantity.Value;
            decimal price = _numPrice.Value;
            string extraComment = _txtComment.Text.Trim();
            string finalComment = extraComment;
            int? supplierId = null;

            if (_operationType == "Приход")
            {
                if (_cmbSupplier.SelectedValue is int sid && sid > 0)
                    supplierId = sid;
            }
            else if (_operationType == "Расход")
            {
                string recipient = _txtRecipient.Text.Trim();
                if (string.IsNullOrWhiteSpace(recipient))
                {
                    MessageBox.Show("Укажите получателя или отдел для операции «Расход».",
                        "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _txtRecipient.Focus();
                    return;
                }
                finalComment = string.IsNullOrWhiteSpace(extraComment)
                    ? $"Получатель: {recipient}"
                    : $"Получатель: {recipient} | {extraComment}";
            }
            else if (_operationType == "Списание")
            {
                string? reason = _cmbWriteOffReason.SelectedItem?.ToString();
                if (string.IsNullOrWhiteSpace(reason))
                {
                    MessageBox.Show("Выберите причину списания товара.",
                        "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _cmbWriteOffReason.Focus();
                    return;
                }
                finalComment = string.IsNullOrWhiteSpace(extraComment)
                    ? $"Причина: {reason}"
                    : $"Причина: {reason} | {extraComment}";
            }

            string actorRole = CurrentSession.CurrentUser?.RoleDisplayName ?? "Кладовщик";

            try
            {
                _operationRepo.ExecuteOperation(
                    _operationType,
                    product.Id,
                    supplierId,
                    actorRole,
                    quantity,
                    price,
                    finalComment);

                _auditRepo.Log(actorRole, $"Операция: {_operationType}",
                    $"{product.Sku} ({product.Name}), кол-во: {quantity}, цена: {price:N2} ₽" +
                    (string.IsNullOrWhiteSpace(finalComment) ? "" : $", {finalComment}"));

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Не удалось провести операцию",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}