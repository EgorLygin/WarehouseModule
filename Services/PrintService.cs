using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Drawing.Printing;
using System.Globalization;
using WarehouseModule.Models;
using Color = System.Drawing.Color;
using PdfColors = QuestPDF.Helpers.Colors;
using PdfDocument = QuestPDF.Fluent.Document;
using PdfPageSizes = QuestPDF.Helpers.PageSizes;

namespace WarehouseModule.Services
{
    public static class PrintService
    {
        static PrintService()
        {
            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.UseSystemFonts = true;
        }

        // =========================================================================
        // 1. Прямая печать любой таблицы DataGridView (отчёты, инвентаризация)
        // =========================================================================
        public static void PrintDataGridView(
            DataGridView grid,
            string title,
            string subtitle,
            string summary,
            bool landscape = true)
        {
            var cols = grid.Columns
                .Cast<DataGridViewColumn>()
                .Where(c => c.Visible)
                .OrderBy(c => c.DisplayIndex)
                .ToList();

            if (cols.Count == 0 || grid.Rows.Count == 0)
            {
                MessageBox.Show("Нет данных для печати.", "Печать",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var rowsData = new List<string[]>();
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.IsNewRow) continue;
                rowsData.Add(cols.Select(c => row.Cells[c.Index].Value?.ToString() ?? string.Empty).ToArray());
            }

            string[] headers = cols.Select(c => c.HeaderText).ToArray();
            float[] weights = cols.Select(c => c.FillWeight > 0 ? c.FillWeight : 100f).ToArray();

            PrintTableDocument(title, subtitle, headers, weights, rowsData, summary, null, landscape);
        }

        // =========================================================================
        // 2. Прямая печать приходной / расходной накладной (многостраничная)
        // =========================================================================
        public static void PrintInvoice(Invoice invoice)
        {
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            bool isIncoming = invoice.InvoiceType == "Приход";

            string title = isIncoming
                ? $"ПРИХОДНАЯ НАКЛАДНАЯ № {invoice.InvoiceNumber}"
                : $"РАСХОДНАЯ НАКЛАДНАЯ № {invoice.InvoiceNumber}";

            string party = isIncoming
                ? $"Поставщик: {(string.IsNullOrWhiteSpace(invoice.SupplierName) ? "не указан" : invoice.SupplierName)}"
                : $"Получатель / отдел: {(string.IsNullOrWhiteSpace(invoice.Recipient) ? "не указан" : invoice.Recipient)}";

            string subtitle =
                $"Дата: {invoice.CreatedAt.ToString("dd.MM.yyyy HH:mm", culture)}   |   {party}   |   Оформил: {invoice.OperatorRole}";
            if (!string.IsNullOrWhiteSpace(invoice.Comment))
                subtitle += $"\nПримечание: {invoice.Comment}";

            string[] headers = ["№", "Артикул", "Наименование", "Ед.", "Кол-во", "Цена, ₽", "Сумма, ₽"];
            float[] weights = [45f, 95f, 260f, 55f, 70f, 95f, 105f];

            var rows = new List<string[]>(invoice.Lines.Count);
            int totalQty = 0;
            for (int i = 0; i < invoice.Lines.Count; i++)
            {
                InvoiceLine line = invoice.Lines[i];
                totalQty += line.Quantity;
                rows.Add(
                [
                    (i + 1).ToString(),
                    line.ProductSku,
                    line.ProductName,
                    line.Unit,
                    line.Quantity.ToString(),
                    line.UnitPrice.ToString("N2", culture),
                    line.LineTotal.ToString("N2", culture)
                ]);
            }

            string summary =
                $"Итого позиций: {invoice.Lines.Count}   |   Всего единиц: {totalQty}   |   Итого к учёту: {invoice.TotalAmount.ToString("N2", culture)} ₽";

            string signatures = isIncoming
                ? "Сдал (поставщик): _______________________          Принял (склад): _______________________"
                : "Отпустил (склад): _______________________          Получил: _______________________";

            PrintTableDocument(title, subtitle, headers, weights, rows, summary, signatures, landscape: false);
        }

        // =========================================================================
        // 3. Экспорт приходной / расходной накладной в PDF (QuestPDF)
        // =========================================================================
        public static void ExportInvoiceToPdf(Invoice invoice, string filePath)
        {
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            bool isIncoming = invoice.InvoiceType == "Приход";

            string title = isIncoming
                ? $"ПРИХОДНАЯ НАКЛАДНАЯ № {invoice.InvoiceNumber}"
                : $"РАСХОДНАЯ НАКЛАДНАЯ № {invoice.InvoiceNumber}";

            string party = isIncoming
                ? $"Поставщик: {(string.IsNullOrWhiteSpace(invoice.SupplierName) ? "не указан" : invoice.SupplierName)}"
                : $"Получатель / отдел: {(string.IsNullOrWhiteSpace(invoice.Recipient) ? "не указан" : invoice.Recipient)}";

            int totalQty = invoice.Lines.Sum(l => l.Quantity);

            PdfDocument.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PdfPageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(9.5f).FontColor(PdfColors.Black));

