verdict: PASS · feature:072 · task:T4

Review of commit 308cbaf (parent e178c7f) — docs/reflection.md + skills/grimoire-reflection/SKILL.md
+ README docs-table row + how-it-works pointer. Docs-only slice, light review: truth, cold-follow,
scope, guards, voice, cross-artifact consistency. All claims spot-checked against the worktree's
shipped source.

## Checklist

1. **Truth vs shipped code** — every named tool, key, default and rule verified in src:
   - Supersede rule `failedCount >= 2 && failedCount > 3 * workedCount` — exact match at
     src/Grimoire.Core/KnowledgeSupersedeRule.cs:6; both artifacts quote it identically.
   - `memory.reflectionDueThreshold` default 10 — MemoryEngineOptions.cs:37 / Infrastructure
     Configuration/MemoryOptions.cs:31; `reflectionDue` renders only when due and the key is
     absent otherwise (BriefTool.cs:93 `due.ReflectionDue ? true : null` + WhenWritingNull).
   - `memory.policyMaxCount` 3 / `memory.policyMaxTotalChars` 500 — MemoryOptions.cs:27/29,
     consumed in BriefService.cs:230/240-245; both documented in docs/configuration.md:49-51.
   - `kn_outcome` — src/Grimoire.Mcp/Tools/KnowledgeOutcomeTool.cs: verdicts Worked/Failed/Neutral,
     optional note, actor provenance, id described as "exactly as returned by a previous kn_ call".
     Not deduplicated: SqliteKnowledgeStore.AddOutcomeAsync (line 318) is a plain INSERT — the
     SKILL's "second row, counted twice" warning is true.
   - `memory_compact_candidates` — CompactCandidatesTool.cs: reply carries `tome`, `groups`
     (MemoryIds, Similarity, StalestAccess, Entries), `policy` (Id/Title/WorkedCount/FailedCount/
     Confidence, null when nothing flagged), warnings; `tome` param optional, omit = resolved tome.
   - CLI `grimoire reflection candidates --tome <tome>` — ReflectionCommand.cs + ReflectionCandidates.cs,
     registered in CommandCatalog.cs:256 with syntax "reflection candidates".
   - Replay semantics — IdempotencyKey.cs hashes tome/scope/kind/actor/project/session/content/
     supersedes; `IdempotencyWindowHours = 24` (MemoryEngineOptions.cs:43) is NOT in the
     Infrastructure config binding nor EngineOptionsMapper nor docs/configuration.md, so "a code
     default, not a config key" is accurate. `idempotentReplay: true` on replay (MemoryService.cs:87,
     RememberResult.cs:11). `memory_forget` replay returns forgotten=false (ForgetTool.cs:17).
     `kn_upsert` with explicit id bumps version, old body stays readable (KnowledgeUpsertTool.cs
     description + id param). `grimoire knowledge import-facts` skips facts whose
     `memory://<id>` provenance already has a record (KnowledgeFactImporter.cs:25-29,
     KnowledgeProvenance.MemoryScheme) — "the only source-keyed idempotent promote" holds.
   - Signals — memory_stats `pendingCompaction` (whole store) and `pendingCompactionByTome` behind
     `includeTomeCompaction: true` (StatsTool.cs:28-29,53); brief `compactionDue` block with
     `pendingEntries` + conditional `reflectionDue` (BriefService.cs:391-409, BriefCompactionSection.cs).
   - Supersede lineage walkable via memory_history ("full replacement lineage", HistoryTool.cs:15).
   - Known rough edge — true as written: BriefTool.IsEmpty (line 170) reads only memory-face states
     (Persona/Facts/Tombstones/Journal/Daily), so a policy-only tome keeps the
     "tome is empty — use memory_scry" hint (BriefTool.cs:141,78) while the Policy section still
     renders (BriefTool.cs:83, independent of IsEmpty).
   - No invented names found anywhere in either artifact.

