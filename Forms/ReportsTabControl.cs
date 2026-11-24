using System.Data;
using WarehouseModule.Data;
using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms;

public class ReportsTabControl : UserControl
{
    private readonly CatalogRepository _catalogRepo = new();
    private readonly OperationRepository _operationRepo = new();
    private readonly AuditRepository _auditRepo = new();

    private readonly ComboBox _cmbReportType;
    private readonly Label _lblFrom;
    private readonly DateTimePicker _dtpFrom;
    private readonly Label _lblTo;
    private readonly DateTimePicker _dtpTo;
    private readonly DataGridView _grid;
    private readonly Label _lblSummary;

    public ReportsTabControl()
    {
        Dock = DockStyle.Fill;

        var topPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(8, 8, 8, 6)
        };

        var lblReport = new Label { Text = "Вид отчёта:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
        _cmbReportType = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 270,
            Margin = new Padding(0, 2, 12, 2)
        };
        _cmbReportType.Items.AddRange(new object[]
        {
            "Ведомость текущих остатков",
            "Список товаров к закупке (ниже минимума)",
            "Оборот товаров за период"
        });
        _cmbReportType.SelectedIndex = 0;
        _cmbReportType.SelectedIndexChanged += (_, _) =>
        {
            TogglePeriodControls();
            GenerateReport();
        };

        _lblFrom = new Label { Text = "С:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
        _dtpFrom = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 115,
            Value = DateTime.Today.AddMonths(-1),
            Margin = new Padding(0, 2, 10, 2)
        };

        _lblTo = new Label { Text = "По:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
        _dtpTo = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 115,
            Value = DateTime.Today,
            Margin = new Padding(0, 2, 12, 2)
        };

        var btnBuild = new Button
        {
            Text = "Сформировать",
            AutoSize = true,
            MinimumSize = new Size(115, 28),
            Margin = new Padding(0, 1, 8, 1)
        };
        btnBuild.Click += (_, _) => GenerateReport();

        var btnExport = new Button
        {
            Text = "Экспорт в CSV (Excel)",
            AutoSize = true,
            MinimumSize = new Size(155, 28),
            BackColor = Color.FromArgb(226, 245, 233),
            UseVisualStyleBackColor = false,
            Margin = new Padding(0, 1, 0, 1)
        };
        btnExport.Click += BtnExport_Click;

        topPanel.Controls.AddRange(new Control[]
        {
            lblReport, _cmbReportType, _lblFrom, _dtpFrom, _lblTo, _dtpTo, btnBuild, btnExport
        });

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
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

        Controls.Add(_grid);
        Controls.Add(topPanel);
        Controls.Add(summaryPanel);

