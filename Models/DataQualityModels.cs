namespace CsvDataQuality.Models;

public sealed class ColumnCoverage{
    public string ColumnName { get; set; } = string.Empty;
    public long TotalRows { get; set; }
    public long NonEmptyCount { get; set; }
    public double CoveragePercent { get; set; }
}

public sealed class CoverageResult{
    public string FilePath { get; set; } = string.Empty;
    public long TotalRows { get; set; }
    public List<ColumnCoverage> Columns { get; set; } = new();
}

public sealed class ColumnCardinality{
    public string ColumnName { get; set; } = string.Empty;
    public long DistinctNonEmptyCount { get; set; }
}

public sealed class CardinalityResult{
    public string FilePath { get; set; } = string.Empty;
    public long TotalRows { get; set; }
    public List<ColumnCardinality> Columns { get; set; } = new();
}

public sealed class InvalidManagerReference
{
    public long RowNumber { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string ManagerId { get; set; } = string.Empty;
}

public sealed class ManagerValidationResult
{
    public string FilePath { get; set; } = string.Empty;
    public bool EmployeeIdColumnExists { get; set; }
    public bool ManagerIdColumnExists { get; set; }
    public long TotalRows { get; set; }
    public long InvalidCount { get; set; }
    public List<InvalidManagerReference> InvalidManagerIds { get; set; } = new();
}