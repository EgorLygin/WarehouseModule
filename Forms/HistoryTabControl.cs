using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms;

public class HistoryTabControl : UserControl
{
    private readonly OperationRepository _operationRepo = new();
    private readonly Action _onDataChanged;

    private readonly DateTimePicker _dtpFrom;
    private readonly DateTimePicker _dtpTo;
    private readonly ComboBox _cmbType;
    private readonly DataGridView _grid;
    private readonly Label _lblSummary;

    public HistoryTabControl(Action onDataChanged)
    {
        _onDataChanged = onDataChanged;
        Dock = DockStyle.Fill;

        // ===== ПАНЕЛЬ ФИЛЬТРОВ =====
        var filterPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(8, 8, 8, 6)
        };

        var lblFrom = new Label { Text = "С:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
        _dtpFrom = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 115,
            Value = DateTime.Today.AddMonths(-1),
            Margin = new Padding(0, 2, 10, 2)
        };

        var lblTo = new Label { Text = "По:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
        _dtpTo = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 115,
            Value = DateTime.Today,
            Margin = new Padding(0, 2, 10, 2)
        };

        var lblType = new Label { Text = "Тип:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) };
        _cmbType = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 130,
            Margin = new Padding(0, 2, 10, 2)
        };
        _cmbType.Items.AddRange(new object[] { "Все", "Приход", "Расход", "Списание" });
        _cmbType.SelectedIndex = 0;

        var btnApply = new Button
        {
            Text = "Показать",
            AutoSize = true,
            MinimumSize = new Size(95, 28),
            Margin = new Padding(0, 1, 8, 1)
        };
        btnApply.Click += (_, _) => LoadOperations();

        filterPanel.Controls.AddRange(new Control[]
        {
            lblFrom, _dtpFrom, lblTo, _dtpTo, lblType, _cmbType, btnApply
        });

        // Кнопка отмены (сторно) — ТОЛЬКО для администратора
        if (CurrentSession.IsAdmin)
        {
            var sep = new Label { Text = "|", AutoSize = true, Margin = new Padding(4, 6, 8, 0), ForeColor = Color.Gray };
            var btnCancelOp = new Button
            {
                Text = "Отменить операцию (сторно)",
                AutoSize = true,
                MinimumSize = new Size(195, 28),
                BackColor = Color.FromArgb(255, 236, 236),
                UseVisualStyleBackColor = false,
                Margin = new Padding(0, 1, 0, 1)
            };
            btnCancelOp.Click += BtnCancelOp_Click;
            filterPanel.Controls.AddRange(new Control[] { sep, btnCancelOp });
        }

        // ===== ТАБЛИЦА ОПЕРАЦИЙ =====
        _grid = new DataGridView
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
        ConfigureColumns();
        _grid.DataBindingComplete += (_, _) => ApplyRowColors();

        // ===== НИЖНЯЯ СВОДКА =====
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
        Controls.Add(filterPanel);
        Controls.Add(summaryPanel);

        LoadOperations();
    }

    private void ConfigureColumns()
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.Id),
            HeaderText = "№",
            FillWeight = 35,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.CreatedAt),
            HeaderText = "Дата и время",
            FillWeight = 95,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "dd.MM.yyyy HH:mm" }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.OperationType),
            HeaderText = "Тип",
            FillWeight = 65,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.ProductSku),
            HeaderText = "Артикул",
            FillWeight = 65
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.ProductName),
            HeaderText = "Товар",
            FillWeight = 150
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.QuantityDelta),
            HeaderText = "Изменение",
            FillWeight = 65,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "+0;-0;0", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.UnitPrice),
            HeaderText = "Цена, ₽",
            FillWeight = 70,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.SupplierName),
            HeaderText = "Поставщик",
            FillWeight = 100
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.UserFullName),
            HeaderText = "Сотрудник",
            FillWeight = 110
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(StockOperation.Comment),
            HeaderText = "Комментарий",
            FillWeight = 130
        });
    }

    public void LoadOperations()
    {
        if (_dtpFrom.Value.Date > _dtpTo.Value.Date)
        {
            MessageBox.Show("Начальная дата не может быть больше конечной.", "Фильтр дат", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string? opType = _cmbType.SelectedItem?.ToString();
        var ops = _operationRepo.GetOperations(_dtpFrom.Value.Date, _dtpTo.Value.Date, opType);

        _grid.DataSource = null;
        _grid.DataSource = ops;

        int totalIn = ops.Where(o => o.QuantityDelta > 0).Sum(o => o.QuantityDelta);
        int totalOut = ops.Where(o => o.QuantityDelta < 0).Sum(o => -o.QuantityDelta);

        _lblSummary.Text = $"Операций найдено: {ops.Count}   |   Приход: +{totalIn} ед.   |   Расход и списание: −{totalOut} ед.";
    }

    private void ApplyRowColors()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.DataBoundItem is not StockOperation op)
                continue;

            row.DefaultCellStyle.BackColor = op.OperationType switch
            {
                "Приход" => Color.FromArgb(236, 250, 240),
                "Расход" => Color.FromArgb(236, 244, 255),
                "Списание" => Color.FromArgb(255, 238, 238),
                _ => Color.White
            };
        }
    }

    private void BtnCancelOp_Click(object? sender, EventArgs e)
    {
        if (_grid.CurrentRow?.DataBoundItem is not StockOperation op)
        {
            MessageBox.Show("Выберите операцию в таблице.", "Нет выбора", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (CurrentSession.CurrentUser is null)
            return;

        var confirm = MessageBox.Show(
            $"Отменить операцию № {op.Id} ({op.OperationType}: {op.ProductName}, {op.QuantityDelta:+0;-0;0})?\nОстаток товара будет пересчитан обратно.",
            "Подтверждение сторно",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            _operationRepo.CancelOperation(op.Id, CurrentSession.CurrentUser.Id);
            LoadOperations();
            _onDataChanged();
            MessageBox.Show("Операция отменена, остаток товара скорректирован.", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка отмены операции", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}