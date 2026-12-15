using System.Collections.Generic;
using System.Text;

/// <summary>
/// Bảng chữ đọc từ UI_Localization.csv: dòng đầu là "key, zh-Hant, en, vi, ja, ko, zh-Hans",
/// mỗi dòng sau là một khoá. Hỗ trợ ô có ngoặc kép, dấu phẩy, xuống dòng và BOM UTF-8.
/// </summary>
public sealed class LocalizationTable
{
    private readonly List<string> _languages = new List<string>();
    private readonly Dictionary<string, string[]> _rows = new Dictionary<string, string[]>();

    /// <summary>Các mã ngôn ngữ theo thứ tự cột.</summary>
    public IReadOnlyList<string> Languages => _languages;

    public IEnumerable<string> Keys => _rows.Keys;

    public int IndexOf(string language) => _languages.IndexOf(language);

    /// <summary>Lấy chữ của <paramref name="key"/> ở ngôn ngữ <paramref name="language"/>. Ô trống coi như không có.</summary>
    public bool TryGet(string key, string language, out string value)
    {
        value = null;
        int col = IndexOf(language);
        if (col < 0 || key == null || !_rows.TryGetValue(key, out string[] cells) || col >= cells.Length)
            return false;
        value = cells[col];
        return !string.IsNullOrEmpty(value);
    }

    /// <summary>Thay lần lượt từng "%s" bằng các giá trị trong <paramref name="args"/>.</summary>
    public static string ApplyArgs(string template, string[] args)
    {
        if (template == null || args == null || args.Length == 0)
            return template;
        var sb = new StringBuilder(template.Length + 16);
        int argIndex = 0;
        for (int i = 0; i < template.Length; i++)
        {
            if (template[i] == '%' && i + 1 < template.Length && template[i + 1] == 's' && argIndex < args.Length)
            {
                sb.Append(args[argIndex++]);
                i++;
            }
            else
            {
                sb.Append(template[i]);
            }
        }
        return sb.ToString();
    }

    public bool ContainsKey(string key) => key != null && _rows.ContainsKey(key);

    /// <summary>
    /// Thêm các khoá của <paramref name="other"/> (khớp cột theo mã ngôn ngữ). Khoá đã có thì GIỮ bản này,
    /// trả về danh sách khoá trùng để báo.
    /// </summary>
    public List<string> Merge(LocalizationTable other)
    {
        var duplicates = new List<string>();
        if (other == null)
            return duplicates;
        foreach (KeyValuePair<string, string[]> row in other._rows)
        {
            if (_rows.ContainsKey(row.Key))
            {
                duplicates.Add(row.Key);
                continue;
            }
            var cells = new string[_languages.Count];
            for (int c = 0; c < cells.Length; c++)
            {
                int src = other._languages.IndexOf(_languages[c]);
                cells[c] = src >= 0 && src < row.Value.Length ? row.Value[src] : string.Empty;
            }
            _rows[row.Key] = cells;
        }
        return duplicates;
    }

    public static LocalizationTable Parse(string csv)
    {
        var table = new LocalizationTable();
        List<List<string>> rows = ParseCsv(csv ?? string.Empty);
        if (rows.Count == 0)
            return table;

        List<string> header = rows[0];
        for (int c = 1; c < header.Count; c++)
            table._languages.Add(header[c].Trim());

        for (int r = 1; r < rows.Count; r++)
        {
            List<string> row = rows[r];
            if (row.Count == 0 || string.IsNullOrWhiteSpace(row[0]))
                continue;
            var cells = new string[table._languages.Count];
            for (int c = 0; c < cells.Length; c++)
                cells[c] = c + 1 < row.Count ? row[c + 1] : string.Empty;
            table._rows[row[0].Trim()] = cells;
        }
        return table;
    }

    private static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool inQuotes = false;
        int start = text.Length > 0 && text[0] == '﻿' ? 1 : 0; // bỏ BOM

        for (int i = start; i < text.Length; i++)
        {
            char ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else inQuotes = false;
                }
                else
                {
                    cell.Append(ch);
                }
                continue;
            }

            switch (ch)
            {
                case '"':
                    inQuotes = true;
                    break;
                case ',':
                    row.Add(cell.ToString());
                    cell.Clear();
                    break;
                case '\r':
                    break; // dòng Windows "\r\n": bỏ \r, xử lý ở \n
                case '\n':
                    row.Add(cell.ToString());
                    cell.Clear();
                    rows.Add(row);
                    row = new List<string>();
                    break;
                default:
                    cell.Append(ch);
                    break;
            }
        }

        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }
        return rows;
    }
}
