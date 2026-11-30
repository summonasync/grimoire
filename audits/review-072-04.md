verdict: PASS · feature:072 · task:T3

# review-072-04 — T3 Candidates view + supersede rule

Commit under review: fc932d6 (parent 5b13289), worktree 072-teron, clean tree at HEAD.
Scope of the commit: `KnowledgeSupersedeRule` (Core), `IKnowledgeStore.PolicyAsync` +
`SqliteKnowledgeStore.PolicySql`, `KnowledgeTags.Policy` const adopted in
`BriefService`, optional `policy` section on `memory_compact_candidates`
(`CompactPolicyView`, `CompactCandidatesView`, `CompactCandidatesTool`), CLI verb
`grimoire reflection candidates` (`ReflectionCommand`/`ReflectionCandidates`/
`CompactionTable` + CliApplication switch + CommandCatalog spec), header-indexed
KnowledgeCommandTests fix (W1), 3 store-fake updates, 4 new/updated test files,
contract snapshot refreshed. 23 files, +545/−14.

## Findings

- **BLOCKER** — none.
- **WARN** — none.
- **note** — `PolicySql` has no LIMIT while every other listing query in the store
  (SearchSql, FilteredSearchSql, TopSql, SourceSql) bounds its result
  (src/Grimoire.Infrastructure/Knowledge/SqliteKnowledgeStore.cs:42-48). Acceptable
  here: the contract asks for one tome's policy-tagged records with counts and no
  page size, policy sets are curated by the ritual (D4 tag convention, manual
  supersede), and the D3 filter runs in memory over that small set. Flag it only if a
  future consumer calls `PolicyAsync` on untrusted-volume data.
- **note** — wire-absence proof is aggregate but meets the bar: the dedicated test
  asserts on `result.Text()` — the raw TextContentBlock delivered to the client, not a
  re-serialized model (tests/Grimoire.Mcp.Tests/CompactCandidatesToolTests.cs,
  `CompactCandidates_HealthyOrAbsentPolicy_KeepsThePayloadFreeOfTheSection`) — and the
  saved healthy record is literally titled "healthy policy", so any policy leakage
  into the payload trips the substring. Independently, the frozen output-shape
  snapshot pins the no-candidate payload to exactly {candidateCount, groups, tome}
  (tests/Grimoire.Mcp.Tests/TestData/snapshots/memory_compact_candidates.json) — and
  the pre-existing nullable `warnings` key is also absent there, proving the
  serializer drops nulls rather than writing `"policy": null`.
- **note** — the remaining `"policy"` literal in src/Grimoire.Mcp/Tools/BriefTool.cs:304
  is the brief section *label*, not the knowledge tag — different concept, correctly
  not migrated to `KnowledgeTags.Policy`.

## Checklist

1. **Supersede rule** — PASS.
   - Static, no knob: `KnowledgeSupersedeRule.Flags` is a pure static pair over
     `failedCount >= 2 && failedCount > 3 * workedCount`
     (src/Grimoire.Core/KnowledgeSupersedeRule.cs) — byte-for-byte the contract rule,
     no config surface, no drift.
   - All seven contract edges pinned
     (tests/Grimoire.Core.Tests/KnowledgeSupersedeRuleTests.cs): 2-0 true, 4-1 true,
     7-2 true, 5-1 true; 3-1 false (the `> 3 * worked` boundary), 1-0 false
     (the `>= 2` boundary), 0-0 false. Theory parameters are (failed, worked) —
     argument order matches at the callsite. Record-overload test proves the rule
     reads the denormalized aggregates (4-1 flags, 2-1 with the same failed count
     does not).
2. **Store query** — PASS.
   - Single query, no N+1: one `EXISTS (SELECT 1 FROM json_each(r.tags) …)` filter,
     same idiom the store already uses for tag filtering in `EnumerateAsync`
     (SqliteKnowledgeStore.cs:129). Counts come from `RecordColumns`
     (worked_count/failed_count/last_outcome_at) — no per-record gets.
   - Injection-safe: `$domain`/`$tag` bound via the store's `Bind` helper
     (SqliteKnowledgeStore.cs:246-247), no string interpolation of values; const-SQL
     style matches TopSql/SourceSql. `ArgumentException.ThrowIfNullOrWhiteSpace(domain)`
     guards the input; blank-domain covered by a test.
   - Ordering deterministic: `failed_count DESC, confidence DESC, rowid DESC` — rowid
     is the tiebreak, same pattern as TopSql. Pinned by
     `Policy_OrdersWorstFailuresFirstThenConfidence` (5F/0.4 > 2F > 1F/0.95).
   - Filtering correctness pinned: other-tome policy excluded, untagged excluded even
     with 9 failures, counts/confidence/lastOutcomeAt asserted on the returned row
     (SqliteKnowledgeStoreTests.cs).