                    page.Header().Column(col =>
                    {
                        col.Item().Text(title).FontSize(14).Bold();
                        col.Item().PaddingTop(3).Text($"Дата: {invoice.CreatedAt.ToString("dd.MM.yyyy HH:mm", culture)}   |   Оформил: {invoice.OperatorRole}");
                        col.Item().PaddingTop(2).Text(party);
                        if (!string.IsNullOrWhiteSpace(invoice.Comment))
                            col.Item().PaddingTop(2).Text($"Примечание: {invoice.Comment}").FontColor(PdfColors.Grey.Darken2);
                        col.Item().PaddingTop(5).LineHorizontal(0.8f).LineColor(PdfColors.Grey.Medium);
                    });

                    page.Content().PaddingVertical(8).Column(col =>
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(28);
                                c.RelativeColumn(1.2f);
                                c.RelativeColumn(3.3f);
                                c.ConstantColumn(36);
                                c.ConstantColumn(48);
                                c.RelativeColumn(1.1f);
                                c.RelativeColumn(1.2f);
                            });

                            string[] hdrs = ["№", "Артикул", "Наименование", "Ед.", "Кол-во", "Цена, ₽", "Сумма, ₽"];
                            table.Header(h =>
                            {
                                foreach (string text in hdrs)
                                {
                                    h.Cell()
                                     .Background("#E3EEF8")
                                     .Border(0.5f)
                                     .BorderColor("#7F8C8D")
                                     .Padding(4)
                                     .Text(text)
                                     .SemiBold();
                                }
                            });

