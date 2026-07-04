# CsvDataQuality — Demo Prep

## 1. The 30-second pitch
> "CsvDataQuality is a **.NET 8 MCP server** that gives any AI agent (Copilot, Claude Desktop, etc.) the ability to run data-quality checks on CSV files. Instead of the model guessing about a CSV's contents, it can call deterministic tools to get **coverage**, **cardinality**, and **referential integrity** for an `EmployeeID → ManagerID` relationship. It's small, focused, and demonstrates how to wrap pure C# services as tools an LLM can reason over."

## 2. What MCP is (in one breath)
- **Model Context Protocol** — an open protocol (originally from Anthropic, now broadly supported) that lets an LLM host discover and call external **tools**, **resources**, and **prompts**.
- Transport here is **stdio** — the host launches your process and talks JSON-RPC over stdin/stdout.
- Your server advertises tools via attributes (`[McpServerTool]`); the SDK handles schema generation, dispatch, and serialization.

## 3. Architecture at a glance

```
┌──────────────┐   stdio / JSON-RPC   ┌────────────────────────────┐
│  MCP Host    │ ───────────────────▶ │  CsvDataQuality (this app) │
│  (Copilot,   │ ◀─────────────────── │   Program.cs (Host)        │
│   Claude...) │                      │   └─ MCP Server            │
└──────────────┘                      │       └─ DataQualityTools  │
                                      │           ├─ CsvReader     │
                                      │           ├─ Coverage      │
                                      │           ├─ Cardinality   │
                                      │           └─ MgrValidation │
                                      └────────────────────────────┘
```

**Layering**
1. `Program.cs` — generic-host bootstrap, DI registration, MCP server wiring.
2. `Tools/DataQualityTools.cs` — the **MCP surface**. Each `[McpServerTool]` method = one tool the LLM can call. Wraps everything in `ToolResponse<T>` (Success/Error/Data).
3. `Services/` — pure, framework-free **business logic**. Easy to unit test.
4. `Models/` — DTOs returned to the host.

**Why this split matters (talking point):** the Services know nothing about MCP. Tomorrow you could expose the same logic as a Web API, a CLI, or a Semantic Kernel plugin without touching them.

## 4. The three tools

| Tool | What it computes | Key model |
|---|---|---|
| `GetCoverage` | Per-column: total rows, non-empty count, % filled | `CoverageResult` |
| `GetCardinality` | Per-column: count of distinct non-empty values | `CardinalityResult` |
| `ValidateManagerIds` | Every non-empty `ManagerID` must match some `EmployeeID`; lists offenders | `ManagerValidationResult` |

All three follow the same pipeline: `CsvReaderService.ReadRows(path)` → service → DTO → wrapped in `ToolResponse<T>`.

## 5. Demo script (5–7 min)

1. **Show the structure** — `Program.cs`, `Tools/`, `Services/`, `Models/`. Call out the clean separation.
2. **Show `Program.cs`** — point at `AddMcpServer().WithStdioServerTransport().WithToolsFromAssembly()`. *"Three lines turn my DI container into an MCP server."*
3. **Show `DataQualityTools.cs`** — highlight the attributes and `Description`s. *"These descriptions are what the LLM sees when deciding which tool to call."*
4. **Run it from an MCP-capable host** (e.g. VS Code Copilot Chat with the MCP server configured, or `mcp` CLI inspector). Ask in natural language:
   - *"What's the column coverage for `data/test.csv`?"*
   - *"Which managers in `test.csv` point to employees that don't exist?"* → expect rows for `E008→E07785`, `E010→E099`, `E017→E777`.
   - *"How many distinct departments are in `test.csv`?"*
5. **Show `test.csv`** so they can eyeball the broken references (`E07785`, `E099`, `E777`).
6. **Show one service** (e.g. `ManagerValidationService`) — explain the two-pass algorithm: build a HashSet of EmployeeIDs, then scan ManagerIDs.
7. **Close with the extensibility point** — *"Adding a new check is: write a service, add one `[McpServerTool]` method. The host picks it up on next restart."*

## 6. Likely questions & crisp answers

### About MCP / architecture
- **Q: Why MCP instead of just a REST API or a Semantic Kernel plugin?**
  MCP is a *standard* — once a tool is exposed this way, **any** MCP-capable host can use it without custom glue. REST would need per-host integration; SK plugins are .NET-only. (Project also references Semantic Kernel, so you can mention "we could host the same services as SK functions trivially.")
- **Q: What transport are you using and why stdio?**
  stdio. It's the simplest deployment — the host spawns the process and there's no network surface, no ports, no auth to worry about for a local-first tool. HTTP/SSE is the alternative for remote scenarios.
