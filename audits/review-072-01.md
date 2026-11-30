verdict: PASS · feature:072 · task:T0

# review-072-01 — T0 Outcome aggregates on the knowledge face

Scope reviewed: commit 6cc0063 (base bcca511) on worktree-072-teron, against task
artifact cd09c579 (T0) and spec a6a29f09 (decisions D1/D2/D5, scope 1, anti-scope,
constraints). Full diff read; spot tests executed (see verification).

## Findings

- **WARN** — `tests/Grimoire.Cli.Tests/KnowledgeCommandTests.cs:180` —
  `Top_TableCarriesTheOutcomeColumns` asserts `countedRow.ShouldContain(" 1 ")`, but the
  version cell of the counted record is also `1`, so this assertion passes even if the
  ok/fail cells render wrong values — it is vacuous for the data it claims to prove. The
  real signal in this test comes from the header match plus `plainRow.ShouldContain(" 0 ")`
  (no other plain-record cell contains space-0-space). Outcome math itself is properly
  proven at store level (`AddOutcome_IncrementsWorkedAndFailedCountsOnTheRecord`) and MCP
  level (`Top_OutcomedRecord_CarriesAggregatesWhileUntouchedStaysClean`), so this weakens
  only the CLI-table regression net. Minimal fix: assert the adjacent pair (`" 1 1 "`) or
  split the row into cells and assert the ok/fail positions.
- **WARN** — `src/Grimoire.Infrastructure/Knowledge/KnowledgeSchema.cs:93` —
  `AddOutcomeColumns` is check-then-ALTER with no lock: two processes constructing stores
  over the same 071-era DB simultaneously (plausible: CLI + MCP server both starting right
  after an upgrade) can both pass the `PRAGMA table_info` probe and the second ALTER fails
  with "duplicate column name". One-time migration window, self-healing on the next open,
  single-user local service — not a contract breach (the AC covers first-open migration,
  proven by test). If it ever bites: wrap the add+recount in `BEGIN IMMEDIATE` and retry
  once on duplicate-column.
- **note** — `src/Grimoire.Infrastructure/Knowledge/KnowledgeSchema.cs:120` — the recount
  backfill derives `last_outcome_at` via `MAX(created_at)` over TEXT, which is correct only
  because every writer goes through `Moment(_clock.UtcNow)` producing uniform round-trip
  UTC strings. A hand-crafted legacy DB with mixed UTC offsets could pick the wrong row as
  "last". Acceptable for a one-time backfill; not worth code.
- **note** — `src/Grimoire.Cli/KnowledgeTable.cs:29` — CLI `knowledge top` rows for
  never-outcomed records now carry `0 0` columns, so CLI table output is not byte-identical
  to pre-072 for those rows. Inherent to the requested ok/fail columns (task scope lists
  them explicitly); the MCP views keep untouched records byte-identical via
  `JsonIgnore WhenWritingNull`, proven by the snapshot diffs and the
  untouched-record-keys-absent assertion. No action.

## Checklist

| # | Item | Verdict |
|---|------|---------|
| 1 | Contract fit — every AC proven by a test | PASS |
| 2 | Correctness — migration, transaction, case handling, recount, nullable mapping | PASS |
| 3 | Wire contract — MCP additive-only, Description consts untouched, Qdrant untouched | PASS |
| 4 | Structure — dependency direction, layering, style | PASS |
| 5 | Test quality — real assertions, fakes consistent with store contract | PASS (W1) |
| 6 | Red flags — no scope creep, no supersede/scoring, no kn_search changes, no comments | PASS |

### Detail

