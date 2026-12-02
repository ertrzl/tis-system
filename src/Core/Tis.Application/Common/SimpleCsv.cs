using System.Text;

namespace Tis.Application.Common;

// Kiçik CSV oxuyucu (kurs səviyyəsi, kənar paket yoxdur). Dəstəklədikləri:
//  - ayırıcı vergül VƏ YA nöqtəli vergül (Azərbaycan/Türk Excel-i nöqtəli vergül yazır): ilk sətirə baxıb seçir;
//  - dırnaq içində ayırıcı və sətir sonu, "" ilə dırnaq qaçırma;
//  - UTF-8 BOM (Excel "CSV UTF-8" yazanda əlavə edir) və boş sətirlər.
public static class SimpleCsv
{
    public static List<string[]> Parse(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var text = reader.ReadToEnd();

        var firstLine = text.Split('\n', 2)[0];
        var delimiter = firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';' : ',';

        var rows = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') inQuotes = false;
                else field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == delimiter) { fields.Add(field.ToString().Trim()); field.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                EndRow();
            }
            else field.Append(c);
        }

        EndRow(); // faylın sonunda sətir sonu olmaya bilər
        return rows;

        void EndRow()
        {
            fields.Add(field.ToString().Trim());
            field.Clear();

            // tam boş sətir atılır
            if (fields.Any(f => f.Length > 0))
                rows.Add(fields.ToArray());

            fields = new List<string>();
        }
    }
}
