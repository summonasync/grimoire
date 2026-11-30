---
name: grimoire-reflection
description: "Run the grimoire reflection ritual: distill stale journal clusters into facts, consume the distilled entries, and record Worked/Failed/Neutral outcomes on policy knowledge records. Use when memory_brief carries compactionDue with reflectionDue=true, when memory_stats reports a pendingCompaction backlog, or when the agent chooses to run a deliberate learning-loop pass over one tome."
---

# grimoire-reflection — the learning loop pass

Distill stale journal clusters into durable facts, retire the consumed
entries, and let policy knowledge records learn whether they worked. Three
memory calls and `kn_outcome` — no other doors, nothing scheduled, nothing
automatic. Full background: `docs/reflection.md` in the grimoire repo.

## When to run it

- `memory_brief` rendered a `compactionDue` block with `reflectionDue: true`
  for your tome (the backlog crossed `memory.reflectionDueThreshold`, default
  10 pending entries).
- `memory_stats` reports `pendingCompaction` above zero and you want the
  per-tome split (`includeTomeCompaction: true` → `pendingCompactionByTome`).
- You choose to run a deliberate pass — the ritual never fires on its own and
  grimoire never schedules it.

## The pass — one tome, four steps

1. **Pull candidates.** `memory_compact_candidates` (omit `tome` for your
   resolved tome, pass `tome` to work another tome you own). The reply carries
   `groups` (journal clusters: entry records, similarity, stalest access) and
   `policy` (knowledge records whose failures far outrun successes). The CLI
   door instead: `grimoire reflection candidates --tome <tome>`. Empty
   `groups` and no `policy` — the pass is done, stop here.
2. **Distill.** One `memory_remember` per cluster: `kind: "Fact"`, the
   cluster's shared statement as one self-contained English text, written back
   into the same tome you pulled from (`tome` = the reply's `tome` field).
   Keep the human's quotes verbatim as spoken; never store secrets. When the
   distilled fact replaces a near-duplicate older fact, set `supersedes` to
   that older record's id. Collect each reply's `memoryId`.
3. **Consume.** `memory_forget` every entry you actually distilled, reason
   `compacted into <new id>` with the distill-step id filled in. Cluster
   entries from step 1 plus, where you superseded, nothing extra — the
   supersede door retired the replaced fact itself.
4. **Measure.** `kn_outcome` per policy record whose behavior you actually
   observed in your own work: `verdict` `"Worked"` / `"Failed"` /
   `"Neutral"`, optional `note` with the concrete context, `id` = the
   record's id as returned by a `kn_` call. No evidence about a record — no
   verdict for it. The flagged candidates in `policy` are input to your
   judgment, not verdicts you owe.

## Replay discipline

Grimoire takes no `operationId` parameter anywhere — do not invent one. An
interrupted pass is retried by re-running it:

- An identical `memory_remember` (same tome, kind, scope, actor, project,
  content, `supersedes`) inside the 24-hour idempotency window replays the
  original record (`idempotentReplay: true`) instead of creating a twin.
  Distill from the cluster text, not from a varied paraphrase of your earlier
  write — a varied retry is a new fact.
- `memory_forget` replay is an honest no-op: an already-forgotten id comes
  back `forgotten=false`, nothing lands twice.
- `kn_outcome` is not deduplicated: the same verdict re-run lands a second
  outcome row and the aggregates count it twice. Before re-running step 4,
  `kn_get` the record and check the outcomes already on it.

## Stop rules

- Never tombstone entries you did not actually distill. A tombstone without
  its fact is lost content.
- Supersede is manual: the doors only highlight candidates (`failedCount >= 2`
  and `failedCount > 3 × workedCount`). The supersede itself is a
  `memory_remember` with `supersedes` naming the replaced id — grimoire never
  supersedes on its own.
- One tome per pass. Distilled facts are written back into the same tome;
  `memory_scry` is a read, never a distillation source.
- The pass runs when you choose to. The marker is a signal to a reader, not
  an order — a backlog you decide not to work now is a legitimate answer.

## Responsibility split

Grimoire stores, aggregates, clusters, flags and signals. You apply the
knowledge, observe the outcome and record the verdict. Grimoire never runs
consumer behavior, never schedules this pass, never supersedes a record by
itself — and `kn_outcome` verdicts belong on policy knowledge records, not on
ephemeral memory (the store carries no outcome fields on Qdrant points).