2. **AC6 cold-follow** — executable end-to-end from the two files: pull (tool + args + CLI
   alternative + reply fields + empty-reply stop), distill (memory_remember, kind=Fact, tome from
   the reply's `tome` field, supersedes rule, verbatim-quote rule, collect memoryId), consume
   (memory_forget, reason template `compacted into <new id>`), measure (kn_outcome, three verdict
   values, id source, evidence-or-no-verdict rule). Order, stop rules and replay discipline are all
   explicit. One required argument is left to the agent: see WARN-1.

3. **Scope / responsibility split** — "Who does what" paragraph present in docs/reflection.md and
   mirrored as a section in SKILL.md: grimoire stores/aggregates/clusters/flags/signals, the
   consumer applies and measures, grimoire never runs consumer behavior. Matches spec scope 6.
   No scheduling language (every occurrence of "schedule(d)" in both files is a negation);
   `memory_reflect` appears nowhere — D6 respected (not even as a deferred mention).

4. **README / how-it-works** — exactly one Docs-table row added (README.md:96), MCP tool table
   untouched (diff touches one README line; ReadmeToolTableTests count-based guard unaffected and
   reported green: Grimoire.Mcp.Tests 609/609). how-it-works gains one pointer sentence inside the
   existing knowledge paragraph (docs/how-it-works.md:130-131), no structural change.

5. **Voice / style** — English, plain and honest, matches the 071 how-it-works register
   ("the door is deliberately dumb" carried over consistently). "Known rough edge" section present
   with the policy-only-tome honesty sentence and no workaround promised. No marketing.

6. **Cross-artifact consistency** — same rule constants (>= 2, > 3x) in both; same stop rules
   (never tombstone undistilled, manual supersede, one tome per pass, scry is read-only; SKILL adds
   a fourth "runs when you choose" rule consistent with the docs intro). No contradictions found.
   Honesty-point coverage is asymmetric: see WARN-2.

## Findings

- **WARN-1** — docs/reflection.md:47-52 (step 2) and skills/grimoire-reflection/SKILL.md (step 2):
  the ritual never pins `scope` for the distilled `memory_remember` write, though scope is a
  required argument and part of the idempotency key (IdempotencyKey.cs:12). A cold-following agent
  must guess Project/Global/Personal, and a varied scope choice on retry also breaks
  identical-write replay. One clause fixes it ("scope follows the cluster's entries" or
  "Project-scope unless the cluster says otherwise"). Not a blocker: memory_remember's own
  description teaches the scope semantics, and the ritual's facts are durable by definition.
- **WARN-2** — honesty points live in SKILL.md only: the `memory_forget` replay no-op
  (forgotten=false) and the `kn_outcome` not-deduplicated warning (check kn_get before re-running
  step 4) have no counterpart in docs/reflection.md's Replay discipline section — which does carry
  the analogous "a bare promote re-run is not replay-safe" warning, so the omission reads as an
  oversight rather than deliberate scoping. AC6 reads the two files together so the cold-following
  agent still gets the warning; the depth page should carry the kn_outcome sentence.
- **note** — SKILL.md:10 "Three memory calls and kn_outcome — no other doors" vs its own replay
  section instructing a `kn_get` read (and memory_brief/memory_stats as signals). Contextually
  "doors of the pass" vs read aids; wording tension only.
- **note** — both artifacts list the identical-write fields without `sessionId`, which also feeds
  the idempotency key (IdempotencyKey.cs:17). Accurate for the ritual's durable (non-Session-scope)
  writes where sessionId is null; a Session-scoped distillation would break cross-session replay —
  not a shape the ritual produces.

## Verdict

PASS. The two artifacts are truthful against the shipped code, self-contained enough to execute
cold, respect D6 and the no-scheduling constraint, and the README/how-it-works edits are exactly
as scoped. WARN-1 and WARN-2 are one-line doc fixes worth folding into a later docs touch-up, not
reasons to hold this slice.