        TogglePeriodControls();
        GenerateReport();
    }

    private void TogglePeriodControls()
    {
        bool showPeriod = _cmbReportType.SelectedIndex == 2;
        _lblFrom.Visible = showPeriod;
        _dtpFrom.Visible = showPeriod;
        _lblTo.Visible = showPeriod;
        _dtpTo.Visible = showPeriod;
    }

    public void GenerateReport()
    {
        bool isAdmin = CurrentSession.IsAdmin;

        switch (_cmbReportType.SelectedIndex)
        {
            case 0:
                BuildStockBalanceReport(isAdmin);
                break;
            case 1:
                BuildProcurementReport(isAdmin);
                break;
            case 2:
                BuildTurnoverReport(isAdmin);
                break;
        }
    }

    private void BuildStockBalanceReport(bool isAdmin)
    {
        var products = _catalogRepo.GetProducts();
        var dt = new DataTable();
        dt.Columns.Add("Артикул");
        dt.Columns.Add("Наименование");
        dt.Columns.Add("Категория");
        dt.Columns.Add("Остаток", typeof(int));
        dt.Columns.Add("Ед.");
        dt.Columns.Add("Ячейка");
        if (isAdmin)
        {
            dt.Columns.Add("Цена, ₽", typeof(decimal));
            dt.Columns.Add("Сумма, ₽", typeof(decimal));
        }

        foreach (var p in products)
        {
            if (isAdmin)
                dt.Rows.Add(p.Sku, p.Name, p.CategoryName, p.Quantity, p.Unit, p.Location, p.Price, p.TotalValue);
            else
                dt.Rows.Add(p.Sku, p.Name, p.CategoryName, p.Quantity, p.Unit, p.Location);
        }

        _grid.DataSource = dt;
        FormatNumericColumns();

        int totalUnits = products.Sum(p => p.Quantity);
        decimal totalSum = products.Sum(p => p.TotalValue);

        _lblSummary.Text = isAdmin
            ? $"Позиций в ведомости: {products.Count}   |   Всего единиц: {totalUnits}   |   Общая стоимость склада: {totalSum:N2} ₽"
            : $"Позиций в ведомости: {products.Count}   |   Всего единиц на складе: {totalUnits}";
    }

    private void BuildProcurementReport(bool isAdmin)
    {
        var lowProducts = _catalogRepo.GetProducts(onlyLowStock: true);
        var dt = new DataTable();
        dt.Columns.Add("Артикул");
        dt.Columns.Add("Наименование");
        dt.Columns.Add("Категория");
        dt.Columns.Add("Текущий остаток", typeof(int));
        dt.Columns.Add("Мин. порог", typeof(int));
        dt.Columns.Add("Рекомендуемо докупить", typeof(int));
        if (isAdmin)
            dt.Columns.Add("Ориентировочная сумма, ₽", typeof(decimal));

        int totalToBuy = 0;
        decimal estimatedCost = 0;

        foreach (var p in lowProducts)
        {
            int toBuy = Math.Max(1, p.MinQuantity * 2 - p.Quantity);
            decimal cost = toBuy * p.Price;
            totalToBuy += toBuy;
            estimatedCost += cost;

            if (isAdmin)
                dt.Rows.Add(p.Sku, p.Name, p.CategoryName, p.Quantity, p.MinQuantity, toBuy, cost);
            else
                dt.Rows.Add(p.Sku, p.Name, p.CategoryName, p.Quantity, p.MinQuantity, toBuy);
        }

        _grid.DataSource = dt;
        FormatNumericColumns();

        _lblSummary.Text = isAdmin
            ? $"Позиций к закупке: {lowProducts.Count}   |   Рекомендуемо закупить: {totalToBuy} ед.   |   Бюджет закупки: {estimatedCost:N2} ₽"
            : $"Позиций к закупке: {lowProducts.Count}   |   Рекомендуемо закупить: {totalToBuy} ед.";
    }

    private void BuildTurnoverReport(bool isAdmin)
    {
        if (_dtpFrom.Value.Date > _dtpTo.Value.Date)
        {
            MessageBox.Show("Начальная дата не может быть больше конечной.", "Период отчёта", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var ops = _operationRepo.GetOperations(_dtpFrom.Value.Date, _dtpTo.Value.Date);
        var grouped = ops
            .GroupBy(o => new { o.ProductSku, o.ProductName })
            .OrderBy(g => g.Key.ProductName)
            .ToList();

        var dt = new DataTable();
        dt.Columns.Add("Артикул");
        dt.Columns.Add("Наименование");
        dt.Columns.Add("Приход, ед.", typeof(int));
        dt.Columns.Add("Расход, ед.", typeof(int));
        dt.Columns.Add("Списание, ед.", typeof(int));
        if (isAdmin)
        {
            dt.Columns.Add("Сумма прихода, ₽", typeof(decimal));
            dt.Columns.Add("Сумма расхода, ₽", typeof(decimal));
        }

        decimal sumInAll = 0;
        decimal sumOutAll = 0;

        foreach (var g in grouped)
        {
            int inQty = g.Where(x => x.OperationType == "Приход").Sum(x => x.QuantityDelta);
            int outQty = g.Where(x => x.OperationType == "Расход").Sum(x => -x.QuantityDelta);
            int writeOffQty = g.Where(x => x.OperationType == "Списание").Sum(x => -x.QuantityDelta);

            decimal inSum = g.Where(x => x.OperationType == "Приход").Sum(x => x.QuantityDelta * x.UnitPrice);
            decimal outSum = g.Where(x => x.OperationType != "Приход").Sum(x => -x.QuantityDelta * x.UnitPrice);
            sumInAll += inSum;
            sumOutAll += outSum;

            if (isAdmin)
                dt.Rows.Add(g.Key.ProductSku, g.Key.ProductName, inQty, outQty, writeOffQty, inSum, outSum);
            else
                dt.Rows.Add(g.Key.ProductSku, g.Key.ProductName, inQty, outQty, writeOffQty);
        }

        _grid.DataSource = dt;
        FormatNumericColumns();

        _lblSummary.Text = isAdmin
            ? $"Позиций в обороте: {grouped.Count}   |   Приход: {sumInAll:N2} ₽   |   Расход/списание: {sumOutAll:N2} ₽"
            : $"Позиций в обороте за период: {grouped.Count}   |   Всего операций: {ops.Count}";
    }

    private void FormatNumericColumns()
    {
        foreach (DataGridViewColumn col in _grid.Columns)
        {
            if (col.ValueType == typeof(decimal))
            {
                col.DefaultCellStyle.Format = "N2";
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            else if (col.ValueType == typeof(int))
            {
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
    }

    private void BtnExport_Click(object? sender, EventArgs e)
    {
        if (_grid.Rows.Count == 0)
        {
            MessageBox.Show("В отчёте нет данных для экспорта.", "Экспорт CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string safeName = _cmbReportType.SelectedIndex switch
        {
            0 => "Ostatki",
            1 => "Zakupka",
            _ => "Oborot"
        };

        using var sfd = new SaveFileDialog
        {
            Title = "Сохранить отчёт в CSV",
            Filter = "CSV-файлы (Excel) (*.csv)|*.csv",
            FileName = $"Sklad_{safeName}_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };

        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            CsvExportService.ExportDataGridView(_grid, sfd.FileName);
            _auditRepo.Log(CurrentSession.CurrentUser?.Id, "Экспорт отчёта", $"{_cmbReportType.SelectedItem} -> {Path.GetFileName(sfd.FileName)}");
            MessageBox.Show($"Отчёт успешно сохранён:\n{sfd.FileName}", "Экспорт завершён", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Ошибка сохранения файла:\n{ex.Message}", "Ошибка экспорта", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}