**Contract fit.** Migration: `Open_DatabaseFromThe071Shape_MigratesColumnsAndRecountsFromEvents`
builds a real 071-shaped DB by hand, seeds a record + two outcomes (one lowercase `failed`,
exercising case folding), reopens, asserts rows kept, recount 1/1, last timestamp, and a
post-migration increment landing at 2. Increment math: worked/failed counting including a
lowercase verdict, `AddOutcome_NeutralVerdict_MovesOnlyTheRecencyMarker` for the
counts-frozen/recency-moves rule, and `Save_Rewrite_KeepsTheOutcomeAggregates` proves the
rewrite UPDATE (which indeed does not list the new columns) never disturbs aggregates.
kn_top/kn_get: `Top_OutcomedRecord_CarriesAggregatesWhileUntouchedStaysClean` asserts the
three keys present on the outcomed record and `TryGetProperty(...) == false` for all three
keys on the untouched one; kn_get payload asserts the keys directly; both snapshots gained
exactly the three keys, nothing renamed or removed. CLI: table columns and the
`worked: 1 failed: 1 last:` aggregate line both asserted, plus a skip-line test for the
never-outcomed record. AC5: the named-error path is proven by the pre-existing
`KnowledgeOutcomeToolTests.Outcome_NonexistentRecord_FailsWithNamedError` (asserts
ToolErrorCodes.RecordNotFound, param `id`, ghost guid in message) — cited in the task log
rather than duplicated; the right call, a second copy would be gold-plating.

**Correctness.** Migration uses `PRAGMA table_info` (name at ordinal 1 — correct) against a
static column array, `ALTER TABLE ADD COLUMN` only for absent columns, recount backfill runs
only when something was added; `CREATE TABLE IF NOT EXISTS` for fresh DBs carries the new
columns so recount is skipped there (correct — no events can exist). Increment runs inside
the existing `AddOutcomeAsync` transaction, after the outcome INSERT, before commit; the
preceding `ReadRecordAsync` within the same transaction is the 409/NotFound door. Verdict
case handling is consistent on both paths: `Matches` uses `OrdinalIgnoreCase`, the recount
uses `COLLATE NOCASE`. `ReadOptionalMoment` handles DBNull and mirrors the existing
`ReadOptional` shape. Schema `Ensure` runs on store open before any read, so a migrated DB
is never read without its columns.

**Wire contract.** No existing field renamed or removed anywhere in the diff — views and
snapshots gained exactly `workedCount`/`failedCount`/`lastOutcomeAt`. No Description const
touched (only `Grimoire.Mcp/Projections/*` changed in the MCP project), so the 16500 budget
is untouched. Qdrant payload untouched (no file outside the knowledge slice). The
`ToolSurfaceProbes` reorder (kn_outcome moved before kn_top/kn_get) is the necessary move so
the snapshot probes capture the new additive shape; each probe is validated independently,
so probe order carries no contract meaning.

**Structure.** Core gained plain ints + a nullable DateTimeOffset — no infra types leaked.
Mapper/store helpers stay private inside Infrastructure. CLI reads record fields only.
Dependency direction Core ← Infrastructure/Mcp/Cli holds. No comments added; records,
file-scoped namespaces, `Match`-style helpers fit the file's conventions.

**Test quality.** Assertions assert concrete values (counts, timestamps, key presence via
`TryGetProperty`, error code + param). Both fakes (`FakeKnowledgeStore`,
`RecordingKnowledgeStore`) were upgraded to mirror the real contract: unknown-record throw
of `KnowledgeRecordNotFoundException`, same-case-insensitive increment rule, same
`LastOutcomeAt` write — no divergence between fake and real semantics.

**Red flags.** None. kn_search/`Hit()` untouched; no supersede, scoring or decay logic; the
private recount helper stays private (no repair verb); no comment noise; no gold plating.

## Verification

- `dotnet test` Grimoire.Infrastructure.Tests (Knowledge filter): 38/38 green.
- `dotnet test` Grimoire.Mcp.Tests (KnowledgeTop/KnowledgeGet/KnowledgeOutcome/ToolSurfaceProbes): 14/14 green.
- `dotnet test` Grimoire.Cli.Tests (KnowledgeCommandTests, solo): 22/22 green.
- `dotnet build Grimoire.sln`: 0 warnings, 0 errors.
- Pre-existing flake `UiCommandTests.PrettyDisplayUrl_StillProbesTheLoopbackLiteral` not
  re-run under load; accepted per task obstacles (reproduces on pristine bcca511).
