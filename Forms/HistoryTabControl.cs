using System.Globalization;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms
{
    public class HistoryTabControl : UserControl
    {
        private readonly OperationRepository _operationRepo = new();
        private readonly InvoiceRepository _invoiceRepo = new();
        private readonly AuditRepository _auditRepo = new();
        private readonly Action? _onDataChanged;

        private readonly DateTimePicker _dtpFrom = new();
        private readonly DateTimePicker _dtpTo = new();
        private readonly ComboBox _cmbType = new();
        private readonly Button _btnShow = new();
        private readonly Button _btnPrintInvoice = new();
        private readonly Button _btnPdfInvoice = new();
        private readonly Button _btnCancelOp = new();
        private readonly DataGridView _grid = new();
        private readonly Label _lblSummary = new();

        public event EventHandler? DataChanged;

        public HistoryTabControl()
        {
            Dock = DockStyle.Fill;
            BuildUi();
            LoadHistory();
        }

        public HistoryTabControl(Action? onDataChanged) : this()
        {
            _onDataChanged = onDataChanged;
        }

        public void LoadOperations() => LoadHistory();

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 3,
                ColumnCount = 1,
                Padding = new Padding(10)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var filterPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            _dtpFrom.Format = DateTimePickerFormat.Short;
            _dtpFrom.Width = 115;
            _dtpFrom.Value = DateTime.Today.AddMonths(-1);

            _dtpTo.Format = DateTimePickerFormat.Short;
            _dtpTo.Width = 115;
            _dtpTo.Value = DateTime.Today;

            _cmbType.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbType.Width = 135;
            _cmbType.Items.AddRange(["Все", "Приход", "Расход", "Списание"]);
            _cmbType.SelectedIndex = 0;

            _btnShow.Text = "Показать";
            _btnShow.AutoSize = true;
            _btnShow.Padding = new Padding(8, 3, 8, 3);
            _btnShow.Click += (_, _) => LoadHistory();

            _btnPrintInvoice.Text = "Печать накладной";
            _btnPrintInvoice.AutoSize = true;
            _btnPrintInvoice.Padding = new Padding(8, 3, 8, 3);
            _btnPrintInvoice.BackColor = Color.AliceBlue;
            _btnPrintInvoice.Click += (_, _) => HandleSelectedInvoice(asPdf: false);

            _btnPdfInvoice.Text = "Накладная в PDF";
            _btnPdfInvoice.AutoSize = true;
            _btnPdfInvoice.Padding = new Padding(8, 3, 8, 3);
            _btnPdfInvoice.BackColor = Color.Honeydew;
            _btnPdfInvoice.Click += (_, _) => HandleSelectedInvoice(asPdf: true);

            _btnCancelOp.Text = "Отменить операцию (сторно)";
            _btnCancelOp.AutoSize = true;
            _btnCancelOp.Padding = new Padding(8, 3, 8, 3);
            _btnCancelOp.BackColor = Color.MistyRose;
            _btnCancelOp.Visible = CurrentSession.IsAdmin;
            _btnCancelOp.Click += BtnCancelOp_Click;

            filterPanel.Controls.AddRange(
            [
                new Label { Text = "С:", AutoSize = true, Padding = new Padding(0, 6, 2, 0) },
                _dtpFrom,
                new Label { Text = "По:", AutoSize = true, Padding = new Padding(8, 6, 2, 0) },
                _dtpTo,
                new Label { Text = "Тип:", AutoSize = true, Padding = new Padding(8, 6, 2, 0) },
                _cmbType,
                _btnShow,
                _btnPrintInvoice,
                _btnPdfInvoice,
                _btnCancelOp
            ]);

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

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "№", FillWeight = 50 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "InvoiceNumber", HeaderText = "Накладная", FillWeight = 90 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CreatedAt", HeaderText = "Дата и время", FillWeight = 130 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "OperationType", HeaderText = "Тип", FillWeight = 80 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sku", HeaderText = "Артикул", FillWeight = 85 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductName", HeaderText = "Товар", FillWeight = 180 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Delta", HeaderText = "Изменение", FillWeight = 85 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "UnitPrice", HeaderText = "Цена, ₽", FillWeight = 95 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Supplier", HeaderText = "Поставщик", FillWeight = 130 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "OperatorRole", HeaderText = "Роль", FillWeight = 130 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Comment", HeaderText = "Комментарий", FillWeight = 160 });

            _lblSummary.Dock = DockStyle.Fill;
            _lblSummary.AutoSize = true;
            _lblSummary.Font = new Font(Font, FontStyle.Bold);
            _lblSummary.Padding = new Padding(0, 8, 0, 0);

            root.Controls.Add(filterPanel, 0, 0);
            root.Controls.Add(_grid, 0, 1);
            root.Controls.Add(_lblSummary, 0, 2);
            Controls.Add(root);
        }

        public void LoadHistory()
        {
            _btnCancelOp.Visible = CurrentSession.IsAdmin;

            DateTime from = _dtpFrom.Value.Date;
            DateTime to = _dtpTo.Value.Date;
            if (from > to)
            {
                MessageBox.Show("Дата начала периода не может быть позже даты окончания.", "Проверка периода",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string? opType = _cmbType.SelectedItem?.ToString();
            List<StockOperation> items = _operationRepo.GetOperations(from, to, opType);

            _grid.Rows.Clear();
            int totalIn = 0;
            int totalOut = 0;
            var culture = CultureInfo.GetCultureInfo("ru-RU");

            foreach (StockOperation op in items)
            {
                string deltaText = op.QuantityDelta >= 0 ? $"+{op.QuantityDelta}" : op.QuantityDelta.ToString();
                if (op.QuantityDelta >= 0) totalIn += op.QuantityDelta;
                else totalOut += Math.Abs(op.QuantityDelta);

                int rowIndex = _grid.Rows.Add(
                    op.Id,
                    string.IsNullOrWhiteSpace(op.InvoiceNumber) ? "—" : op.InvoiceNumber,
                    op.CreatedAt.ToString("dd.MM.yyyy HH:mm:ss", culture),
                    op.OperationType,
                    op.ProductSku,
                    op.ProductName,
                    deltaText,
                    op.UnitPrice.ToString("N2", culture),
                    string.IsNullOrWhiteSpace(op.SupplierName) ? "—" : op.SupplierName,
                    op.OperatorRole,
                    op.Comment
                );
                _grid.Rows[rowIndex].Tag = op;

                if (op.QuantityDelta < 0)
                    _grid.Rows[rowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 248, 235);
            }

            _lblSummary.Text =
                $"Операций найдено: {items.Count}  |  Приход: +{totalIn} ед.  |  Расход и списание: −{totalOut} ед.";
        }

        private void HandleSelectedInvoice(bool asPdf)
        {
            if (_grid.CurrentRow?.Tag is not StockOperation op)
            {
                MessageBox.Show("Выберите операцию в таблице.", "Печать накладной",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (op.OperationType == "Списание")
            {
                MessageBox.Show("Для операции «Списание» накладная не формируется (выберите «Приход» или «Расход»).",
                    "Накладная", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Invoice? invoice = op.InvoiceId.HasValue
                ? _invoiceRepo.GetInvoiceById(op.InvoiceId.Value)
                : new Invoice
                {
                    InvoiceNumber = (op.OperationType == "Приход" ? "ПН-ОП-" : "РН-ОП-") + op.Id.ToString("D5"),
                    InvoiceType = op.OperationType,
                    SupplierName = op.SupplierName,
                    Recipient = op.OperationType == "Расход" ? op.Comment : string.Empty,
                    OperatorRole = op.OperatorRole,
                    CreatedAt = op.CreatedAt,
                    Comment = op.Comment,
                    TotalItems = 1,
                    TotalAmount = Math.Abs(op.QuantityDelta) * op.UnitPrice,
                    Lines =
                    [
                        new InvoiceLine
                        {
                            ProductId = op.ProductId,
                            ProductSku = op.ProductSku,
                            ProductName = op.ProductName,
                            Unit = "шт.",
                            Quantity = Math.Abs(op.QuantityDelta),
                            UnitPrice = op.UnitPrice
                        }
                    ]
                };

            if (invoice == null)
            {
                MessageBox.Show("Не удалось загрузить данные накладной.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                if (!asPdf)
                {
                    PrintService.PrintInvoice(invoice);
                }
                else
                {
                    using var dlg = new SaveFileDialog
                    {
                        Filter = "Документ PDF (*.pdf)|*.pdf",
                        FileName = $"{invoice.InvoiceNumber}_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
                    };
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        PrintService.ExportInvoiceToPdf(invoice, dlg.FileName);
                        MessageBox.Show($"Накладная {invoice.InvoiceNumber} сохранена:\n{dlg.FileName}",
                            "Экспорт завершён", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка формирования накладной",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnCancelOp_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsAdmin)
            {
                MessageBox.Show("Отмена операций (сторно) доступна только администратору.", "Доступ ограничен",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_grid.CurrentRow?.Tag is not StockOperation op)
            {
                MessageBox.Show("Выберите операцию в таблице для отмены.", "Внимание",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"Отменить операцию №{op.Id} ({op.OperationType}, {op.ProductName}, изменение {op.QuantityDelta})?\n" +
                "Остаток товара на складе будет скорректирован, а запись удалена из журнала операций.",
                "Подтверждение сторно",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            try
            {
                _operationRepo.CancelOperation(op.Id);
                string actorRole = CurrentSession.CurrentUser?.RoleDisplayName ?? "Администратор";
                _auditRepo.Log(actorRole, "Сторно операции",
                    $"Отменена операция №{op.Id} ({op.OperationType}, товар «{op.ProductName}», дельта {op.QuantityDelta})");

                LoadHistory();
                DataChanged?.Invoke(this, EventArgs.Empty);
                _onDataChanged?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка сторно", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}