                            for (int i = 0; i < invoice.Lines.Count; i++)
                            {
                                InvoiceLine l = invoice.Lines[i];
                                string bg = i % 2 == 1 ? "#F9FBFD" : "#FFFFFF";
                                string[] vals =
                                [
                                    (i + 1).ToString(),
                                    l.ProductSku,
                                    l.ProductName,
                                    l.Unit,
                                    l.Quantity.ToString(),
                                    l.UnitPrice.ToString("N2", culture),
                                    l.LineTotal.ToString("N2", culture)
                                ];

                                foreach (string v in vals)
                                {
                                    table.Cell()
                                         .Background(bg)
                                         .Border(0.5f)
                                         .BorderColor("#CCCCCC")
                                         .Padding(4)
                                         .Text(v);
                                }
                            }
                        });

                        col.Item().PaddingTop(10).Text(
                            $"Итого позиций: {invoice.Lines.Count}   |   Всего единиц: {totalQty}   |   Общая сумма: {invoice.TotalAmount.ToString("N2", culture)} ₽")
                            .FontSize(10.5f).Bold();

                        string sig = isIncoming
                            ? "Сдал (поставщик): _______________________        Принял (склад): _______________________"
                            : "Отпустил (склад): _______________________        Получил: _______________________";
                        col.Item().PaddingTop(22).Text(sig).FontSize(10);
                    });

                    page.Footer().AlignCenter().Text(t =>
                    {
                        t.Span("Программный модуль «Склад»   |   Страница ");
                        t.CurrentPageNumber();
                        t.Span(" из ");
                        t.TotalPages();
                    });
                });
            }).GeneratePdf(filePath);
        }
        // =========================================================================
        // 4. Прямая печать заявки на закупку по критическим остаткам
        // =========================================================================
        public static void PrintPurchaseRequest(List<Product> lowStockProducts, string actorRole, bool showMoney)
        {
            if (lowStockProducts == null || lowStockProducts.Count == 0)
            {
                MessageBox.Show("Товаров с критическим остатком нет — заявка на закупку не требуется.",
                    "Заявка на закупку", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var culture = CultureInfo.GetCultureInfo("ru-RU");
            string docNumber = $"ЗЗ-{DateTime.Now:yyyyMMdd-HHmm}";
            string title = $"ЗАЯВКА НА ЗАКУПКУ ТОВАРОВ № {docNumber}";
            string subtitle =
                $"Дата формирования: {DateTime.Now.ToString("dd.MM.yyyy HH:mm", culture)}   |   Ответственный: {actorRole}   |   Основание: критические остатки склада";

            string[] headers = showMoney
                ? ["№", "Артикул", "Наименование", "Категория", "Ед.", "Остаток", "Мин.", "К заказу", "Цена, ₽", "Сумма, ₽"]
                : ["№", "Артикул", "Наименование", "Категория", "Ед.", "Остаток", "Мин.", "К заказу"];

            float[] weights = showMoney
                ? [38f, 85f, 210f, 125f, 45f, 65f, 55f, 70f, 90f, 105f]
                : [40f, 95f, 250f, 150f, 50f, 75f, 65f, 85f];

            var rows = new List<string[]>(lowStockProducts.Count);
            int totalToOrder = 0;
            decimal totalCost = 0;

            for (int i = 0; i < lowStockProducts.Count; i++)
            {
                Product p = lowStockProducts[i];
                int toOrder = Math.Max(1, 2 * p.MinQuantity - p.Quantity);
                decimal cost = toOrder * p.Price;
                totalToOrder += toOrder;
                totalCost += cost;

                if (showMoney)
                {
                    rows.Add(
                    [
                        (i + 1).ToString(),
                        p.Sku,
                        p.Name,
                        p.CategoryName,
                        p.Unit,
                        p.Quantity.ToString(),
                        p.MinQuantity.ToString(),
                        toOrder.ToString(),
                        p.Price.ToString("N2", culture),
                        cost.ToString("N2", culture)
                    ]);
                }
                else
                {
                    rows.Add(
                    [
                        (i + 1).ToString(),
                        p.Sku,
                        p.Name,
                        p.CategoryName,
                        p.Unit,
                        p.Quantity.ToString(),
                        p.MinQuantity.ToString(),
                        toOrder.ToString()
                    ]);
                }
            }

            string summary = showMoney
                ? $"Позиций к закупке: {lowStockProducts.Count}   |   Всего к заказу: {totalToOrder} ед.   |   Ориентировочный бюджет: {totalCost.ToString("N2", culture)} ₽"
                : $"Позиций к закупке: {lowStockProducts.Count}   |   Всего к заказу: {totalToOrder} ед.";

            string signatures =
                "Составил: _______________________          Утвердил (руководитель): _______________________";

            PrintTableDocument(title, subtitle, headers, weights, rows, summary, signatures, landscape: true);
        }

        // =========================================================================
        // 5. Экспорт заявки на закупку в PDF (QuestPDF)
        // =========================================================================
        public static void ExportPurchaseRequestToPdf(
            List<Product> lowStockProducts,
            string actorRole,
            bool showMoney,
            string filePath)
        {
            if (lowStockProducts == null || lowStockProducts.Count == 0)
                throw new InvalidOperationException("Нет позиций с критическим остатком для формирования заявки.");

            var culture = CultureInfo.GetCultureInfo("ru-RU");
            string docNumber = $"ЗЗ-{DateTime.Now:yyyyMMdd-HHmm}";
            string title = $"ЗАЯВКА НА ЗАКУПКУ ТОВАРОВ № {docNumber}";
            string subtitle =
                $"Дата формирования: {DateTime.Now.ToString("dd.MM.yyyy HH:mm", culture)}   |   Ответственный: {actorRole}   |   Основание: критические остатки склада";

            int totalToOrder = 0;
            decimal totalCost = 0;

            var prepared = new List<(int Num, Product Prod, int ToOrder, decimal Cost)>(lowStockProducts.Count);
            for (int i = 0; i < lowStockProducts.Count; i++)
            {
                Product p = lowStockProducts[i];
                int toOrder = Math.Max(1, 2 * p.MinQuantity - p.Quantity);
                decimal cost = toOrder * p.Price;
                totalToOrder += toOrder;
                totalCost += cost;
                prepared.Add((i + 1, p, toOrder, cost));
            }

            string summary = showMoney
                ? $"Позиций к закупке: {lowStockProducts.Count}   |   Всего к заказу: {totalToOrder} ед.   |   Ориентировочный бюджет: {totalCost.ToString("N2", culture)} ₽"
                : $"Позиций к закупке: {lowStockProducts.Count}   |   Всего к заказу: {totalToOrder} ед.";

            PdfDocument.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PdfPageSizes.A4.Landscape());
                    page.Margin(1.4f, Unit.Centimetre);
                    page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(9).FontColor(PdfColors.Black));

                    page.Header().Column(col =>
                    {
                        col.Item().Text(title).FontSize(14).Bold();
                        col.Item().PaddingTop(2).Text(subtitle).FontSize(9).FontColor(PdfColors.Grey.Darken2);
                        col.Item().PaddingTop(4).LineHorizontal(0.8f).LineColor(PdfColors.Grey.Lighten1);
                    });

                    page.Content().PaddingVertical(8).Column(col =>
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(26);
                                c.RelativeColumn(1.1f);
                                c.RelativeColumn(2.8f);
                                c.RelativeColumn(1.6f);
                                c.ConstantColumn(36);
                                c.ConstantColumn(52);
                                c.ConstantColumn(45);
                                c.ConstantColumn(58);
                                if (showMoney)
                                {
                                    c.RelativeColumn(1.1f);
                                    c.RelativeColumn(1.25f);
                                }
                            });

                            string[] hdrs = showMoney
                                ? ["№", "Артикул", "Наименование", "Категория", "Ед.", "Остаток", "Мин.", "К заказу", "Цена, ₽", "Сумма, ₽"]
                                : ["№", "Артикул", "Наименование", "Категория", "Ед.", "Остаток", "Мин.", "К заказу"];

                            table.Header(h =>
                            {
                                foreach (string text in hdrs)
                                {
                                    h.Cell()
                                     .Background("#E3EEF8")
                                     .Border(0.5f)
                                     .BorderColor("#7F8C8D")
                                     .Padding(4)
                                     .Text(text)
                                     .SemiBold();
                                }
                            });

                            for (int i = 0; i < prepared.Count; i++)
                            {
                                var item = prepared[i];
                                string bg = i % 2 == 1 ? "#F9FBFD" : "#FFFFFF";

                                List<string> vals =
                                [
                                    item.Num.ToString(),
                                    item.Prod.Sku,
                                    item.Prod.Name,
                                    item.Prod.CategoryName,
                                    item.Prod.Unit,
                                    item.Prod.Quantity.ToString(),
                                    item.Prod.MinQuantity.ToString(),
                                    item.ToOrder.ToString()
                                ];

                                if (showMoney)
                                {
                                    vals.Add(item.Prod.Price.ToString("N2", culture));
                                    vals.Add(item.Cost.ToString("N2", culture));
                                }

                                foreach (string v in vals)
                                {
                                    table.Cell()
                                         .Background(bg)
                                         .Border(0.5f)
                                         .BorderColor("#CCCCCC")
                                         .Padding(4)
                                         .Text(v);
                                }
                            }
                        });

                        col.Item().PaddingTop(10).Text(summary).FontSize(10).Bold();
                        col.Item().PaddingTop(22)
                            .Text("Составил: _______________________          Утвердил (руководитель): _______________________")
                            .FontSize(9.5f);
                    });

                    page.Footer().AlignCenter().Text(t =>
                    {
                        t.Span("Программный модуль «Склад»   |   Страница ");
                        t.CurrentPageNumber();
                        t.Span(" из ");
                        t.TotalPages();
                    });
                });
            }).GeneratePdf(filePath);
        }
        // =========================================================================
        // Внутренний движок многостраничной печати через PrintDocument
        // =========================================================================
        private static void PrintTableDocument(
            string title,
            string subtitle,
            string[] headers,
            float[] weights,
            List<string[]> rows,
            string summary,
            string? signatures,
            bool landscape)
        {
            using var printDoc = new PrintDocument();
            printDoc.DocumentName = title;
            printDoc.DefaultPageSettings.Landscape = landscape;
            printDoc.DefaultPageSettings.Margins = new Margins(45, 45, 50, 50);

            int currentRow = 0;
            int pageNumber = 1;
            bool footerPrinted = false;

            printDoc.BeginPrint += (_, _) =>
            {
                currentRow = 0;
                pageNumber = 1;
                footerPrinted = false;
            };

            printDoc.PrintPage += (_, e) =>
            {
                if (e.Graphics == null) return;
                Graphics g = e.Graphics;
                Rectangle bounds = e.MarginBounds;

                using var titleFont = new Font("Arial", 13f, FontStyle.Bold);
                using var subFont = new Font("Arial", 9f, FontStyle.Regular);
                using var hdrFont = new Font("Arial", 8.5f, FontStyle.Bold);
                using var cellFont = new Font("Arial", 8.5f, FontStyle.Regular);
                using var sumFont = new Font("Arial", 9.5f, FontStyle.Bold);
                using var hdrBrush = new SolidBrush(Color.FromArgb(227, 238, 248));
                using var altBrush = new SolidBrush(Color.FromArgb(248, 250, 252));
                using var borderPen = new Pen(Color.FromArgb(140, 140, 140), 0.7f);

                float y = bounds.Top;
                float totalWidth = bounds.Width;
                float sumWeights = weights.Sum();
                float[] colWidths = weights.Select(w => totalWidth * (w / sumWeights)).ToArray();

                // Шапка на первой странице
                if (pageNumber == 1)
                {
                    g.DrawString(title, titleFont, Brushes.Black, new RectangleF(bounds.Left, y, totalWidth, 26));
                    y += 26;

                    SizeF subSize = g.MeasureString(subtitle, subFont, (int)totalWidth);
                    g.DrawString(subtitle, subFont, Brushes.DimGray, new RectangleF(bounds.Left, y, totalWidth, subSize.Height + 4));
                    y += subSize.Height + 10;
                }
                else
                {
                    g.DrawString($"{title} (продолжение)", subFont, Brushes.DimGray, bounds.Left, y);
                    y += 20;
                }

                // Заголовки таблицы (повторяются на каждой странице)
                float headerHeight = 24f;
                float x = bounds.Left;
                var sfCell = new StringFormat
                {
                    Alignment = StringAlignment.Near,
                    LineAlignment = StringAlignment.Center,
                    Trimming = StringTrimming.EllipsisCharacter
                };

                for (int c = 0; c < headers.Length; c++)
                {
                    var rect = new RectangleF(x, y, colWidths[c], headerHeight);
                    g.FillRectangle(hdrBrush, rect);
                    g.DrawRectangle(borderPen, rect.X, rect.Y, rect.Width, rect.Height);
                    g.DrawString(headers[c], hdrFont, Brushes.Black,
                        new RectangleF(rect.X + 3, rect.Y, rect.Width - 6, rect.Height), sfCell);
                    x += colWidths[c];
                }
                y += headerHeight;

                // Строки таблицы
                float bottomLimit = bounds.Bottom - 26;
                while (currentRow < rows.Count)
                {
                    string[] rowVals = rows[currentRow];
                    float rowHeight = 20f;
                    for (int c = 0; c < headers.Length; c++)
                    {
                        SizeF sz = g.MeasureString(rowVals[c], cellFont, (int)Math.Max(20, colWidths[c] - 6));
                        if (sz.Height + 6 > rowHeight) rowHeight = sz.Height + 6;
                    }

                    if (y + rowHeight > bottomLimit)
                    {
                        DrawPageFooter(g, bounds, pageNumber, subFont);
                        pageNumber++;
                        e.HasMorePages = true;
                        return;
                    }

                    x = bounds.Left;
                    for (int c = 0; c < headers.Length; c++)
                    {
                        var rect = new RectangleF(x, y, colWidths[c], rowHeight);
                        if (currentRow % 2 == 1)
                            g.FillRectangle(altBrush, rect);
                        g.DrawRectangle(borderPen, rect.X, rect.Y, rect.Width, rect.Height);
                        g.DrawString(rowVals[c], cellFont, Brushes.Black,
                            new RectangleF(rect.X + 3, rect.Y + 2, rect.Width - 6, rect.Height - 4), sfCell);
                        x += colWidths[c];
                    }

                    y += rowHeight;
                    currentRow++;
                }

                // Итоги и подписи после последней строки
                if (!footerPrinted)
                {
                    float needed = string.IsNullOrWhiteSpace(signatures) ? 30f : 65f;
                    if (y + needed > bottomLimit)
                    {
                        DrawPageFooter(g, bounds, pageNumber, subFont);
                        pageNumber++;
                        e.HasMorePages = true;
                        return;
                    }

                    y += 10;
                    if (!string.IsNullOrWhiteSpace(summary))
                    {
                        g.DrawString(summary, sumFont, Brushes.Black, new RectangleF(bounds.Left, y, totalWidth, 24));
                        y += 28;
                    }
                    if (!string.IsNullOrWhiteSpace(signatures))
                    {
                        g.DrawString(signatures, subFont, Brushes.Black, new RectangleF(bounds.Left, y, totalWidth, 24));
                    }
                    footerPrinted = true;
                }

                DrawPageFooter(g, bounds, pageNumber, subFont);
                e.HasMorePages = false;
            };

            using var preview = new PrintPreviewDialog
            {
                Document = printDoc,
                WindowState = FormWindowState.Maximized,
                Text = $"Предпросмотр печати — {title}"
            };
            preview.ShowDialog();
        }

        private static void DrawPageFooter(Graphics g, Rectangle bounds, int pageNumber, Font font)
        {
            string footer = $"Программный модуль «Склад»   |   Страница {pageNumber}";
            SizeF sz = g.MeasureString(footer, font);
            g.DrawString(footer, font, Brushes.DimGray, bounds.Left + (bounds.Width - sz.Width) / 2f, bounds.Bottom - 16);
        }
    }
}