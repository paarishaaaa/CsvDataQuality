using CsvDataQuality.Models;
namespace CsvDataQuality.Services;
public sealed class CoverageService{
    public CoverageResult Calculate(List<Dictionary<string, string>> rows, string filePath = ""){
        ArgumentNullException.ThrowIfNull(rows);
        var result = new CoverageResult{
            FilePath = filePath,
            TotalRows = rows.Count,
        };
        if (rows.Count == 0){
            return result;
        }
        var columns = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows){
            foreach (var key in row.Keys){
                if (seen.Add(key)){
                    columns.Add(key);
                }
            }
        }
        foreach (var column in columns){
            long nonEmpty = 0;
            foreach (var row in rows){
                if (row.TryGetValue(column, out var value) && !string.IsNullOrWhiteSpace(value)){
                    nonEmpty++;
                }
            }
            result.Columns.Add(new ColumnCoverage{
                ColumnName = column,
                TotalRows = rows.Count,
                NonEmptyCount = nonEmpty,
                CoveragePercent = rows.Count == 0 ? 0d : Math.Round((double)nonEmpty / rows.Count * 100d, 2),
            });
        }

        return result;
    }
}
