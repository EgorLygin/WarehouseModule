using System.Globalization;
using System.Media;
using WarehouseModule.Data;
using WarehouseModule.Models;
using WarehouseModule.Services;
using WarehouseModule.Utils;

namespace WarehouseModule.Forms
{
    public class InventoryTabControl : UserControl
    {
        private readonly CatalogRepository _catalogRepo = new();
        private readonly OperationRepository _operationRepo = new();
        private readonly AuditRepository _auditRepo = new();
        private readonly Action? _onDataChanged;

        private readonly TextBox _txtScanner = new();
        private readonly Button _btnScanAdd = new();
        private readonly Label _lblScanStatus = new();

        private readonly TextBox _txtFilter = new();
        private readonly Button _btnFillFromSystem = new();
        private readonly Button _btnReset = new();
        private readonly Button _btnApply = new();
        private readonly Button _btnPrintInv = new();
        private readonly Button _btnPdfInv = new();

        private readonly DataGridView _grid = new();
        private readonly Label _lblSummary = new();

        private List<Product> _allProducts = new();
        private readonly Dictionary<int, int?> _factValues = new();
        private bool _isUpdatingGrid;

        private string CurrentActorRole => CurrentSession.CurrentUser?.RoleDisplayName ?? "Пользователь";

        public InventoryTabControl(Action? onDataChanged = null)
        {
            _onDataChanged = onDataChanged;
            Dock = DockStyle.Fill;
            BuildUi();
            ReloadFromDatabase(resetCounts: true);
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 4,
                ColumnCount = 1,
                Padding = new Padding(10)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // 1. Панель сканера штрих-кодов / быстрого ввода артикула
            var grpScan = new GroupBox
            {
                Text = "Режим сканера штрих-кодов / быстрого подсчёта (ввод артикула + Enter = +1 к факту)",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(8),
                Margin = new Padding(0, 0, 0, 6)
            };
            var scanFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true
            };

            _txtScanner.Width = 240;
            _txtScanner.PlaceholderText = "Отсканируйте или введите артикул...";
            _txtScanner.KeyDown += TxtScanner_KeyDown;

            _btnScanAdd.Text = "+1 по артикулу";
            _btnScanAdd.AutoSize = true;
            _btnScanAdd.Padding = new Padding(8, 2, 8, 2);
            _btnScanAdd.BackColor = Color.AliceBlue;
            _btnScanAdd.Click += (_, _) => ProcessScanInput();

            _lblScanStatus.AutoSize = true;
            _lblScanStatus.Font = new Font(Font, FontStyle.Bold);
            _lblScanStatus.Padding = new Padding(10, 5, 0, 0);
            _lblScanStatus.ForeColor = Color.DimGray;
            _lblScanStatus.Text = "Готов к сканированию или ручному вводу в столбец «Факт».";

