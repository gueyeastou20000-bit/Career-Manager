using System.Text;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Lecture d'un fichier CSV (RFC 4180) : séparateur « ; » ou « , » détecté sur l'en-tête,
/// champs entre guillemets, guillemets doublés, retours à la ligne dans un champ.
/// Les noms de colonnes sont insensibles à la casse.
/// </summary>
public sealed class CsvTable
{
    private readonly Dictionary<string, int> _columns;

    private CsvTable(IReadOnlyList<string> header, IReadOnlyList<CsvRow> rows)
    {
        Header = header;
        Rows = rows;
        _columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < header.Count; i++)
            _columns.TryAdd(header[i].Trim(), i);
    }

    public IReadOnlyList<string> Header { get; }

    public IReadOnlyList<CsvRow> Rows { get; }

    public bool HasColumn(string name) => _columns.ContainsKey(name);

    public string? Get(CsvRow row, string column)
    {
        if (!_columns.TryGetValue(column, out int index) || index >= row.Values.Count) return null;
        var value = row.Values[index].Trim();
        return value.Length == 0 ? null : value;
    }

    public static CsvTable Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        content = content.TrimStart('﻿');
        int firstLineEnd = content.IndexOfAny(new[] { '\r', '\n' });
        string firstLine = firstLineEnd < 0 ? content : content[..firstLineEnd];
        char separator = firstLine.Count(c => c == ';') >= firstLine.Count(c => c == ',') ? ';' : ',';

        var records = ReadRecords(content, separator);
        if (records.Count == 0) throw new FormatException("Le fichier CSV est vide.");

        var rows = records.Skip(1)
            .Where(r => r.Values.Any(v => !string.IsNullOrWhiteSpace(v)))
            .ToList();
        return new CsvTable(records[0].Values, rows);
    }

    private static List<CsvRow> ReadRecords(string content, char separator)
    {
        var records = new List<CsvRow>();
        var fields = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;
        int line = 1, recordLine = 1;

        for (int i = 0; i < content.Length; i++)
        {
            char c = content[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"') { field.Append('"'); i++; }
                    else quoted = false;
                }
                else
                {
                    if (c == '\n') line++;
                    field.Append(c);
                }
                continue;
            }

            if (c == '"' && field.Length == 0) quoted = true;
            else if (c == separator) { fields.Add(field.ToString()); field.Clear(); }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < content.Length && content[i + 1] == '\n') i++;
                fields.Add(field.ToString());
                field.Clear();
                records.Add(new CsvRow(recordLine, fields.ToList()));
                fields.Clear();
                line++;
                recordLine = line;
            }
            else field.Append(c);
        }

        if (quoted) throw new FormatException($"Guillemet non fermé (enregistrement commençant ligne {recordLine}).");
        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            records.Add(new CsvRow(recordLine, fields.ToList()));
        }
        return records;
    }
}

/// <summary>Enregistrement CSV et numéro de la ligne où il commence.</summary>
public sealed record CsvRow(int LineNumber, IReadOnlyList<string> Values);
