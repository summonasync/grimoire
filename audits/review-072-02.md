verdict: PASS · feature:072 · task:T1

# review-072-02 — T1 "Applicable policy section in memory_brief" (hard review)

Worktree: /mnt/Data/Git/Kit/Grimoire/.claude/worktrees/072-teron
Commit under review: 717bc85 (base 91e0a6d + T0 6cc0063 + review-072-01)
Task artifact: b6f05113-be79-4aa1-bb95-ffe4a11881f2 (order 2) · Spec: a6a29f09 (scope 2, D4)

## Verdict

PASS. The policy section is additive-only, budget-isolated by construction, and every
claim in the task contract is pinned by a test on both the Core level and the real MCP
wire. No blockers. Two WARNs (one pre-existing sharp edge extended, one adjudicated
hint gap) and three notes below.

## Checklist

| # | Item | Result | Evidence |
|---|------|--------|----------|
| 1 | Budget isolation | PASS | BriefService.cs:152-177 — the policy walk uses its own `policyRemaining` and never mutates `remaining`; it runs after every Fit/purse walk, so facts/journal/tombstones/persona/tomes are structurally incapable of seeing a different budget. `Brief_PolicySection_NeverConsumesTheSharedFactsPurse` (BriefServiceTests.cs:1560) discriminates: under a shared purse the journal entry would drop. Snapshot hashes (SHA-256 over canonical JSON, BriefServiceTests.cs:1686) unchanged — Core 890/890 green without re-pinning. |
| 2 | Omission accounting | PASS | Over-purse policy → `BriefSectionState.Omitted` + `omitted.Add(Policy)` + digest lines with `BriefOmissionReason.SectionBudget` (BriefService.cs:157-177, 258-268). Digest order Facts/Tombstones/Journal/Daily/Policy preserved (BriefOmissionDigest.cs:19-28, Policy appended last); MCP test asserts `["daily","policy"]` key order and `omitted.Last() == "policy"` on the real wire. No-policy tome: `Brief_TomeWithoutPolicyRecords_SerializesNoPolicyKey` asserts no `"Policy"` in canonical payload; MCP `Brief_TomeWithoutPolicyRecords_CarriesNoPolicyKeyAtAll` asserts the key is absent from the live payload; snapshot hashes byte-identical, no re-pin. |
| 3 | Selection semantics | PASS | `KnowledgeListQuery { Domain = tome, Tags = ["policy"] }` (BriefService.cs:219-223); Confidence DESC → UpdatedAt DESC → Id ASC tiebreak, `Take(Math.Max(0, PolicyMaxCount))` clamp (BriefService.cs:228-232). Both filters proven against the real store (MCP foreign-domain and foreign-tag tests). |
| 4 | Config | PASS | Exact-name keys `policyMaxCount`/`policyMaxTotalChars` on MemoryOptions → EngineOptionsMapper 1:1 (no aliasing) → MemoryEngineOptions defaults 3/500. Tests pin file binding, env binding (`GRIMOIRE_MEMORY__POLICYMAX*`) and absent-key defaults. Docs rows match the `memory` table shape (docs/configuration.md:49-50). |
| 5 | Wire contract | PASS | `BriefView.Policy` nullable, matching the existing nullable-section pattern (serializer omits nulls); Core side carries explicit `[JsonIgnore(WhenWritingNull)]` on PolicyState/PolicyItems. `BriefTool.Description` and `StartupContract` untouched — DescriptionBudgetContractTests (16500 ceiling) green in Mcp 605/605. No Qdrant/infrastructure payload files in the diff (only the config record). `ToSectionName` maps Policy → "policy" consistently. |
| 6 | IsEmpty gap (obstacle c) | PASS with WARN | Adjudicated below — not a blocker. |
| 7 | Red flags | PASS | No scope creep: read-only collect, no scoring, no supersede, no writes. Comments are rationale-bearing (purse/floor/order decisions), consistent with the file's existing voice. Fake store grew a minimal `Seed` helper; real-contract coverage comes from the MCP tests against the actual store. |

## Findings

### WARN-1 — negative purse crashes the brief (pre-existing pattern extended)
- Location: src/Grimoire.Core/BriefService.cs:247 (`record.Body[.._options.PolicyMaxTotalChars]`)
- What: a negative `PolicyMaxTotalChars` config combined with a body over the never-truncate
  floor (300) makes `Cuts` true and the range slice throws ArgumentOutOfRangeException at
  brief time. The purse walk clamps (`Math.Max(0, ...)` at :157) but the slice does not.
- Why not a blocker: identical latent pattern already exists for journal (`CapEntry`,
  BriefService.cs:742, `BriefMaxEntryChars`) — this task extends an existing convention,
  it does not introduce it; the failure is loud, not silent; it requires a nonsensical
  negative config value no validation layer currently admits as meaningful.