- **Q: How does the LLM know what these tools do?**
  The `[Description]` attributes on the method and parameters are serialized into the tool's JSON schema. That schema goes to the model as part of the tool list. **So those descriptions are part of the prompt — they matter.**
- **Q: Is this synchronous? What about huge files?**
  Today: yes, fully in-memory (`ReadRows` returns a `List`). Fine for files in the tens of MB. For larger files you'd stream and aggregate (`IAsyncEnumerable<>`), or push the work to a background queue and return a job id.
- **Q: How is DI used?**
  Standard `Microsoft.Extensions.Hosting` generic host. Services are singletons (they're stateless). `DataQualityTools` is discovered by `WithToolsFromAssembly()` and constructor-injected.

### About the code
- **Q: Why a custom `ToolResponse<T>` instead of throwing?**
  Tools should never crash the server — a thrown exception across the stdio boundary is a bad user experience for the model. `ToolResponse` gives the model a structured `Success/Error` it can reason about and report back to the user.
- **Q: Why `StringComparer.OrdinalIgnoreCase` everywhere?**
  CSV headers and IDs in real datasets often differ only in case (`employeeid` vs `EmployeeID`). Ordinal-ignore-case is fast and culture-safe.
- **Q: What happens with duplicate headers?**
  `NormalizeHeaders` deduplicates by appending `_2`, `_3`, … so dictionary keys stay unique.
- **Q: Why `TrimOptions.Trim` and `MissingFieldFound = null`?**
  Real CSVs have stray whitespace and ragged rows. We choose **tolerant parsing** over strict — the goal is to *report* data quality, not refuse to read.
- **Q: How is "empty" defined for coverage?**
  `string.IsNullOrWhiteSpace` — so `""`, `"   "`, and missing fields all count as empty. Worth flagging in the demo because it's a judgement call.
- **Q: Cardinality on a numeric column?**
  We treat everything as strings (CSV has no types). `"1"` and `"01"` are distinct. That's a known limitation; a future version could take an optional type hint.
- **Q: Complexity?**
  Coverage and cardinality are O(rows × columns). Manager validation is O(rows) with one HashSet build + one scan. Memory is O(rows × columns) because we materialize the file.
- **Q: How do you handle malformed CSVs?**
  `DataQualityTools.Run` catches `InvalidDataException`, `CsvHelperException`, `IOException`, `UnauthorizedAccessException`, `FileNotFoundException`, etc., and converts each to a typed error string in `ToolResponse.Error`.

### About manager validation specifically
- **Q: What about self-references (an employee being their own manager)?**
  Not currently flagged — they'd pass because the EmployeeID exists. Easy to add.
- **Q: Cycles (A→B→A)?**
  Out of scope today. Would require building the graph and running a cycle detector — good "future work" answer.
- **Q: Empty ManagerID — invalid?**
  No, treated as "top of the org chart" (CEOs/roots). Only **non-empty** managers that don't resolve are flagged. The sample data has `E001`, `E006`, `E013` as roots.

### About testing / quality
- **Q: Where are the tests?**
  Not in this repo yet — that's the honest answer. The architecture makes them straightforward: the Services take a `List<Dictionary<string,string>>` and return a DTO. No mocking needed.
- **Q: How would you add a new check?**
  1) New service class in `Services/`. 2) DI registration in `Program.cs`. 3) New `[McpServerTool]` method in `DataQualityTools` with a clear description. Done.

### Strategic / "what next" questions
- **Q: Where does this go from here?**
  - Async/streaming for large files
  - More checks: type inference, regex validation, duplicate detection, outlier detection
  - Cross-file joins (e.g. validate against a reference list)
  - Optional schema/config file so checks are data-driven
  - Tests + CI
- **Q: Why .NET for an AI tool?**
  Strong typing → strong tool schemas; `Microsoft.Extensions.Hosting` gives DI/logging/config for free; the MCP C# SDK is first-class; fits into the existing .NET/Microsoft toolchain.

## 7. Things to have open before you start
- `Program.cs`
- `Tools/DataQualityTools.cs`
- `Services/ManagerValidationService.cs` (the most interesting one)
- `data/test.csv` (so the broken refs are visible)
- The MCP host (VS Code Copilot Chat / Claude Desktop / MCP inspector) configured to launch this server

## 8. Known gotchas to pre-empt
- **Logging is cleared** in `Program.cs` (`ClearProviders()`). That's deliberate — stdio is the MCP transport, so any log written to stdout would corrupt the protocol. If you re-enable logging, send it to **stderr** or a file.
- The `.csproj` excludes a `CsvDataQuality.SK.Host` folder — a previous Semantic Kernel host experiment. Mention it only if asked.
- `data/d` is an empty/stray file. Ignore it or delete before the demo.