            scanFlow.Controls.AddRange(
            [
                new Label { Text = "Артикул / штрих-код:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) },
                _txtScanner,
                _btnScanAdd,
                _lblScanStatus
            ]);
            grpScan.Controls.Add(scanFlow);

            // 2. Панель управления инвентаризацией и печатью
            var actionsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            _txtFilter.Width = 210;
            _txtFilter.PlaceholderText = "Фильтр по названию, ячейке...";
            _txtFilter.TextChanged += (_, _) => RenderGrid();

            _btnFillFromSystem.Text = "Заполнить факт = учёт";
            _btnFillFromSystem.AutoSize = true;
            _btnFillFromSystem.Padding = new Padding(8, 3, 8, 3);
            _btnFillFromSystem.Click += BtnFillFromSystem_Click;

            _btnReset.Text = "Сбросить подсчёт";
            _btnReset.AutoSize = true;
            _btnReset.Padding = new Padding(8, 3, 8, 3);
            _btnReset.Click += (_, _) => ReloadFromDatabase(resetCounts: true);

            _btnApply.Text = "Завершить и выровнять остатки";
            _btnApply.AutoSize = true;
            _btnApply.Padding = new Padding(10, 3, 10, 3);
            _btnApply.BackColor = Color.Honeydew;
            _btnApply.Visible = CurrentSession.IsAdmin;
            _btnApply.Click += BtnApply_Click;

            _btnPrintInv.Text = "Печать ведомости (ИНВ-3)";
            _btnPrintInv.AutoSize = true;
            _btnPrintInv.Padding = new Padding(8, 3, 8, 3);
            _btnPrintInv.BackColor = Color.AliceBlue;
            _btnPrintInv.Click += (_, _) => PrintInventorySheet(asPdf: false);

            _btnPdfInv.Text = "Ведомость в PDF";
            _btnPdfInv.AutoSize = true;
            _btnPdfInv.Padding = new Padding(8, 3, 8, 3);
            _btnPdfInv.BackColor = Color.MistyRose;
            _btnPdfInv.Click += (_, _) => PrintInventorySheet(asPdf: true);

            actionsFlow.Controls.AddRange(
            [
                _txtFilter,
                _btnFillFromSystem,
                _btnReset,
                _btnApply,
                _btnPrintInv,
                _btnPdfInv
            ]);

            // 3. Таблица живой сверки
            _grid.Dock = DockStyle.Fill;
            _grid.ReadOnly = false;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.MultiSelect = false;
            _grid.AutoGenerateColumns = false;
            _grid.RowHeadersVisible = false;
            _grid.BackgroundColor = SystemColors.Window;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.CellEndEdit += Grid_CellEndEdit;
            _grid.DataError += (_, e) => { e.ThrowException = false; };

            bool showMoney = CurrentSession.IsAdmin;

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sku", HeaderText = "Артикул", FillWeight = 85, ReadOnly = true });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Наименование", FillWeight = 210, ReadOnly = true });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Location", HeaderText = "Ячейка", FillWeight = 85, ReadOnly = true });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Unit", HeaderText = "Ед.", FillWeight = 50, ReadOnly = true });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "SystemQty", HeaderText = "По учёту", FillWeight = 75, ReadOnly = true });

            var factCol = new DataGridViewTextBoxColumn
            {
                Name = "FactQty",
                HeaderText = "Факт (ввод)",
                FillWeight = 85,
                ReadOnly = false
            };
            factCol.DefaultCellStyle.BackColor = Color.FromArgb(255, 255, 236);
            factCol.DefaultCellStyle.Font = new Font(Font, FontStyle.Bold);
            _grid.Columns.Add(factCol);

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Delta", HeaderText = "Отклонение", FillWeight = 80, ReadOnly = true });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "DiscrepancySum", HeaderText = "Расхождение, ₽", FillWeight = 105, ReadOnly = true, Visible = showMoney });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Статус", FillWeight = 115, ReadOnly = true });

            // 4. Живая сводка внизу
            _lblSummary.Dock = DockStyle.Fill;
            _lblSummary.AutoSize = true;
            _lblSummary.Font = new Font(Font, FontStyle.Bold);
            _lblSummary.Padding = new Padding(0, 8, 0, 0);

            root.Controls.Add(grpScan, 0, 0);
            root.Controls.Add(actionsFlow, 0, 1);
            root.Controls.Add(_grid, 0, 2);
            root.Controls.Add(_lblSummary, 0, 3);
            Controls.Add(root);
        }

        public void ReloadFromDatabase(bool resetCounts = false)
        {
            _allProducts = _catalogRepo.GetProducts();

            if (resetCounts)
            {
                _factValues.Clear();
                _lblScanStatus.ForeColor = Color.DimGray;
                _lblScanStatus.Text = "Загружены актуальные остатки. Введите «Факт» или отсканируйте артикул.";
            }
            else
            {
                // Удаляем из словаря только те товары, которых больше нет в БД
                var existingIds = _allProducts.Select(p => p.Id).ToHashSet();
                foreach (int key in _factValues.Keys.Where(k => !existingIds.Contains(k)).ToList())
                    _factValues.Remove(key);
            }

            _btnApply.Visible = CurrentSession.IsAdmin;
            if (_grid.Columns["DiscrepancySum"] != null)
                _grid.Columns["DiscrepancySum"]!.Visible = CurrentSession.IsAdmin;

            RenderGrid();
        }

        private void RenderGrid()
        {
            _isUpdatingGrid = true;
            try
            {
                _grid.Rows.Clear();
                string filter = _txtFilter.Text.Trim();

                IEnumerable<Product> visible = _allProducts;
                if (!string.IsNullOrWhiteSpace(filter))
                {
                    visible = visible.Where(p =>
                        p.Sku.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                        p.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                        p.Location.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                        p.CategoryName.Contains(filter, StringComparison.OrdinalIgnoreCase));
                }

                foreach (Product p in visible)
                {
                    _factValues.TryGetValue(p.Id, out int? fact);
                    int idx = _grid.Rows.Add(
                        p.Sku,
                        p.Name,
                        p.Location,
                        p.Unit,
                        p.Quantity,
                        fact.HasValue ? fact.Value.ToString() : string.Empty,
                        string.Empty,
                        string.Empty,
                        string.Empty);

                    _grid.Rows[idx].Tag = p;
                    UpdateRowVisuals(_grid.Rows[idx]);
                }
            }
            finally
            {
                _isUpdatingGrid = false;
            }

            UpdateSummary();
        }

        private void UpdateRowVisuals(DataGridViewRow row)
        {
            if (row.Tag is not Product p) return;
            var culture = CultureInfo.GetCultureInfo("ru-RU");

            _factValues.TryGetValue(p.Id, out int? fact);
            row.Cells["FactQty"].Value = fact.HasValue ? fact.Value.ToString() : string.Empty;

            if (!fact.HasValue)
            {
                row.Cells["Delta"].Value = "—";
                row.Cells["DiscrepancySum"].Value = "—";
                row.Cells["Status"].Value = "Не проверено";
                row.DefaultCellStyle.BackColor = SystemColors.Window;
                row.Cells["FactQty"].Style.BackColor = Color.FromArgb(255, 255, 236);
                return;
            }

            int delta = fact.Value - p.Quantity;
            decimal diffMoney = delta * p.Price;

            row.Cells["Delta"].Value = delta > 0 ? $"+{delta}" : delta.ToString();
            row.Cells["DiscrepancySum"].Value = diffMoney > 0
                ? $"+{diffMoney.ToString("N2", culture)}"
                : diffMoney.ToString("N2", culture);

            if (delta == 0)
            {
                row.Cells["Status"].Value = "Совпадает";
                row.DefaultCellStyle.BackColor = Color.FromArgb(232, 248, 235);
            }
            else if (delta < 0)
            {
                row.Cells["Status"].Value = "Недостача";
                row.DefaultCellStyle.BackColor = Color.FromArgb(255, 226, 226);
            }
            else
            {
                row.Cells["Status"].Value = "Излишек";
                row.DefaultCellStyle.BackColor = Color.FromArgb(232, 243, 255);
            }

            row.Cells["FactQty"].Style.BackColor = row.DefaultCellStyle.BackColor;
        }

        private void UpdateSummary()
        {
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            int total = _allProducts.Count;
            int checkedCount = 0;
            int matchedCount = 0;
            int shortageUnits = 0;
            int surplusUnits = 0;
            decimal netDiffMoney = 0;

            foreach (Product p in _allProducts)
            {
                if (!_factValues.TryGetValue(p.Id, out int? fact) || !fact.HasValue)
                    continue;

                checkedCount++;
                int delta = fact.Value - p.Quantity;
                if (delta == 0)
                    matchedCount++;
                else if (delta < 0)
                    shortageUnits += Math.Abs(delta);
                else
                    surplusUnits += delta;

                netDiffMoney += delta * p.Price;
            }

            string baseText =
                $"Проверено: {checkedCount} из {total}  |  Совпадает: {matchedCount}  |  Недостача: −{shortageUnits} ед.  |  Излишек: +{surplusUnits} ед.";

            if (CurrentSession.IsAdmin)
            {
                string sign = netDiffMoney > 0 ? "+" : string.Empty;
                baseText += $"  |  Итог расхождений: {sign}{netDiffMoney.ToString("N2", culture)} ₽";
            }

            _lblSummary.Text = baseText;
        }

        private void Grid_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
        {
            if (_isUpdatingGrid || e.RowIndex < 0) return;
            if (_grid.Columns[e.ColumnIndex].Name != "FactQty") return;

            DataGridViewRow row = _grid.Rows[e.RowIndex];
            if (row.Tag is not Product p) return;

            string raw = row.Cells["FactQty"].Value?.ToString()?.Trim() ?? string.Empty;

            if (string.IsNullOrEmpty(raw))
            {
                _factValues[p.Id] = null;
            }
            else if (int.TryParse(raw, out int parsed) && parsed >= 0)
            {
                _factValues[p.Id] = parsed;
            }
            else
            {
                MessageBox.Show("Введите целое неотрицательное число (0 или больше).", "Некорректное значение",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            UpdateRowVisuals(row);
            UpdateSummary();
        }

        private void TxtScanner_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ProcessScanInput();
            }
        }

        private void ProcessScanInput()
        {
            string code = _txtScanner.Text.Trim();
            _txtScanner.Clear();
            _txtScanner.Focus();

            if (string.IsNullOrWhiteSpace(code)) return;

            Product? found = _allProducts.FirstOrDefault(p =>
                p.Sku.Equals(code, StringComparison.OrdinalIgnoreCase));

            if (found == null)
            {
                SystemSounds.Exclamation.Play();
                _lblScanStatus.ForeColor = Color.Firebrick;
                _lblScanStatus.Text = $"Артикул «{code}» не найден в базе склада.";
                return;
            }

            int nextVal = (_factValues.TryGetValue(found.Id, out int? curr) && curr.HasValue ? curr.Value : 0) + 1;
            _factValues[found.Id] = nextVal;

            // Если товар скрыт фильтром — сбрасываем фильтр, чтобы показать строку
            DataGridViewRow? targetRow = FindRowByProductId(found.Id);
            if (targetRow == null && !string.IsNullOrWhiteSpace(_txtFilter.Text))
            {
                _txtFilter.Clear();
                targetRow = FindRowByProductId(found.Id);
            }

            if (targetRow != null)
            {
                UpdateRowVisuals(targetRow);
                _grid.ClearSelection();
                targetRow.Selected = true;
                _grid.CurrentCell = targetRow.Cells["FactQty"];
                _grid.FirstDisplayedScrollingRowIndex = targetRow.Index;
            }

            UpdateSummary();
            SystemSounds.Asterisk.Play();
            _lblScanStatus.ForeColor = Color.DarkGreen;
            _lblScanStatus.Text = $"Отсканировано: {found.Sku} ({found.Name}) — факт: {nextVal} {found.Unit} (учёт: {found.Quantity})";
        }

        private DataGridViewRow? FindRowByProductId(int productId)
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.Tag is Product p && p.Id == productId)
                    return row;
            }
            return null;
        }

        private void BtnFillFromSystem_Click(object? sender, EventArgs e)
        {
            foreach (Product p in _allProducts)
            {
                if (!_factValues.TryGetValue(p.Id, out int? existing) || !existing.HasValue)
                    _factValues[p.Id] = p.Quantity;
            }
            RenderGrid();
            _lblScanStatus.ForeColor = Color.SteelBlue;
            _lblScanStatus.Text = "Непроверенные позиции заполнены по учётным остаткам. Измените только расхождения.";
        }

        private void BtnApply_Click(object? sender, EventArgs e)
        {
            if (!CurrentSession.IsAdmin)
            {
                MessageBox.Show("Выравнивание остатков по итогам инвентаризации доступно только администратору.",
                    "Доступ ограничен", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var adjustments = new List<(int ProductId, int FactQuantity, decimal UnitPrice)>();
            foreach (Product p in _allProducts)
            {
                if (_factValues.TryGetValue(p.Id, out int? fact) && fact.HasValue && fact.Value != p.Quantity)
                {
                    adjustments.Add((p.Id, fact.Value, p.Price));
                }
            }

            if (adjustments.Count == 0)
            {
                MessageBox.Show("Расхождений для выравнивания нет (либо фактические остатки не введены).",
                    "Инвентаризация", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"Обнаружено позиций с расхождениями: {adjustments.Count}.\n\n" +
                "Недостачи будут проведены как «Списание», а излишки — как «Приход» в одной транзакции.\n" +
                "Применить итоги инвентаризации к остаткам склада?",
                "Подтверждение инвентаризации",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            try
            {
                string dateLabel = $"Инвентаризация от {DateTime.Now:dd.MM.yyyy HH:mm}";
                var result = _operationRepo.ApplyInventoryAdjustments(adjustments, CurrentActorRole, dateLabel);

                _auditRepo.Log(CurrentActorRole, "Инвентаризация склада",
                    $"Выровнено позиций: {result.AdjustedCount}, излишки: +{result.SurplusUnits} ед., недостачи: −{result.ShortageUnits} ед.");

                MessageBox.Show(
                    $"Инвентаризация завершена успешно.\n\n" +
                    $"Скорректировано позиций: {result.AdjustedCount}\n" +
                    $"Оприходовано излишков: +{result.SurplusUnits} ед.\n" +
                    $"Списано недостач: −{result.ShortageUnits} ед.",
                    "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);

                ReloadFromDatabase(resetCounts: true);
                _onDataChanged?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при проведении инвентаризации:\n{ex.Message}",
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PrintInventorySheet(bool asPdf)
        {
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            string title = $"Инвентаризационная ведомость (ИНВ-3) от {DateTime.Now.ToString("dd.MM.yyyy", culture)}";
            string subtitle = $"Сформирована: {DateTime.Now.ToString("dd.MM.yyyy HH:mm", culture)}   |   Ответственный: {CurrentActorRole}";

            try
            {
                if (!asPdf)
                {
                    PrintService.PrintDataGridView(_grid, title, subtitle, _lblSummary.Text, landscape: true);
                }
                else
                {
                    using var dlg = new SaveFileDialog
                    {
                        Filter = "Документ PDF (*.pdf)|*.pdf",
                        FileName = $"INV3_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
                    };
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        ReportExportService.ExportToPdf(_grid, dlg.FileName, title, subtitle, _lblSummary.Text);
                        _auditRepo.Log(CurrentActorRole, "Экспорт ведомости ИНВ-3 (PDF)",
                            $"Ведомость сохранена в файл: {Path.GetFileName(dlg.FileName)}");
                        MessageBox.Show($"Ведомость сохранена в PDF:\n{dlg.FileName}", "Готово",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка печати ведомости", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}