- Fix (follow-up, not this task): clamp in `PolicyEntry`/`CapEntry` or validate in
  `EngineOptionsMapper` the way `ReindexBatchSize` is clamped.

### WARN-2 — policy-only tome renders the "tome is empty" hint (obstacle c, adjudicated)
- Location: src/Grimoire.Mcp/Tools/BriefTool.cs:162-167, 133, 78
- What: a tome whose only content is policy knowledge records (no persona, facts,
  tombstones, journal, no daily window) satisfies `IsEmpty` → hint appends
  "tome is empty — use memory_scry for cross-tome context" directly above a populated
  policy section.
- Why not a blocker:
  1. `IsEmpty` gates hint text about the MEMORY store, and its five inputs
     (Persona/Facts/Tombstones/Journal/Daily) are all genuinely Empty in that scenario —
     the claim is true, not false. Policy lives in the knowledge store, a different
     surface that `memory_scry` cannot read; the hint's advice stays accurate.
  2. No data loss and no contradiction inside the payload: the policy section renders
     fully with its rationale note explaining its own source.
  3. Rewording the hint would change startup wire text for a class of tomes — beyond
     scope 2's additive-only discipline. The combination is real but rare.
- Fix (follow-up): a one-line mention in T5's docs page ("policy section may appear in an
  otherwise-empty tome"), or a micro-task rewording `EmptyTomeHint` to "memory is empty"
  if the owner wants wire-text precision. Route via T4/T5, do not reopen T1.

### note-1 — purse-as-body-cap semantics (obstacle b, accepted)
Per-item body cap IS `PolicyMaxTotalChars` (no separate entry knob was specified anywhere
in the task or spec). One rule can therefore consume the whole purse; later rules land in
the digest. Floor-covered bodies stay whole, overshoot the purse, and are named in the
digest (never truncated). This diverges from journal (separate `BriefMaxEntryChars`) but
the divergence is forced by the spec giving no knob, is deterministic, is documented in a
code comment (BriefService.cs:237-239), and is pinned by two tests
(`Brief_PolicyBodyUnderTheNeverTruncateFloor_StaysWholeAndOvershootsIntoTheDigest`,
`Brief_PolicyBodyOverThePurseCap_IsCutWithTheTruncatedFlag`). Accepted.

### note-2 — count-clamped policy records leave no digest line
Records beyond `PolicyMaxCount` are dropped before the purse walk and appear nowhere —
unlike facts/journal, whose limit-drops get digest lines with reason `ReadLimit`. This
follows the task contract literally ("take PolicyMaxCount, walk..., remainder → digest")
and matches the digest philosophy stated at BriefService.cs:61-64 ("records that were
never in the running... stay out of the digest"). Pinned by
`Brief_PolicyCap_TakesTheTopCountAndLeavesTheTrimOutOfTheDigest`. Deliberate; no action.

### note-3 — budget-isolation proof is structural plus regression, not a payload diff
The isolation guarantee follows from `remaining` never being in the policy block's scope,
the purse test would red under a shared purse, and the unchanged snapshot hashes pin
byte-identity for the fixture payloads. A dedicated "identical payload with vs without a
policy record" comparison test would be marginally stronger but is not required.

### flake — UiCommandTests.PrettyDisplayUrl_StillProbesTheLoopbackLiteral
Reproduced in this run solo (Cli 465/466; the single red), consistent with the coder's
base-91e0a6d reproduction claim and the T0 obstacle note. Environmental (loopback health
probe); not a blocker, already documented on both landed tasks.

## Test evidence (run by reviewer)

- Grimoire.Core.Tests: 890/890 passed (21 s) — includes 9 new policy tests, snapshot
  hashes unchanged.
- Grimoire.Mcp.Tests: 605/605 passed (3 s) — includes 4 new wire tests + description
  ceiling contract.
- Grimoire.Cli.Tests: 465/466 — the single red is the documented environmental flake above.
- No source or test files were modified during the review; worktree clean at 717bc85.

## Obstacle adjudications

- (a) Third build site BriefBudget — accepted, correct catch. All four `new BriefService`
  sites (ToolCatalog.cs:41, CliServices.cs:83, BriefBudget.cs:16, TestServices.cs:83) plus
  the Core test factories updated with the same singleton `IKnowledgeStore`; grep confirms
  no other construction sites exist.
- (b) Purse-as-body-cap + never-truncate floor — accepted as spec-faithful (note-1).
- (c) IsEmpty gap on policy-only tomes — adjudicated WARN-2, documented note, follow-up
  routed to T5 docs or a micro-task; not a T1 blocker.
- (d) Flake solo datapoint — verified reproduced in the reviewer's run; environmental;
  accepted.
