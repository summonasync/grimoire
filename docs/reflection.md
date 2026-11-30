# Reflection: the learning loop ritual

The loop that tells a fact whether it worked: outcomes accumulate on policy
knowledge records, stale journal clusters wait to be distilled, and the brief
carries a visible marker when the backlog is worth a pass. Nothing here runs
by itself — grimoire stores and signals, an agent runs the ritual when it
chooses to. This page is the ritual's contract; `skills/grimoire-reflection/`
is the same ritual packed as a crew skill.

## What the loop learns

Outcomes are verdicts on **knowledge records** — `kn_outcome` takes the record
id, a `Worked` / `Failed` / `Neutral` verdict and an optional note, and stores
it with actor provenance. The door is deliberately dumb: no scoring, no decay,
no confidence update. The loop reads its verdicts on policy records (tagged
`policy`); verdicts against ephemeral session memory are noise and the Qdrant
payload carries no outcome fields at all.

Two aggregates — `workedCount` and `failedCount` — are computed on write and
surfaced at read time: `kn_top`, `kn_get`, the CLI knowledge views and the
brief's policy section all carry them. A record that has never been applied
shows zeroes and renders exactly as it did before outcomes existed.

The trigger is a marker, not a schedule. `memory_brief` renders a
`compactionDue` block per tome (`pendingEntries` plus, when the backlog
crossed the threshold, `reflectionDue: true`). The threshold is
`memory.reflectionDueThreshold`, default 10; below it the key is absent and
the payload is byte-identical to the pre-marker shape. When you see the
marker, the ritual is due; when you do not, nothing is.

## The ritual

One pass over one tome, four steps. The pass is idempotent: re-running it
after a completed pass pulls no candidates, finds nothing to consume, and
records nothing.

1. **Pull candidates.** Call `memory_compact_candidates` for the tome (or
   `grimoire reflection candidates --tome <tome>` from a terminal). The
   reply carries the journal clusters — groups of old, similar entries with
   their records, similarity and stalest access time — plus the policy
   section: knowledge records flagged as supersede candidates because their
   failures far outrun successes.
2. **Distill.** Write one `memory_remember` with `kind=Fact` per cluster: the
   cluster's shared statement, self-contained, in English, with the human's
   quotes verbatim as spoken. When the distilled fact replaces a near-duplicate
   older fact, pass `supersedes` with that older record's id — the replacement
   lineage stays walkable through `memory_history`. Distilled facts are
   written back into the same tome the candidates came from, and `scope` is
   not optional: keep the consumed entries' scope, since it is part of both
   the routing and the replay key.
3. **Consume.** `memory_forget` every entry you actually distilled, with a
   reason like `compacted into <new id>`. The tombstone keeps the trail
   auditable; nothing is hard-deleted.
4. **Measure.** `kn_outcome` on the policy records whose behavior you actually
   observed while working — the rule you applied and it held is `Worked`, the
   rule you applied and it misled you is `Failed`, applied with no effect either
   way is `Neutral`. A verdict invents nothing: if the pass gave you no
   evidence about a record, write no verdict for it.

Steps 2 and 3 pair per cluster; step 4 is independent of them and rides on
whatever work you did since the last pass.

## Replay discipline

Grimoire has no `operationId` parameter on any door — replay safety comes from
the writes themselves, and no client-supplied request id exists to lean on. Do
not invent one; the two real mechanisms are:

- **Identical-write replay on the memory face.** A `memory_remember` whose
  content, kind, scope, actor, project and `supersedes` all match a write from
  the same tome inside the idempotency window (24 hours, a code default, not a
  config key) replays the original record instead of creating a twin — the
  reply carries `idempotentReplay: true`. Retrying an interrupted pass is safe;
  a *varied* retry is a new fact, so distill from the cluster text, not from
  your earlier summary of it.
- **Keyed writes on the knowledge face.** `kn_upsert` with an explicit `id`
  rewrites the record in place (version bump, old body stays readable) instead
  of creating a sibling. On the bulk path, `grimoire knowledge import-facts`
  skips memory facts that already have a knowledge record by matching the
  `memory://<id>` provenance — the only source-keyed idempotent promote. A bare
  `promote` re-run is not replay-safe: it creates a second record over the same
  source, so key rewrites by id and never re-promote.
- **What replay does not cover.** `memory_forget` on an already-consumed entry
  answers `forgotten=false` and changes nothing — a safe retry. `kn_outcome`
  has no idempotency at all: a second identical verdict is a second row, so a
  re-run must not repeat step 4 for evidence it already recorded.

## Stop rules

- **Never tombstone entries you did not actually distill.** A tombstone is a
  correction; an undone one loses content that never made it into a fact.
- **Supersede is manual.** The candidates doors only highlight: a policy
  record lands in the policy section when `failedCount >= 2` and
  `failedCount > 3 × workedCount`. Grimoire never supersedes on its own —
  the agent decides, and the supersede itself is a `memory_remember` with
  `supersedes` naming the replaced id.
- **One tome at a time.** Pull, distill and consume within a single tome per
  pass; distilled facts are written back into the same tome. `memory_scry`
  stays a read, never a distillation source.

## Who does what

Grimoire stores memories and knowledge, computes outcome aggregates, clusters
stale journal entries, flags supersede candidates and renders the
`reflectionDue` marker — and stops there. The consumer — the agent — applies
knowledge to real work, observes what happened, and records the verdicts;
grimoire never runs consumer behavior, never schedules the pass, and never
supersedes a record on its own. The marker is a signal to a reader, not an
instruction the service will execute.

## Signals and the doors that answer them

| Signal | Appears in | Meaning |
|---|---|---|
| `pendingCompaction` | `memory_stats` | the whole-store stale-journal backlog in entries, across all tomes |
| `pendingCompactionByTome` | `memory_stats` (opt-in) | the same backlog split per tome — the cheap way to pick the tome to work |
| `compactionDue` | `memory_brief` payload | one tome's pending entry count in the startup payload |
| `reflectionDue` | the `compactionDue` block | that count crossed `memory.reflectionDueThreshold` (default 10) — the ritual is due in this tome |
| `policy` section | `memory_compact_candidates` reply, `grimoire reflection candidates` | policy records flagged by the supersede rule: `failedCount >= 2` and `failedCount > 3 × workedCount` |

## Known rough edge

A tome whose only content is policy knowledge records — no memory records at
all — renders its policy section fully while the brief's empty-tome hint still
appears, because the hint reads the memory store and knows nothing about the
knowledge face. The policy section is real; ignore the hint about the memory
store in that shape. No workaround is promised.

## See also

- `docs/how-it-works.md` — the memory model, the knowledge face and the brief
  budget the ritual rides on.
- `docs/configuration.md` — `memory.reflectionDueThreshold`,
  `memory.policyMaxCount`, `memory.policyMaxTotalChars`.
- `docs/agent-wiring.md` — how an agent resolves its tome in the first place.
- `skills/grimoire-reflection/SKILL.md` — the same ritual as a crew skill.
