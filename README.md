# CsvDataQuality

A lightweight **.NET 8 [Model Context Protocol (MCP)](https://modelcontextprotocol.io) server** that gives any MCP-capable AI host (GitHub Copilot, Claude Desktop, MCP Inspector, etc.) a set of **deterministic data-quality tools** for CSV files.

Instead of asking a language model to *guess* about the contents of a CSV, the model can call real, testable C# tools to compute **coverage**, **cardinality**, and **referential integrity** — and reason over the structured results.

---

## Features

The server exposes three tools over MCP:

| Tool | What it computes | Returns |
|------|------------------|---------|
| `GetCoverage` | Per-column total rows, non-empty count, and % filled | `CoverageResult` |
| `GetCardinality` | Per-column count of distinct non-empty values | `CardinalityResult` |
| `ValidateManagerIds` | Flags every non-empty `ManagerID` that does not match any existing `EmployeeID` | `ManagerValidationResult` |

Every tool follows the same pipeline and never throws across the protocol boundary — results are wrapped in a `ToolResponse<T>` (`Success` / `Error` / `Data`) so the model always receives a structured answer.

---

## How it works

- **Transport:** stdio (JSON-RPC over stdin/stdout). The host launches the process directly — no ports, no network surface, no auth to configure for local use.
- **Tool discovery:** methods decorated with `[McpServerTool]` are auto-registered via `WithToolsFromAssembly()`. Their `[Description]` attributes are serialized into the tool schema the model sees, so they double as prompt text.
- **Tolerant parsing:** CSVs are read with [CsvHelper](https://joshclose.github.io/CsvHelper/) using trimmed fields, case-insensitive headers, duplicate-header de-duplication, and lenient handling of ragged/missing fields — the goal is to *report* data quality, not refuse to read.

### Architecture

```
┌──────────────┐   stdio / JSON-RPC   ┌────────────────────────────┐
│  MCP Host    │ ───────────────────▶ │  CsvDataQuality (this app) │
│  (Copilot,   │ ◀─────────────────── │   Program.cs (Host + DI)   │
│   Claude...) │                      │   └─ MCP Server            │
└──────────────┘                      │       └─ DataQualityTools  │
                                      │           ├─ CsvReader     │
                                      │           ├─ Coverage      │
                                      │           ├─ Cardinality   │
                                      │           └─ MgrValidation │
                                      └────────────────────────────┘
```

The `Services/` layer is pure, framework-free business logic that knows nothing about MCP — the same logic could be exposed as a Web API, CLI, or Semantic Kernel plugin without changes.

---

## Project structure

```
CsvDataQuality/
├── Program.cs                 # Generic-host bootstrap, DI, MCP server wiring
├── Tools/
│   └── DataQualityTools.cs    # MCP surface: one [McpServerTool] method per tool
├── Services/                  # Pure business logic (unit-test friendly)
│   ├── CsvReaderService.cs
│   ├── CoverageService.cs
│   ├── CardinalityService.cs
│   └── ManagerValidationService.cs
├── Models/
│   └── DataQualityModels.cs   # DTOs returned to the host
├── data/                      # Sample CSVs for local testing
│   └── test.csv
├── .vscode/
│   └── mcp.json               # VS Code MCP server registration
└── CsvDataQuality.csproj
```

---

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or newer
- An MCP-capable host (optional, for interactive use) — e.g. VS Code with GitHub Copilot, Claude Desktop, or the [MCP Inspector](https://github.com/modelcontextprotocol/inspector)

---

## Build & run

```bash
# Restore dependencies and build
dotnet build

# Run the MCP server (it will wait for a host to talk to it over stdio)
dotnet run --project .
```

Because the transport is stdio, running the server directly in a terminal will simply block waiting for JSON-RPC input — that is expected. It is meant to be launched *by* an MCP host.

---

## Using it from an MCP host

### VS Code (GitHub Copilot)

This repo ships a ready-to-use `.vscode/mcp.json`:

```json
{
  "servers": {
    "csvDQ": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "${workspaceFolder}"]
    }
  }
}
```

Open the folder in VS Code, start the `csvDQ` server from the MCP view, then ask Copilot Chat things like:

- *"What's the column coverage for `data/test.csv`?"*
- *"How many distinct departments are in `data/test.csv`?"*
- *"Which managers in `data/test.csv` point to employees that don't exist?"*

### Other hosts (Claude Desktop, MCP Inspector, ...)

Register the same command in the host's MCP configuration:

```json
{
  "command": "dotnet",
  "args": ["run", "--project", "/absolute/path/to/CsvDataQuality"]
}
```

---

## Sample data

`data/test.csv` contains a small `EmployeeID / Name / ManagerID / Department / Location / Age` dataset with a few intentionally broken manager references so `ValidateManagerIds` has something to report. Employees with an empty `ManagerID` are treated as org-chart roots (not errors).

---

## Adding a new check

1. Add a new service class in `Services/` that takes rows and returns a DTO.
2. Register it in `Program.cs` (`AddSingleton<YourService>()`).
3. Add a `[McpServerTool]` method in `DataQualityTools` with a clear `[Description]`.

The host picks it up on the next restart.

---

## Known limitations

- **In-memory:** the whole file is materialized, which is fine for files in the tens of MB. Very large files would benefit from streaming/async aggregation.
- **Everything is a string:** CSVs are untyped, so `"1"` and `"01"` count as distinct cardinality values.
- **Manager validation scope:** self-references and cycles are not currently flagged — only non-empty `ManagerID`s that don't resolve to an `EmployeeID`.

---

## Tech stack

- .NET 8 / C# with `Microsoft.Extensions.Hosting` (generic host, DI, logging)
- [ModelContextProtocol](https://www.nuget.org/packages/ModelContextProtocol) C# SDK
- [CsvHelper](https://www.nuget.org/packages/CsvHelper) for CSV parsing
- Microsoft.SemanticKernel (referenced for future plugin hosting)
