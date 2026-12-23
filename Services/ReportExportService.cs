using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Text;
using PdfColors = QuestPDF.Helpers.Colors;
using PdfDocument = QuestPDF.Fluent.Document;
using PdfPageSizes = QuestPDF.Helpers.PageSizes;

namespace WarehouseModule.Services
{
    public static class ReportExportService
    {
        static ReportExportService()
        {
            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.UseSystemFonts = true;
        }

        private static List<DataGridViewColumn> GetVisibleColumns(DataGridView grid)
        {
            return grid.Columns
                .Cast<DataGridViewColumn>()
                .Where(c => c.Visible)
                .OrderBy(c => c.DisplayIndex)
                .ToList();
        }

        public static void ExportToCsv(DataGridView grid, string filePath)
        {
            var cols = GetVisibleColumns(grid);
            var sb = new StringBuilder();

            sb.AppendLine(string.Join(";", cols.Select(c => EscapeCsv(c.HeaderText))));

            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.IsNewRow) continue;
                var values = cols.Select(c => EscapeCsv(row.Cells[c.Index].Value?.ToString() ?? string.Empty));
                sb.AppendLine(string.Join(";", values));
            }

            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        public static void ExportToXlsx(DataGridView grid, string filePath, string reportTitle, string subtitle, string summary)
        {
            var cols = GetVisibleColumns(grid);
            if (cols.Count == 0)
                throw new InvalidOperationException("Нет видимых столбцов для экспорта.");

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Отчёт");

            // Заголовок и дата формирования
            ws.Cell(1, 1).Value = reportTitle;
            ws.Range(1, 1, 1, cols.Count).Merge();
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 1).Style.Font.FontSize = 14;

            ws.Cell(2, 1).Value = subtitle;
            ws.Range(2, 1, 2, cols.Count).Merge();
            ws.Cell(2, 1).Style.Font.Italic = true;
            ws.Cell(2, 1).Style.Font.FontColor = XLColor.DimGray;

            int headerRow = 4;
            for (int c = 0; c < cols.Count; c++)
            {
                var cell = ws.Cell(headerRow, c + 1);
                cell.Value = cols[c].HeaderText;
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#D9E8F5");
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }

            int currentRow = headerRow + 1;
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.IsNewRow) continue;
                for (int c = 0; c < cols.Count; c++)
                {
                    var cell = ws.Cell(currentRow, c + 1);
                    object? raw = row.Cells[cols[c].Index].Value;
                    string text = raw?.ToString() ?? string.Empty;

                    if (raw is int intVal)
                        cell.Value = intVal;
                    else if (raw is decimal decVal)
                        cell.Value = decVal;
                    else
                        cell.Value = text;

                    cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                }
                currentRow++;
            }

            if (!string.IsNullOrWhiteSpace(summary))
            {
                currentRow++;
                ws.Cell(currentRow, 1).Value = summary;
                ws.Range(currentRow, 1, currentRow, cols.Count).Merge();
                ws.Cell(currentRow, 1).Style.Font.Bold = true;
            }

            ws.Columns().AdjustToContents();
            wb.SaveAs(filePath);
        }

        public static void ExportToPdf(DataGridView grid, string filePath, string reportTitle, string subtitle, string summary)
        {
            var cols = GetVisibleColumns(grid);
            if (cols.Count == 0)
                throw new InvalidOperationException("Нет видимых столбцов для экспорта.");

            var rowsData = new List<string[]>();
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.IsNewRow) continue;
                rowsData.Add(cols.Select(c => row.Cells[c.Index].Value?.ToString() ?? string.Empty).ToArray());
            }

            PdfDocument.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PdfPageSizes.A4.Landscape());
                    page.Margin(1.4f, Unit.Centimetre);
                    page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(9).FontColor(PdfColors.Black));

                    page.Header().Column(headerCol =>
                    {
                        headerCol.Item().Text(reportTitle).FontSize(14).Bold();
                        headerCol.Item().PaddingTop(2).Text(subtitle).FontSize(9).FontColor(PdfColors.Grey.Darken2);
                        headerCol.Item().PaddingTop(4).LineHorizontal(0.8f).LineColor(PdfColors.Grey.Lighten1);
                    });

                    page.Content().PaddingVertical(8).Column(contentCol =>
                    {
                        contentCol.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                foreach (var col in cols)
                                {
                                    float weight = col.FillWeight > 0 ? col.FillWeight : 100f;
                                    columns.RelativeColumn(weight);
                                }
                            });

                            table.Header(header =>
                            {
                                foreach (var col in cols)
                                {
                                    header.Cell()
                                        .Background("#E3EEF8")
                                        .Border(0.5f)
                                        .BorderColor("#7F8C8D")
                                        .Padding(4)
                                        .Text(col.HeaderText)
                                        .SemiBold();
                                }
                            });

                            for (int r = 0; r < rowsData.Count; r++)
                            {
                                string bg = r % 2 == 1 ? "#F9FBFD" : "#FFFFFF";
                                foreach (string val in rowsData[r])
                                {
                                    table.Cell()
                                        .Background(bg)
                                        .Border(0.5f)
                                        .BorderColor("#CCCCCC")
                                        .Padding(4)
                                        .Text(val);
                                }
                            }
                        });

                        if (!string.IsNullOrWhiteSpace(summary))
                        {
                            contentCol.Item()
                                .PaddingTop(10)
                                .Text(summary)
                                .FontSize(10)
                                .SemiBold();
                        }
                    });

                    page.Footer().AlignCenter().Text(text =>
                    {
                        text.Span("Программный модуль «Склад»   |   Страница ");
                        text.CurrentPageNumber();
                        text.Span(" из ");
                        text.TotalPages();
                    });
                });
            }).GeneratePdf(filePath);
        }

        private static string EscapeCsv(string value)
        {
            if (value.Contains(';') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
                return $"\"{value.Replace("\"", "\"\"")}\"";
            return value;
        }
    }
}