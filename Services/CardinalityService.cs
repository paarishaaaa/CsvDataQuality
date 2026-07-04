using CsvDataQuality.Models;
namespace CsvDataQuality.Services;
//distinct values.
public sealed class CardinalityService{
    public CardinalityResult Calculate(List<Dictionary<string, string>> rows, string filePath = ""){
        ArgumentNullException.ThrowIfNull(rows);
        var result = new CardinalityResult{
            FilePath = filePath,
            TotalRows = rows.Count,
        };
        if (rows.Count == 0){
            return result;
        }
        var columns = new List<string>();
        var seenColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows){
            foreach (var key in row.Keys){
                if (seenColumns.Add(key)){
                    columns.Add(key);
                }
            }
        }
        foreach (var column in columns){
            var distinct = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows){
                if (row.TryGetValue(column, out var value) && !string.IsNullOrWhiteSpace(value)){
                    distinct.Add(value.Trim());
                }
            }
            result.Columns.Add(new ColumnCardinality{
                ColumnName = column,
                DistinctNonEmptyCount = distinct.Count,
            });
        }
        return result;
    }
}
