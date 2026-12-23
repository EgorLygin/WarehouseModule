using System.Globalization;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms
{
    public class ReportsTabControl : UserControl
    {
        private readonly CatalogRepository _catalogRepo = new();
        private readonly OperationRepository _operationRepo = new();
        private readonly AuditRepository _auditRepo = new();

        private readonly ComboBox _cmbReportType = new();
        private readonly Label _lblFrom = new();
        private readonly DateTimePicker _dtpFrom = new();
        private readonly Label _lblTo = new();
        private readonly DateTimePicker _dtpTo = new();

        private readonly Button _btnBuild = new();
        private readonly Button _btnPrintReport = new();
        private readonly Button _btnExportCsv = new();
        private readonly Button _btnExportXlsx = new();
        private readonly Button _btnExportPdf = new();
        private readonly Button _btnPurchaseRequest = new();
        private readonly ContextMenuStrip _purchaseMenu = new();

        private readonly DataGridView _grid = new();
        private readonly Label _lblSummary = new();

        private string _currentTitle = "Отчёт";
        private string _currentSubtitle = string.Empty;
        private string _currentFilePrefix = "Sklad_Otchet";

        public ReportsTabControl()
        {
            Dock = DockStyle.Fill;
            BuildUi();
            GenerateReport();
        }

        private bool IsPeriodReport => _cmbReportType.SelectedIndex >= 2;
        private string CurrentActorRole => CurrentSession.CurrentUser?.RoleDisplayName ?? "Пользователь";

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

            var topPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            _cmbReportType.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbReportType.Width = 260;
            _cmbReportType.Items.AddRange(
            [
                "Ведомость текущих остатков",
                "Список товаров к дозакупке",
                "Оборот за период (все операции)",
                "Отчёт по приходам за период",
                "Отчёт по расходам за период",
                "Отчёт по списаниям за период"
            ]);
            _cmbReportType.SelectedIndex = 0;
            _cmbReportType.SelectedIndexChanged += (_, _) =>
            {
                UpdatePeriodControls();
                GenerateReport();
            };

            _lblFrom.Text = "С:";
            _lblFrom.AutoSize = true;
            _lblFrom.Padding = new Padding(8, 6, 2, 0);

            _dtpFrom.Format = DateTimePickerFormat.Short;
            _dtpFrom.Width = 110;
            _dtpFrom.Value = DateTime.Today.AddMonths(-1);

            _lblTo.Text = "По:";
            _lblTo.AutoSize = true;
            _lblTo.Padding = new Padding(6, 6, 2, 0);

            _dtpTo.Format = DateTimePickerFormat.Short;
            _dtpTo.Width = 110;
            _dtpTo.Value = DateTime.Today;

            _btnBuild.Text = "Сформировать";
            _btnBuild.AutoSize = true;
            _btnBuild.Padding = new Padding(8, 3, 8, 3);
            _btnBuild.Click += (_, _) => GenerateReport();

            _btnPrintReport.Text = "Печать отчёта";
            _btnPrintReport.AutoSize = true;
            _btnPrintReport.Padding = new Padding(8, 3, 8, 3);
            _btnPrintReport.BackColor = Color.FromArgb(227, 238, 255);
            _btnPrintReport.Click += BtnPrintReport_Click;

            _btnExportCsv.Text = "CSV";
            _btnExportCsv.AutoSize = true;
            _btnExportCsv.Padding = new Padding(8, 3, 8, 3);
            _btnExportCsv.BackColor = Color.AliceBlue;
            _btnExportCsv.Click += (_, _) => ExportReport("csv");

            _btnExportXlsx.Text = "Excel (.xlsx)";
            _btnExportXlsx.AutoSize = true;
            _btnExportXlsx.Padding = new Padding(8, 3, 8, 3);
            _btnExportXlsx.BackColor = Color.Honeydew;
            _btnExportXlsx.Click += (_, _) => ExportReport("xlsx");

            _btnExportPdf.Text = "PDF (.pdf)";
            _btnExportPdf.AutoSize = true;
            _btnExportPdf.Padding = new Padding(8, 3, 8, 3);
            _btnExportPdf.BackColor = Color.MistyRose;
            _btnExportPdf.Click += (_, _) => ExportReport("pdf");

            _purchaseMenu.Items.Add("Предпросмотр и печать заявки", null, (_, _) => HandlePurchaseRequest(asPdf: false));
            _purchaseMenu.Items.Add("Сохранить заявку в PDF (.pdf)", null, (_, _) => HandlePurchaseRequest(asPdf: true));

            _btnPurchaseRequest.Text = "Заявка на закупку ▾";
            _btnPurchaseRequest.AutoSize = true;
            _btnPurchaseRequest.Padding = new Padding(8, 3, 8, 3);
            _btnPurchaseRequest.BackColor = Color.FromArgb(255, 246, 214);
            _btnPurchaseRequest.Click += (_, _) =>
                _purchaseMenu.Show(_btnPurchaseRequest, new Point(0, _btnPurchaseRequest.Height));

            topPanel.Controls.AddRange(
            [
                new Label { Text = "Вид отчёта:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) },
                _cmbReportType,
                _lblFrom, _dtpFrom,
                _lblTo, _dtpTo,
                _btnBuild,
                _btnPrintReport,
                _btnExportCsv,
                _btnExportXlsx,
                _btnExportPdf,
                _btnPurchaseRequest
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

            _lblSummary.Dock = DockStyle.Fill;
            _lblSummary.AutoSize = true;
            _lblSummary.Font = new Font(Font, FontStyle.Bold);
            _lblSummary.Padding = new Padding(0, 8, 0, 0);

            root.Controls.Add(topPanel, 0, 0);
            root.Controls.Add(_grid, 0, 1);
            root.Controls.Add(_lblSummary, 0, 2);
            Controls.Add(root);

            UpdatePeriodControls();
        }

        private void UpdatePeriodControls()
        {
            bool showPeriod = IsPeriodReport;
            _lblFrom.Enabled = showPeriod;
            _dtpFrom.Enabled = showPeriod;
            _lblTo.Enabled = showPeriod;
            _dtpTo.Enabled = showPeriod;
        }

        public void LoadReport() => GenerateReport();
        public void RefreshReport() => GenerateReport();

        public void GenerateReport()
        {
            bool showMoney = CurrentSession.IsAdmin;
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            string generatedAt = $"Сформирован: {DateTime.Now.ToString("dd.MM.yyyy HH:mm", culture)}   |   Роль: {CurrentActorRole}";

            _grid.Columns.Clear();
            _grid.Rows.Clear();

            int reportIdx = _cmbReportType.SelectedIndex;

            if (reportIdx == 0)
            {
                BuildStockBalancesReport(showMoney, culture, generatedAt);
            }
            else if (reportIdx == 1)
            {
                BuildLowStockReport(showMoney, culture, generatedAt);
            }
            else
            {
                DateTime from = _dtpFrom.Value.Date;
                DateTime to = _dtpTo.Value.Date;
                if (from > to)
                {
                    MessageBox.Show("Дата начала периода не может быть позже даты окончания.", "Проверка периода",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string? opFilter = reportIdx switch
                {
                    3 => "Приход",
                    4 => "Расход",
                    5 => "Списание",
                    _ => "Все"
                };

                BuildOperationsReport(opFilter, from, to, showMoney, culture, generatedAt);
            }
        }

        private void BuildStockBalancesReport(bool showMoney, CultureInfo culture, string generatedAt)
        {
            _currentTitle = "Ведомость текущих остатков на складе";
            _currentSubtitle = generatedAt;
            _currentFilePrefix = "Sklad_Ostatki";

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sku", HeaderText = "Артикул", FillWeight = 90 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Наименование", FillWeight = 210 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Категория", FillWeight = 140 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Quantity", HeaderText = "Остаток", FillWeight = 75 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Unit", HeaderText = "Ед.", FillWeight = 55 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Location", HeaderText = "Ячейка", FillWeight = 100 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Price", HeaderText = "Цена, ₽", FillWeight = 95, Visible = showMoney });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Сумма, ₽", FillWeight = 110, Visible = showMoney });

            List<Product> products = _catalogRepo.GetProducts();
            int totalQty = 0;
            decimal totalSum = 0;

            foreach (Product p in products)
            {
                decimal rowSum = p.Price * p.Quantity;
                totalQty += p.Quantity;
                totalSum += rowSum;

                int idx = _grid.Rows.Add(
                    p.Sku, p.Name, p.CategoryName, p.Quantity, p.Unit, p.Location,
                    p.Price.ToString("N2", culture),
                    rowSum.ToString("N2", culture));

                if (p.Quantity == 0)
                    _grid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(255, 224, 224);
                else if (p.Quantity <= p.MinQuantity)
                    _grid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(255, 249, 214);
            }

            _lblSummary.Text = showMoney
                ? $"Позиций в ведомости: {products.Count}  |  Всего единиц: {totalQty}  |  Общая стоимость склада: {totalSum.ToString("N2", culture)} ₽"
                : $"Позиций в ведомости: {products.Count}  |  Всего единиц: {totalQty}";
        }

        private void BuildLowStockReport(bool showMoney, CultureInfo culture, string generatedAt)
        {
            _currentTitle = "Список товаров с критическим остатком (к дозакупке)";
            _currentSubtitle = generatedAt;
            _currentFilePrefix = "Sklad_Dozakupka";

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sku", HeaderText = "Артикул", FillWeight = 90 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Наименование", FillWeight = 210 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Категория", FillWeight = 140 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Quantity", HeaderText = "Остаток", FillWeight = 75 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MinQty", HeaderText = "Мин. порог", FillWeight = 80 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ToOrder", HeaderText = "К заказу", FillWeight = 80 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Price", HeaderText = "Цена, ₽", FillWeight = 95, Visible = showMoney });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "OrderCost", HeaderText = "Ориент. сумма, ₽", FillWeight = 115, Visible = showMoney });

            List<Product> lowProducts = _catalogRepo.GetProducts(onlyLowStock: true);
            int totalOrderQty = 0;
            decimal totalOrderSum = 0;

            foreach (Product p in lowProducts)
            {
                int toOrder = Math.Max(1, 2 * p.MinQuantity - p.Quantity);
                decimal orderCost = toOrder * p.Price;
                totalOrderQty += toOrder;
                totalOrderSum += orderCost;

                _grid.Rows.Add(
                    p.Sku, p.Name, p.CategoryName, p.Quantity, p.MinQuantity, toOrder,
                    p.Price.ToString("N2", culture),
                    orderCost.ToString("N2", culture));
            }

            _lblSummary.Text = showMoney
                ? $"Критических позиций: {lowProducts.Count}  |  Рекомендуется заказать: {totalOrderQty} ед.  |  Ориентировочная сумма: {totalOrderSum.ToString("N2", culture)} ₽"
                : $"Критических позиций: {lowProducts.Count}  |  Рекомендуется заказать: {totalOrderQty} ед.";
        }

        private void BuildOperationsReport(string? opType, DateTime from, DateTime to, bool showMoney, CultureInfo culture, string generatedAt)
        {
            string periodText = $"Период: с {from:dd.MM.yyyy} по {to:dd.MM.yyyy}";
            (_currentTitle, _currentFilePrefix) = opType switch
            {
                "Приход" => ("Отчёт по приходам товаров", "Sklad_Prihody"),
                "Расход" => ("Отчёт по расходам (отгрузкам) товаров", "Sklad_Rashody"),
                "Списание" => ("Отчёт по списаниям товаров", "Sklad_Spisaniya"),
                _ => ("Отчёт по обороту склада (все операции)", "Sklad_Oborot")
            };
            _currentSubtitle = $"{periodText}   |   {generatedAt}";

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "№", FillWeight = 50 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CreatedAt", HeaderText = "Дата и время", FillWeight = 125 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "OperationType", HeaderText = "Тип", FillWeight = 85 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sku", HeaderText = "Артикул", FillWeight = 85 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductName", HeaderText = "Товар", FillWeight = 185 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Qty", HeaderText = "Кол-во", FillWeight = 75 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "UnitPrice", HeaderText = "Цена, ₽", FillWeight = 90, Visible = showMoney });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalSum", HeaderText = "Сумма, ₽", FillWeight = 100, Visible = showMoney });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Supplier", HeaderText = "Поставщик", FillWeight = 130 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "OperatorRole", HeaderText = "Роль", FillWeight = 125 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Comment", HeaderText = "Комментарий", FillWeight = 150 });

            List<StockOperation> ops = _operationRepo.GetOperations(from, to, opType);
            int totalUnits = 0;
            int totalIn = 0;
            int totalOut = 0;
            decimal totalMoney = 0;

            foreach (StockOperation op in ops)
            {
                int absQty = Math.Abs(op.QuantityDelta);
                decimal opSum = absQty * op.UnitPrice;
                totalUnits += absQty;
                totalMoney += opSum;
                if (op.QuantityDelta >= 0) totalIn += op.QuantityDelta;
                else totalOut += absQty;

                string qtyDisplay = opType == "Все"
                    ? (op.QuantityDelta >= 0 ? $"+{op.QuantityDelta}" : op.QuantityDelta.ToString())
                    : absQty.ToString();

                int idx = _grid.Rows.Add(
                    op.Id,
                    op.CreatedAt.ToString("dd.MM.yyyy HH:mm:ss", culture),
                    op.OperationType,
                    op.ProductSku,
                    op.ProductName,
                    qtyDisplay,
                    op.UnitPrice.ToString("N2", culture),
                    opSum.ToString("N2", culture),
                    string.IsNullOrWhiteSpace(op.SupplierName) ? "—" : op.SupplierName,
                    op.OperatorRole,
                    op.Comment);

                if (op.OperationType == "Списание")
                    _grid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(255, 232, 232);
                else if (op.OperationType == "Расход")
                    _grid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(255, 248, 235);
            }

            if (opType == "Все")
            {
                _lblSummary.Text = showMoney
                    ? $"Операций: {ops.Count}  |  Приход: +{totalIn} ед.  |  Расход/списание: −{totalOut} ед.  |  Общий оборот: {totalMoney.ToString("N2", culture)} ₽"
                    : $"Операций: {ops.Count}  |  Приход: +{totalIn} ед.  |  Расход/списание: −{totalOut} ед.";
            }
            else
            {
                _lblSummary.Text = showMoney
                    ? $"Операций ({opType}): {ops.Count}  |  Всего единиц: {totalUnits}  |  Общая сумма: {totalMoney.ToString("N2", culture)} ₽"
                    : $"Операций ({opType}): {ops.Count}  |  Всего единиц: {totalUnits}";
            }
        }

        private void BtnPrintReport_Click(object? sender, EventArgs e)
        {
            if (_grid.Rows.Count == 0)
            {
                MessageBox.Show("В текущем отчёте нет данных для печати.", "Печать отчёта",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                PrintService.PrintDataGridView(_grid, _currentTitle, _currentSubtitle, _lblSummary.Text, landscape: true);
                _auditRepo.Log(CurrentActorRole, "Печать отчёта", $"Отправлен на предпросмотр/печать отчёт «{_currentTitle}»");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось подготовить отчёт к печати:\n{ex.Message}", "Ошибка печати",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void HandlePurchaseRequest(bool asPdf)
        {
            List<Product> lowProducts = _catalogRepo.GetProducts(onlyLowStock: true);
            if (lowProducts.Count == 0)
            {
                MessageBox.Show("Товаров с критическим остатком не обнаружено — заявка на закупку не требуется.",
                    "Заявка на закупку", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool showMoney = CurrentSession.IsAdmin;

            try
            {
                if (!asPdf)
                {
                    PrintService.PrintPurchaseRequest(lowProducts, CurrentActorRole, showMoney);
                    _auditRepo.Log(CurrentActorRole, "Печать заявки на закупку",
                        $"Сформирована печатная заявка на закупку ({lowProducts.Count} поз.)");
                }
                else
                {
                    using var dlg = new SaveFileDialog
                    {
                        Filter = "Документ PDF (*.pdf)|*.pdf",
                        FileName = $"Zayavka_Zakupka_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
                    };

                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        PrintService.ExportPurchaseRequestToPdf(lowProducts, CurrentActorRole, showMoney, dlg.FileName);
                        _auditRepo.Log(CurrentActorRole, "Экспорт заявки на закупку (PDF)",
                            $"Заявка ({lowProducts.Count} поз.) сохранена в файл: {Path.GetFileName(dlg.FileName)}");

                        MessageBox.Show($"Заявка на закупку сохранена в PDF:\n{dlg.FileName}", "Готово",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось сформировать заявку на закупку:\n{ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExportReport(string format)
        {
            if (_grid.Rows.Count == 0)
            {
                MessageBox.Show("В текущем отчёте нет данных для экспорта.", "Экспорт отчёта",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            (string filter, string ext, string label) = format switch
            {
                "xlsx" => ("Книга Excel (*.xlsx)|*.xlsx", "xlsx", "Excel (XLSX)"),
                "pdf" => ("Документ PDF (*.pdf)|*.pdf", "pdf", "PDF"),
                _ => ("Файл CSV (*.csv)|*.csv", "csv", "CSV")
            };

            using var dlg = new SaveFileDialog
            {
                Filter = filter,
                FileName = $"{_currentFilePrefix}_{DateTime.Now:yyyyMMdd_HHmm}.{ext}"
            };

            if (dlg.ShowDialog() != DialogResult.OK) return;

            try
            {
                switch (format)
                {
                    case "xlsx":
                        ReportExportService.ExportToXlsx(_grid, dlg.FileName, _currentTitle, _currentSubtitle, _lblSummary.Text);
                        break;
                    case "pdf":
                        ReportExportService.ExportToPdf(_grid, dlg.FileName, _currentTitle, _currentSubtitle, _lblSummary.Text);
                        break;
                    default:
                        ReportExportService.ExportToCsv(_grid, dlg.FileName);
                        break;
                }

                _auditRepo.Log(CurrentActorRole, $"Экспорт отчёта ({label})",
                    $"Отчёт «{_currentTitle}» сохранён в файл: {Path.GetFileName(dlg.FileName)}");

                MessageBox.Show($"Отчёт успешно сохранён:\n{dlg.FileName}", "Экспорт завершён",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось экспортировать отчёт:\n{ex.Message}", "Ошибка экспорта",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}