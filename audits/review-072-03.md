verdict: PASS · feature:072 · task:T2

# review-072-03 — T2 Reflection threshold + startup marker

Commit under review: 7293540 (parent fe06f05), worktree 072-teron, clean tree at HEAD.
Scope of the commit: docs/configuration.md row, `ReflectionDueThreshold` on
`MemoryOptions` + `MemoryEngineOptions` + mapper, Core decision in
`BriefService.MeasureCompactionDueAsync`, nullable marker on `BriefCompactionSection`
with `JsonIgnore(WhenWritingNull)`, projection in `BriefTool.ToCompactionSection`,
7 new tests across Core/Mcp/Cli.

## Findings

- **BLOCKER** — none.
- **WARN** — none.
- **note** — `ReflectionDueThreshold` is not clamped (src/Grimoire.Cli/EngineOptionsMapper.cs:29, src/Grimoire.Core/BriefService.cs:410). A config value of 0 or negative marks every `compactionDue` as reflection-due. This matches the house convention — budget/cap ints get `Math.Max(0, …)` at use-site (BriefService.cs:157,232,538), thresholds compare raw; `reindexBatchSize` is the one mapper-side clamp outlier. Worst case is a visible always-on marker, self-diagnosable, zero budget or crash impact. No action required for this task.
- **note** — the three-line comment above `ToCompactionSection` (src/Grimoire.Mcp/Tools/BriefTool.cs:85) is load-bearing, not noise: it states the wire-identity mechanism (null writes no key), the only non-obvious part of the diff. Consistent with existing explanatory comments (ToolResults.cs encoder tradeoff).
- **note** — Core's `BriefCompactionDue.ReflectionDue` is a non-nullable bool, so Core carries `false` under the threshold; the false→null conversion lives solely in the MCP projection. No direct serialization path of `BriefResult` exists today (consumers: MCP projections + CLI text renderers that never touch `CompactionDue`), so nothing leaks `reflectionDue: false`. This is the designed Core-decision/projection-wire split working as intended — any future direct serializer of `BriefResult` must repeat the conversion.

## Checklist

1. **AC3 byte-identity** — PASS.
   - Wire shape under threshold: `BriefTool.ToCompactionSection` maps `due.ReflectionDue ? true : null` (BriefTool.cs:87-95) into `bool? ReflectionDue` decorated `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]` (BriefCompactionSection.cs:8-10). The property is `bool?` and only ever receives `true` or `null` — no path can serialize `false`. Attribute sits on the right member (the nullable projection property, not the Core record).
   - Test asserts raw text absence, not falseness: `due.TryGetProperty("reflectionDue", out _).ShouldBeFalse()` AND `due.GetRawText().ShouldBe("""{"pendingEntries":2}""")` (tests/Grimoire.Mcp.Tests/BriefToolTests.cs, `Brief_CompactionUnderTheReflectionThreshold_WritesNoMarkerKey`). The over-threshold sibling asserts `GetProperty("reflectionDue").GetBoolean()` is true. Serializer is `ResponseJsonOptions` (ToolResults.cs:16) on top of `McpJsonUtilities.DefaultOptions` — attribute honored; byte-identity proven end-to-end, not by construction.
   - `JsonIgnore(WhenWritingNull)` matches the existing projection idiom (KnowledgeRecordView.cs, KnowledgeRecordFullView.cs).
2. **Threshold semantics** — PASS.
   - `>=` not `>`: BriefService.cs:410 `pendingEntries >= _options.ReflectionDueThreshold`; pinned by `Brief_PendingEntriesAtTheReflectionThreshold_MarksReflectionDue` with threshold 2 and pending 2, custom message names the boundary.
   - Decision location per contract: Core owns it (`MeasureCompactionDueAsync`, BriefService.cs:380-413), projection is dumb (pure mapping in BriefTool). Correct split.
   - Default 10 vs `Compaction.MinClusterSize` default 2 — coherent, yes. The two thresholds answer different questions: MinClusterSize (2) says "a distillable stale cluster exists → show compactionDue at all"; ReflectionDueThreshold (10) says "the backlog is large enough that a full reflection ritual is worth running". compactionDue can legitimately fire at 2 pending entries with no marker — that is the intended layering, not a contradiction. Spec wording "above a configurable threshold" is boundary-ambiguous; the task contract pins `>=`, the test pins it, and the docs row states the same semantics ("pending compaction entries at which the block gains reflectionDue: true; below it the key is absent"). All three artifacts agree — deterministic at the boundary.
3. **Config** — PASS.
   - Exact-name binding: `MemoryOptions.ReflectionDueThreshold` (MemoryOptions.cs:31) ↔ `MemoryEngineOptions.ReflectionDueThreshold` (MemoryEngineOptions.cs:37) ↔ mapper line (EngineOptionsMapper.cs:29). No aliasing, 046-era convention held.
   - Docs row (docs/configuration.md:51) sits in the `memory` table, correct Key|Default|Meaning shape, states the default 10 and the absent-key behavior.
   - Tests: exact-name file binding (`{"memory":{"reflectionDueThreshold":25}}` → 25), env override `GRIMOIRE_MEMORY__REFLECTIONDUETHRESHOLD=4` → 4, key-absent default 10 (both mapper and bare `MemoryEngineOptions`).
4. **Wire** — PASS.
   - No other payload change anywhere in the diff: all 11 files are additive rows/properties/lines/tests. `BriefView` untouched, all other brief sections untouched.
   - Description consts untouched (`PolicyNote` appears in context, unmodified). memory_stats untouched. Startup hint ceiling 2500 untouched (BriefService.cs:778 `LimitHintCeiling` not in diff, hint text unchanged — no test regression there).
   - No scheduling, no new wake channel, no Overmind coupling — the marker is a static bool on an existing section; constraints (additive-only) hold.
   - CLI impact of the Core record change: none — `MemoryFormatter`/`BriefHookRenderer` never read `CompactionDue` (grep verified), CLI brief output is byte-identical too.
5. **Style/tests** — PASS.
   - Fakes consistent: Core tests reuse the `SeedStaleJournal`/`Service(options)` helpers exactly like the neighboring tests; MCP tests reuse `McpTestSession` + `StaleJournal` helper; CLI tests follow the ConfigLoader pattern already in the file.
   - Assertions are real: raw-text byte-identity, boundary >= with named custom message, exact config values round-tripped.
   - No comment noise, no scaffolding repetition, style matches the surrounding human code.

## Verification

- `dotnet test tests/Grimoire.Core.Tests` — 892/892 passed.
- `dotnet test tests/Grimoire.Mcp.Tests` — 607/607 passed.
- `dotnet test tests/Grimoire.Cli.Tests` — 469/469 passed (includes the 3 new config tests; documented loopback flake did not trip in this run).
- Sources not modified; tree clean at 7293540 before and after review.
