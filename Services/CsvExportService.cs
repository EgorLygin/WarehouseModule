using System.Text;

namespace WarehouseModule.Services;

public static class CsvExportService
{
    public static void ExportDataGridView(DataGridView grid, string filePath)
    {
        var sb = new StringBuilder();

        var visibleColumns = grid.Columns
            .Cast<DataGridViewColumn>()
            .Where(c => c.Visible)
            .OrderBy(c => c.DisplayIndex)
            .ToList();

        sb.AppendLine(string.Join(";", visibleColumns.Select(c => EscapeCsv(c.HeaderText))));

        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;

            var values = visibleColumns.Select(col =>
            {
                var val = row.Cells[col.Index].FormattedValue?.ToString() ?? string.Empty;
                return EscapeCsv(val);
            });

            sb.AppendLine(string.Join(";", values));
        }

        // UTF-8 с BOM, чтобы Excel сразу корректно открывал кириллицу
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(';') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}