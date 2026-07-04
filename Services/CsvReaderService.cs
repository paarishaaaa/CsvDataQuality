using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
namespace CsvDataQuality.Services;
public sealed class CsvReaderService{
    public IReadOnlyList<IReadOnlyDictionary<string, string>> ReadRows(string filePath){
        ValidateFile(filePath);
        var config = new CsvConfiguration(CultureInfo.InvariantCulture){
            HasHeaderRecord = true,
            TrimOptions = TrimOptions.Trim,
            MissingFieldFound = null,
            BadDataFound = null,
        };
        using var reader = new StreamReader(filePath);
        using var csv = new CsvReader(reader, config);
        if (!csv.Read() || !csv.ReadHeader()){
            throw new InvalidDataException($"CSV file has no header row: '{filePath}'.");
        }
        var headers = NormalizeHeaders(csv.HeaderRecord ?? Array.Empty<string>());
        var rows = new List<IReadOnlyDictionary<string, string>>();
        while (csv.Read()){
            var row = new Dictionary<string, string>(headers.Count, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < headers.Count; i++){
                row[headers[i]] = csv.TryGetField<string>(i, out var value) ? value ?? string.Empty : string.Empty;
            }
            rows.Add(row);
        }
        return rows;
    }
    // Used for lightweight header-only operations (validation, preview, etc.)
    public IReadOnlyList<string> ReadHeaders(string filePath){
        ValidateFile(filePath);

        var config = new CsvConfiguration(CultureInfo.InvariantCulture){
            HasHeaderRecord = true,
            TrimOptions = TrimOptions.Trim,
        };
        using var reader = new StreamReader(filePath);
        using var csv = new CsvReader(reader, config);
        if (!csv.Read() || !csv.ReadHeader()){
            throw new InvalidDataException($"CSV file has no header row: '{filePath}'.");
        }

        return NormalizeHeaders(csv.HeaderRecord ?? Array.Empty<string>());
    }

    private static void ValidateFile(string filePath){
        if (string.IsNullOrWhiteSpace(filePath)){
            throw new ArgumentException("File path must not be null or whitespace.", nameof(filePath));
        }
        if (!File.Exists(filePath)){
            throw new FileNotFoundException($"CSV file not found: '{filePath}'.", filePath);
        }
        var info = new FileInfo(filePath);
        if (info.Length == 0){
            throw new InvalidDataException($"CSV file is empty: '{filePath}'.");
        }
    }
    private static IReadOnlyList<string> NormalizeHeaders(IEnumerable<string> rawHeaders){
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var raw in rawHeaders){
            var name = (raw ?? string.Empty).Trim();
            if (name.Length == 0){
                name = "Column";
            }
            if (seen.TryGetValue(name, out var count)){
                seen[name] = count + 1;
                name = $"{name}_{count + 1}";
            }
            else{
                seen[name] = 1;
            }

            result.Add(name);
        }

        return result;
    }
}
