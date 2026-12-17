using System.Text;

namespace Plumgen.GameFiles.Templates;

/// <summary>reads csv rows with quoted fields, escaped quotes and embedded line breaks.</summary>
internal static class CsvReader
{
    public static List<string[]> ReadRows(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var value = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    value.Append('"'); // "" inside quotes is one quote
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    value.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                row.Add(value.ToString());
                value.Clear();
            }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++; // windows line break: \r\n
                }
                EndRow();
            }
            else
            {
                value.Append(c);
            }
        }
        if (value.Length > 0 || row.Count > 0)
        {
            EndRow(); // last row without a line break after it
        }
        return rows;

        void EndRow()
        {
            row.Add(value.ToString());
            value.Clear();
            if (row.Count > 1 || row[0].Length > 0) // skip empty lines
            {
                rows.Add([.. row]);
            }
            row.Clear();
        }
    }
}
