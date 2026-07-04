using CsvDataQuality.Models;
namespace CsvDataQuality.Services;
public sealed class ManagerValidationService{
    private const string EmployeeIdColumn = "EmployeeID";
    private const string ManagerIdColumn = "ManagerID";
    public ManagerValidationResult Validate(List<Dictionary<string, string>> rows, string filePath = ""){
        ArgumentNullException.ThrowIfNull(rows);
        var result = new ManagerValidationResult{
            FilePath = filePath,
            TotalRows = rows.Count,
        };
        if (rows.Count == 0){
            return result;
        }
        var firstRow = rows[0];
        var employeeKey = FindColumn(firstRow, EmployeeIdColumn);
        var managerKey = FindColumn(firstRow, ManagerIdColumn);

        result.EmployeeIdColumnExists = employeeKey is not null;
        result.ManagerIdColumnExists = managerKey is not null;

        if (employeeKey is null || managerKey is null) return result;
        var employeeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows){
            if (row.TryGetValue(employeeKey, out var value) && !string.IsNullOrWhiteSpace(value)){
                employeeIds.Add(value.Trim());
            }
        }

        for (int i = 0; i < rows.Count; i++){
            var row = rows[i];
            if (!row.TryGetValue(managerKey, out var managerId) || string.IsNullOrWhiteSpace(managerId)){
                continue;
            }
            var trimmedManager = managerId.Trim();
            if (employeeIds.Contains(trimmedManager)){
                continue;
            }
            row.TryGetValue(employeeKey, out var employeeId);
            result.InvalidManagerIds.Add(new InvalidManagerReference{
                RowNumber = i + 1,
                EmployeeId = employeeId?.Trim() ?? string.Empty,
                ManagerId = trimmedManager,
            });
        }

        result.InvalidCount = result.InvalidManagerIds.Count;
        return result;
    }

    private static string? FindColumn(Dictionary<string, string> row, string name){
        foreach (var key in row.Keys){
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)){
                return key;
            }
        }
        return null;
    }
}
