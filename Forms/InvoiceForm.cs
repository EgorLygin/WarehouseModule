using System.Globalization;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms
{
    public class InvoiceForm : Form
    {
        private readonly string _invoiceType; // "Приход" или "Расход"
        private readonly CatalogRepository _catalogRepo = new();
        private readonly InvoiceRepository _invoiceRepo = new();
        private readonly AuditRepository _auditRepo = new();

        private readonly ComboBox _cmbSupplier = new();
        private readonly TextBox _txtRecipient = new();
        private readonly TextBox _txtComment = new();

        private readonly ComboBox _cmbProduct = new();
        private readonly Label _lblStockInfo = new();
        private readonly NumericUpDown _numQuantity = new();
        private readonly NumericUpDown _numPrice = new();
        private readonly Button _btnAddLine = new();
        private readonly Button _btnRemoveLine = new();

        private readonly DataGridView _grid = new();
        private readonly Label _lblTotals = new();

        private readonly Button _btnSaveAndPrint = new();
        private readonly Button _btnSaveAndPdf = new();
        private readonly Button _btnSaveOnly = new();
        private readonly Button _btnCancel = new();

        private List<Product> _products = new();
        private readonly List<InvoiceLine> _lines = new();

        public Invoice? CreatedInvoice { get; private set; }

        public InvoiceForm(string invoiceType)
        {
            _invoiceType = invoiceType == "Расход" ? "Расход" : "Приход";
            Text = _invoiceType == "Приход"
                ? "Оформление приходной накладной"
                : "Оформление расходной накладной";
            Size = new Size(940, 640);
            MinimumSize = new Size(820, 560);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);

            BuildUi();
            LoadReferenceData();
            RefreshGrid();
        }

        private bool IsIncoming => _invoiceType == "Приход";

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 4,
                ColumnCount = 1,
                Padding = new Padding(12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // 1. Шапка накладной
            var grpHeader = new GroupBox
            {
                Text = IsIncoming ? "Реквизиты приходной накладной" : "Реквизиты расходной накладной",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(8)
            };
            var headerFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true
            };

            if (IsIncoming)
            {
                _cmbSupplier.DropDownStyle = ComboBoxStyle.DropDownList;
                _cmbSupplier.Width = 260;
                headerFlow.Controls.Add(new Label { Text = "Поставщик:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
                headerFlow.Controls.Add(_cmbSupplier);
            }
            else
            {
                _txtRecipient.Width = 260;
                _txtRecipient.PlaceholderText = "Например: Цех №2 / ИП Иванов";
                headerFlow.Controls.Add(new Label { Text = "Получатель / отдел:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
                headerFlow.Controls.Add(_txtRecipient);
            }

            _txtComment.Width = 340;
            _txtComment.PlaceholderText = "Основание / примечание к накладной...";
            headerFlow.Controls.Add(new Label { Text = "Примечание:", AutoSize = true, Padding = new Padding(12, 6, 4, 0) });
            headerFlow.Controls.Add(_txtComment);
            grpHeader.Controls.Add(headerFlow);

            // 2. Панель добавления позиции
            var grpAdd = new GroupBox
            {
                Text = $"Добавление позиций (лимит: до {InvoiceRepository.MaxLinesPerInvoice} позиций в документе)",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(8),
                Margin = new Padding(0, 6, 0, 6)
            };
            var addFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true
            };

            _cmbProduct.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbProduct.Width = 310;
            _cmbProduct.SelectedIndexChanged += (_, _) => OnProductSelected();

            _numQuantity.Minimum = 1;
            _numQuantity.Maximum = 100000;
            _numQuantity.Value = 1;
            _numQuantity.Width = 75;

            _numPrice.Minimum = 0;
            _numPrice.Maximum = 100000000;
            _numPrice.DecimalPlaces = 2;
            _numPrice.Width = 105;

            _btnAddLine.Text = "+ Добавить в накладную";
            _btnAddLine.AutoSize = true;
            _btnAddLine.Padding = new Padding(8, 2, 8, 2);
            _btnAddLine.BackColor = Color.Honeydew;
            _btnAddLine.Click += BtnAddLine_Click;

            _btnRemoveLine.Text = "Удалить строку";
            _btnRemoveLine.AutoSize = true;
            _btnRemoveLine.Padding = new Padding(8, 2, 8, 2);
            _btnRemoveLine.BackColor = Color.MistyRose;
            _btnRemoveLine.Click += BtnRemoveLine_Click;

            _lblStockInfo.AutoSize = true;
            _lblStockInfo.ForeColor = Color.DimGray;
            _lblStockInfo.Padding = new Padding(6, 6, 0, 0);

            addFlow.Controls.AddRange(
            [
                new Label { Text = "Товар:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) },
                _cmbProduct,
                new Label { Text = "Кол-во:", AutoSize = true, Padding = new Padding(8, 6, 4, 0) },
                _numQuantity,
                new Label { Text = "Цена, ₽:", AutoSize = true, Padding = new Padding(8, 6, 4, 0) },
                _numPrice,
                _btnAddLine,
                _btnRemoveLine,
                _lblStockInfo
            ]);
            grpAdd.Controls.Add(addFlow);

            // 3. Таблица позиций накладной
            _grid.Dock = DockStyle.Fill;
            _grid.ReadOnly = true;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.MultiSelect = false;
            _grid.AutoGenerateColumns = false;
            _grid.RowHeadersVisible = false;
            _grid.BackgroundColor = SystemColors.Window;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Num", HeaderText = "№", FillWeight = 45 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sku", HeaderText = "Артикул", FillWeight = 95 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Наименование", FillWeight = 240 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Unit", HeaderText = "Ед.", FillWeight = 55 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Qty", HeaderText = "Кол-во", FillWeight = 75 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Price", HeaderText = "Цена, ₽", FillWeight = 95 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Сумма, ₽", FillWeight = 110 });

            // 4. Нижняя панель: итоги и кнопки проведения
            var bottomPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 2,
                ColumnCount = 1,
                AutoSize = true,
                Padding = new Padding(0, 8, 0, 0)
            };

            _lblTotals.AutoSize = true;
            _lblTotals.Font = new Font(Font, FontStyle.Bold);
            _lblTotals.Padding = new Padding(0, 0, 0, 8);

            var buttonsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = true
            };

            _btnCancel.Text = "Отмена";
            _btnCancel.AutoSize = true;
            _btnCancel.Padding = new Padding(10, 4, 10, 4);
            _btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

            _btnSaveOnly.Text = "Провести без печати";
            _btnSaveOnly.AutoSize = true;
            _btnSaveOnly.Padding = new Padding(10, 4, 10, 4);
            _btnSaveOnly.Click += (_, _) => SaveInvoice(afterAction: "none");

            _btnSaveAndPdf.Text = "Провести и сохранить PDF";
            _btnSaveAndPdf.AutoSize = true;
            _btnSaveAndPdf.Padding = new Padding(10, 4, 10, 4);
            _btnSaveAndPdf.BackColor = Color.MistyRose;
            _btnSaveAndPdf.Click += (_, _) => SaveInvoice(afterAction: "pdf");

            _btnSaveAndPrint.Text = "Провести и напечатать";
            _btnSaveAndPrint.AutoSize = true;
            _btnSaveAndPrint.Padding = new Padding(10, 4, 10, 4);
            _btnSaveAndPrint.BackColor = Color.AliceBlue;
            _btnSaveAndPrint.Click += (_, _) => SaveInvoice(afterAction: "print");

            buttonsFlow.Controls.AddRange([_btnCancel, _btnSaveOnly, _btnSaveAndPdf, _btnSaveAndPrint]);

            bottomPanel.Controls.Add(_lblTotals, 0, 0);
            bottomPanel.Controls.Add(buttonsFlow, 0, 1);

            root.Controls.Add(grpHeader, 0, 0);
            root.Controls.Add(grpAdd, 0, 1);
            root.Controls.Add(_grid, 0, 2);
            root.Controls.Add(bottomPanel, 0, 3);
            Controls.Add(root);
        }

        private void LoadReferenceData()
        {
            _products = _catalogRepo.GetProducts();
            _cmbProduct.DataSource = _products;
            _cmbProduct.DisplayMember = "Name";
            _cmbProduct.ValueMember = "Id";

            if (IsIncoming)
            {
                var suppliers = _catalogRepo.GetSuppliers();
                suppliers.Insert(0, new Supplier { Id = 0, Name = "— Не указан —" });
                _cmbSupplier.DataSource = suppliers;
                _cmbSupplier.DisplayMember = "Name";
                _cmbSupplier.ValueMember = "Id";
            }

            OnProductSelected();
        }

        private void OnProductSelected()
        {
            if (_cmbProduct.SelectedItem is not Product p)
            {
                _lblStockInfo.Text = string.Empty;
                return;
            }

            _numPrice.Value = Math.Min(_numPrice.Maximum, Math.Max(_numPrice.Minimum, p.Price));
            _lblStockInfo.Text = $"Артикул: {p.Sku}  |  Текущий остаток: {p.Quantity} {p.Unit}";
        }

        private void BtnAddLine_Click(object? sender, EventArgs e)
        {
            if (_cmbProduct.SelectedItem is not Product p) return;

            int qty = (int)_numQuantity.Value;
            decimal price = _numPrice.Value;

            InvoiceLine? existing = _lines.FirstOrDefault(l => l.ProductId == p.Id && l.UnitPrice == price);
            int plannedForProduct = _lines.Where(l => l.ProductId == p.Id).Sum(l => l.Quantity) + qty;

            if (!IsIncoming && plannedForProduct > p.Quantity)
            {
                MessageBox.Show(
                    $"Недостаточно товара «{p.Name}» на складе.\nДоступно: {p.Quantity} {p.Unit}, всего в накладной запрошено: {plannedForProduct}.",
                    "Проверка остатка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (existing != null)
            {
                existing.Quantity += qty;
            }
            else
            {
                if (_lines.Count >= InvoiceRepository.MaxLinesPerInvoice)
                {
                    MessageBox.Show($"Достигнут лимит позиций в одной накладной ({InvoiceRepository.MaxLinesPerInvoice}).",
                        "Лимит документа", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _lines.Add(new InvoiceLine
                {
                    ProductId = p.Id,
                    ProductSku = p.Sku,
                    ProductName = p.Name,
                    Unit = p.Unit,
                    Quantity = qty,
                    UnitPrice = price
                });
            }

            _numQuantity.Value = 1;
            RefreshGrid();
        }

        private void BtnRemoveLine_Click(object? sender, EventArgs e)
        {
            if (_grid.CurrentRow == null) return;
            int idx = _grid.CurrentRow.Index;
            if (idx >= 0 && idx < _lines.Count)
            {
                _lines.RemoveAt(idx);
                RefreshGrid();
            }
        }

        private void RefreshGrid()
        {
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            _grid.Rows.Clear();

            int totalUnits = 0;
            decimal totalAmount = 0;

            for (int i = 0; i < _lines.Count; i++)
            {
                InvoiceLine l = _lines[i];
                totalUnits += l.Quantity;
                totalAmount += l.LineTotal;

                _grid.Rows.Add(
                    i + 1,
                    l.ProductSku,
                    l.ProductName,
                    l.Unit,
                    l.Quantity,
                    l.UnitPrice.ToString("N2", culture),
                    l.LineTotal.ToString("N2", culture));
            }

            _lblTotals.Text =
                $"Позиций: {_lines.Count} / {InvoiceRepository.MaxLinesPerInvoice}   |   Всего единиц: {totalUnits}   |   Итого по накладной: {totalAmount.ToString("N2", culture)} ₽";
        }

        private void SaveInvoice(string afterAction)
        {
            if (_lines.Count == 0)
            {
                MessageBox.Show("Добавьте хотя бы одну позицию в накладную.", "Пустая накладная",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!IsIncoming && string.IsNullOrWhiteSpace(_txtRecipient.Text))
            {
                MessageBox.Show("Укажите получателя или отдел для расходной накладной.", "Проверка реквизитов",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtRecipient.Focus();
                return;
            }

            int? supplierId = null;
            if (IsIncoming && _cmbSupplier.SelectedValue is int sid && sid > 0)
                supplierId = sid;

            string actorRole = CurrentSession.CurrentUser?.RoleDisplayName ?? "Кладовщик";

            try
            {
                Invoice created = _invoiceRepo.CreateInvoice(
                    _invoiceType,
                    supplierId,
                    IsIncoming ? null : _txtRecipient.Text.Trim(),
                    actorRole,
                    _txtComment.Text.Trim(),
                    _lines);

                CreatedInvoice = created;

                _auditRepo.Log(actorRole,
                    IsIncoming ? "Приходная накладная" : "Расходная накладная",
                    $"Проведена накладная {created.InvoiceNumber}: позиций {created.TotalItems}, сумма {created.TotalAmount:N2} ₽");

                if (afterAction == "print")
                {
                    PrintService.PrintInvoice(created);
                }
                else if (afterAction == "pdf")
                {
                    using var dlg = new SaveFileDialog
                    {
                        Filter = "Документ PDF (*.pdf)|*.pdf",
                        FileName = $"{created.InvoiceNumber}_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
                    };
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        PrintService.ExportInvoiceToPdf(created, dlg.FileName);
                        MessageBox.Show($"Накладная {created.InvoiceNumber} сохранена в PDF:\n{dlg.FileName}",
                            "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                else
                {
                    MessageBox.Show($"Накладная {created.InvoiceNumber} успешно проведена.", "Готово",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка проведения накладной",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}