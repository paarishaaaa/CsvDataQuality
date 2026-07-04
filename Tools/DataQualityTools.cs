using System.ComponentModel;
using CsvDataQuality.Models;
using CsvDataQuality.Services;
using CsvHelper;
using ModelContextProtocol.Server;

namespace CsvDataQuality.Tools;

public sealed class ToolResponse<T>
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public T? Data { get; set; }
    public static ToolResponse<T> Ok(T data) => new() { Success = true, Data = data };
    public static ToolResponse<T> Fail(string error) => new() { Success = false, Error = error };
}

[McpServerToolType]
public sealed class DataQualityTools{
    private readonly CsvReaderService _csv;
    private readonly CoverageService _coverage;
    private readonly CardinalityService _cardinality;
    private readonly ManagerValidationService _managerValidation;

    public DataQualityTools(
        CsvReaderService csv,
        CoverageService coverage,
        CardinalityService cardinality,
        ManagerValidationService managerValidation)
    {
        _csv = csv;
        _coverage = coverage;
        _cardinality = cardinality;
        _managerValidation = managerValidation;
    }

    [McpServerTool, Description("Compute per-column coverage (non-empty count and percentage) for a CSV file at the given path.")]
    public ToolResponse<CoverageResult> GetCoverage(
        [Description("Absolute path to a local CSV file.")] string filePath)
        => Run(filePath, rows => _coverage.Calculate(rows, filePath));

    [McpServerTool, Description("Compute per-column cardinality (distinct non-empty value count) for a CSV file at the given path.")]
    public ToolResponse<CardinalityResult> GetCardinality(
        [Description("Absolute path to a local CSV file.")] string filePath)
        => Run(filePath, rows => _cardinality.Calculate(rows, filePath));

    [McpServerTool, Description("Validate that every non-empty ManagerID in the CSV refers to an existing EmployeeID.")]
    public ToolResponse<ManagerValidationResult> ValidateManagerIds(
        [Description("Absolute path to a local CSV file.")] string filePath)
        => Run(filePath, rows => _managerValidation.Validate(rows, filePath));

    private ToolResponse<T> Run<T>(string filePath, Func<List<Dictionary<string, string>>, T> compute){
        try{
            var rows = LoadRows(filePath);
            return ToolResponse<T>.Ok(compute(rows));
        }
        catch (ArgumentException ex){
            return ToolResponse<T>.Fail($"Invalid input: {ex.Message}");
        }
        catch (FileNotFoundException ex){
            return ToolResponse<T>.Fail($"File not found: {ex.FileName ?? filePath}");
        }
        catch (DirectoryNotFoundException ex){
            return ToolResponse<T>.Fail($"Directory not found: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex){
            return ToolResponse<T>.Fail($"Access denied: {ex.Message}");
        }
        catch (InvalidDataException ex){
            return ToolResponse<T>.Fail($"Invalid CSV: {ex.Message}");
        }
        catch (CsvHelperException ex){
            return ToolResponse<T>.Fail($"Malformed CSV: {ex.Message}");
        }
        catch (IOException ex){
            return ToolResponse<T>.Fail($"I/O error: {ex.Message}");
        }
    }

    private List<Dictionary<string, string>> LoadRows(string filePath){
        if (string.IsNullOrWhiteSpace(filePath)){
            throw new ArgumentException("filePath must not be null or whitespace.", nameof(filePath));
        }

        return _csv.ReadRows(filePath)
                   .Cast<Dictionary<string, string>>()
                   .ToList();
    }
}