3. **MCP** — PASS.
   - Nullable section: `CompactCandidatesView.Policy` is
     `IReadOnlyList<CompactPolicyView>?`; `SupersedeCandidates` returns null on zero
     flagged (CompactCandidatesTool.cs:74-80). Null-omission proven on the wire (see
     aggregate note above). Presence case asserted field-by-field off the parsed
     JsonElement: id/title/workedCount/failedCount/confidence exact values.
   - Description budget: the added clause is exactly 111 chars (measured, matches the
     claim) and is the ONLY description/param text change in the diff — the `tome`
     param description and all other tool consts are untouched (diff-verified).
     `DescriptionBudgetContractTests` green in the run: 16318 + 111 = 16429 / 16500,
     ceiling not raised (DescriptionBudgetContractTests.cs:19 still 16500).
   - Contract snapshot refreshed in the same change and green
     (`Contract_MatchesTheFrozenSnapshot` + `OutputShapes_MatchTheFrozenSnapshots`).
   - No new tool name: same `Build(...)` row in ToolCatalog, same `Name` const; only
     the constructor gained `IKnowledgeStore knowledge`. Tool roster test (exactly 22
     tools) green.
   - Journal clusters unchanged when policy section absent: payload construction order
     and all other members untouched; shape snapshot pins {candidateCount, groups,
     tome} exactly; the absent-case test still asserts 1 cluster renders.
4. **CLI** — PASS.
   - `reflection` wired in the CliApplication verb switch (CliApplication.cs:109) with
     CommandCatalog spec (name/summary/syntax/`[Tome]` flags) and a help-render test
     asserting `Usage: grimoire reflection candidates` + `--tome`.
   - Both families listed: journal clusters via the existing
     `MemoryService.GetCompactionCandidatesAsync` (same path the MCP tool uses),
     policy via `PolicyAsync` + the static rule. Read-only end to end — the only
     writes in the command are to the output TextWriter.
   - No supersede action anywhere in the diff: unknown sub-action (including
     `supersede`) exits Usage, pinned by `UnknownAction_IsUsage`; CommandCatalog
     summary prose explicitly says supersede stays manual. Default positional falls
     through to `candidates` (no action required is also the no-arg behavior —
     reasonable for a single-action verb).
   - Tome fallback (`CliValues.Tome` → `MemoryEngineOptions.DefaultTome` →
     `TomeKey.Normalize`) matches the Brief/Recall/List/Report command pattern; pinned
     by `Candidates_WithoutTheTomeFlag_FallsBackToTheDefaultTome`.
5. **W1 micro-fix** — PASS. KnowledgeCommandTests outcome assertion is now
   header-indexed: column names located by `Array.IndexOf` with existence guards
   (`okColumn.ShouldBeGreaterThan(0)`, `failColumn.ShouldBeGreaterThan(okColumn)`),
   then exact cell values asserted ("1"/"1" for the outcomed row, "0"/"0" for the
   plain row). Not vacuous — a renamed or reordered header now fails loudly, and the
   old `ShouldContain(" 1 ")` substring looseness is gone. Cell splitting on 2+
   whitespace matches the table renderer's actual padding.
6. **KnowledgeTags.Policy adoption** — PASS. BriefService's private
   `PolicyTag = "policy"` const replaced by `KnowledgeTags.Policy` — same literal,
   behavior-preserving; the query in `MeasureCompactionDue`-adjacent policy section
   code is otherwise untouched. No tag-semantics drift: the new const is the single
   Core-level source for the tag, used by the store SQL, all three test fakes, and the
   rule's consumers.
7. **Style/tests/scope** — PASS.
   - Fakes consistent: `PolicyAsync` implemented in all three store fakes with the
     same filter+order shape as the real store; the CLI fake additionally records
     queried domains (`PolicyQueries`), giving a real behavioral assertion (single
     query, correct tome) rather than output-only checking.
   - No comment noise added anywhere in the diff; no `region`s; file placement
     follows existing conventions (CLI tables at `Grimoire.Cli` root next to
     KnowledgeTable, commands under Commands/).
   - No scope creep: no scoring, no auto-supersede, no kn_search/kn_* changes, no new
     MCP tool, CLI verb read-only.
   - No gold-plating: CompactionTable/KnowledgeTable reuse is straight; no
     abstraction layers added over the two-section print.

## Verification

- `dotnet build` — 0 errors.
- Grimoire.Core.Tests 900/900, Grimoire.Infrastructure.Tests 409/409,
  Grimoire.Mcp.Tests 609/609 (budget guard, contract snapshot, output-shape snapshot,
  wire absence/presence tests all green).
- Grimoire.Cli.Tests 473/474 — single red is the documented env flake
  `UiCommandTests.PrettyDisplayUrl_StillProbesTheLoopbackLiteral`, declared not-a-
  blocker for this review.
