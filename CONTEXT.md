# CONTEXT — Grimoire

> Working title was "Deepmemo"; renamed to **Grimoire** everywhere on 2026-10-17 (ADR-006) —
> repo, board project (GRR number prefix) and on-disk directory included.

## What this is

Grimoire is a local agent memory service: short-term (session), long-term (project/global)
and personal memory for AI coding agents, plus the tooling around it. One binary, three faces:

- **MCP server** (`grimoire mcp`, stdio) — the agent-facing surface: the memory tools
  (`memory_remember`, `memory_recall`, `memory_brief`, `memory_scry`, `memory_forget`,
  `memory_history`, `memory_restore`, `memory_list`, `memory_persona_get`,
  `memory_compact_candidates`, `memory_digest`, `memory_note`, `memory_stats`,
  `memory_tome_create`) plus the knowledge tools (`kn_top`, `kn_search`, `kn_get`,
  `kn_upsert`, `kn_link`, `kn_outcome`) and the registry doors (`projects`,
  `session_identity_set`) — 22 tools. Memory tools take a `tome` param; omit it to work
  in your resolved tome (see Tomes below). The knowledge tools that address one record
  (`kn_get`, `kn_link`, `kn_outcome`) take its id instead.
- **Local web server** (`grimoire serve`, loopback HTTP + static SPA) — the human-facing
  surface: browse/search/edit memories, manage the tome shelf (create manifests, edit
  descriptions, purge a tome behind a typed confirmation), edit persona, scry across
  tomes, view settings and stats, read recent MCP handshakes at `GET /api/sessions`; also
  runs the background GC sweep and the handshake retention sweep.
- **CLI** (`grimoire <command>`) — management and scripting: `init` (with `--agent` to claim
  a directory), `install` (upsert the managed routing block into agent home memory files),
  `remember`, `recall`, `brief`, `report` (the evening read of the day's daily notes), `scry`,
  `list`, `forget`, `gc`, `persona`, `stats`, `config`, `projects` (the project registry behind
  project tags).

The MCP tool surface is frozen by contract snapshots: `tests/Grimoire.Mcp.Tests/TestData/snapshots/<tool>.json`
pins each tool's title, description, annotations, input schema and the output shape observed
through the real transport, and `McpToolContractTests` turns any drift red — including a new
tool without a snapshot and a stale snapshot for a removed tool. To change a tool
intentionally: change the tool and update its snapshot in the same change (rerun the
contract tests with `GRIMOIRE_UPDATE_TOOL_SNAPSHOTS=1` to regenerate), so review sees the
contract diff in that JSON. The teaching-keyword pins in the same test class stay — they
guard teaching quality the snapshots cannot express.

Memories live in one Qdrant instance (vectors + payload metadata); all three faces are
independent clients of it. The knowledge face lives outside that store: an embedded SQLite
database (`knowledge.databasePath`, default `~/.grimoire/knowledge.db`) that needs no
service. There is no internal hub and no IPC between faces — for memories, Qdrant is the
single source of truth; for knowledge, the SQLite file is. `serve` is optional: the MCP and
CLI faces work with only Qdrant running, and knowledge reads work with neither.

## Solution shape

One deployable (self-contained .NET 10 binary). Projects:

```
Grimoire.Cli (entry exe) ── hosts `mcp` and `serve` faces, routes management commands
├── Grimoire.Mcp           stdio MCP server (ModelContextProtocol SDK)
├── Grimoire.Api           Kestrel loopback host: minimal API + static SPA + GC sweep
├── Grimoire.Infrastructure Qdrant store, SQLite knowledge store, Ollama embeddings, config
└── Grimoire.Core          domain + ports (IMemoryStore, IEmbeddingProvider, IClock)
web/                       Next.js static-export SPA, served by Grimoire.Api
```

Dependency direction: `Core ← Infrastructure / Mcp / Api ← Cli`. `Mcp` and `Api` never
reference each other.

## Memory model

Every memory is a point in one Qdrant collection: a vector (embedding of the content) plus
a payload. Two orthogonal dimensions:

| | `journal` — subjective, append-heavy, in-the-voice-of-the-writer | `fact` — curated, edit-with-provenance |
|---|---|---|
| `session` (TTL, short-term) | session observations | — |
| `project` (long-term) | agent notes on a project | standing project decisions |
| `global` (long-term) | cross-project "the human said X" | cross-project encyclopedia |
| `personal` | user habits/tastes | **persona** (identity / tone / preferences / rules) |

- Every write carries **actor provenance** (agent alias+vendor, or `human`).
- **Recall is hybrid**: vector similarity × recency decay × importance, filtered by
  scope/kind/tags, active records only.
- **Tomes partition records** (ADR-007): a tome is a persona/tenant container keyed by the
  writer's actor alias. Each tome owns its persona document, facts and journal; several
  agents may share one tome (crew case), product assistants get one each. The default tome
  is `default`; keys are kebab-case. An agent's tome resolves by chain: explicit param →
  `GRIMOIRE_TOME` → `GRIMOIRE_ACTOR` alias → the AGENTS.md claim block (`grimoire init
  --agent`) → clientInfo actor → configured default.
- **Manifests name what a tome is for** (ADR-008): a light registry in a separate
  vector-less Qdrant collection (`grimoire-manifests`) holding `key`, `description`
  (1..280 chars, the routing hint) and `createdBy`. Agents create a tome via
  `memory_tome_create` only when nothing on the brief's tome table fits; records without
  a manifest stay first-class (a tome exists with a manifest or ≥1 record). Manifest
  failures degrade reads (brief carries a note) and never block memory paths.
- **Session handshakes are a registry, not memories**: an observation log the MCP face
  writes — one row per connection, recorded on its first request — that only `serve` reads
  and prunes. It is a sibling of the manifest shelf, not a tenant of the memory collection:
  its own vector-less Qdrant collection (`grimoire-sessions`, derived from `qdrant.collection`
  and overridable with `qdrant.sessionCollection`), no embedder, no payload indexes, and
  newest-first retrieval done reader-side over a collection bounded by retention. The aging
  knob is `sessions.retentionHours`; unset means it follows `memory.sessionTtlHours`. The
  sweep that applies it is registered in the serve process only. Reads degrade (empty list
  plus a reason), writes fail loudly. No fact surface — recall, list, digest, brief, scry —
  can see a registry row, and the surface reports observed handshakes, never presence: a
  connection that sends no request is never recorded, `sessionId` is null on stdio, and a
  client that reports no identity is stored with the actor chain's `unknown` alias.
- **Persona** is a first-class structured document in the personal scope of a tome, edited
  by humans (UI/CLI), read by agents via `memory_persona_get`.
- **Scry is the one cross-tome door** (ADR-007): `memory_scry` reads other tomes at query
  time — facts by default, journal opt-in, session never, anonymous by default
  (`light`/`full` attribution opt-in); the store always keeps full provenance.
- **Knowledge is the fourth face** (feature 071), outside the table above: versioned,
  FTS5-searchable records of fact in an embedded SQLite database — no vectors, no scopes,
  no recall scoring. The maturity ladder is journal → fact (memory compaction) → knowledge
  (the promote path): `kn_upsert` with `sourceMemoryId` stamps provenance `memory://<id>`
  and leaves the source memory Active; Qdrant near-duplicates warn instead of blocking.
  Edges are typed relations between records; outcomes are dumb verdicts (`Worked` /
  `Failed` / `Neutral`) — no scoring, no decay.

## Standing rules

- **No silent deletes.** `forget` writes a tombstone (status + reason + timestamp). Hard
  delete is GC's job only: expired **Active** session records and aged tombstones — plus the
  human-only console purge of a whole tome (records in every status + manifest), gated
  by a typed confirmation of the tome key (ADR-005 amendment). A session record past its TTL
  that is superseded or tombstoned-but-young stays: TTL reaping is Active-only by decision,
  because corrections are read through `SupersededBy` chains, and GC reports the leftover
  count (`RetainedPastTtl`) instead of pretending it is zero (ADR-005, 2026-11-13 amendment).
  Agents stay tombstone-only.
- **Loopback only.** The HTTP face binds `127.0.0.1` — that is the security boundary.
  Never bind a public interface without a new ADR.
- **Tome isolation.** Writes are tome-bound and never cross tomes; reading another tome you
  own and `memory_scry` are the deliberate doors (ADR-007). Session scope never crosses
  tomes at all.
- **Explicit writes only** in v1 — no auto-extraction from transcripts (ADR-003).
- **Daily notes: write-once.** A daily note is written once, by one call, into grimoire — tagged
  `daily-notes`, actor = the writing session's alias. The evening read (`grimoire report`) is a
  read, not a second write; the same note never lands in two surfaces. `report` reads the engine
  default tome — `MemoryService.ResolveTome` with no explicit tome, so the configured default —
  and ships no `--tome` flag, which is why the printed tome is what tells "no notes yet / wrong
  tome" apart from a broken tool. Overmind keeps decisions, guards, gates and park notes — not
  the note bodies.
- **Board and memory link, they don't duplicate.** A board entity points at the durable fact with
  `pointer: grimoire://memory/<id>` in its body; the grimoire record points back with the tag
  `overmind://entry/<uuid>`.
- **Two memories, one truth.** Durable truth lives in grimoire only. A runtime's own file memory
  (auto-memory and analogues) is an ephemeral cache that LINKS instead of copying fact content;
  on conflict, grimoire wins. (Owner ruling 2026-11-03 — an unrecorded contract, not a
  duplication bug; folded into feature 048 on 2026-11-12.)
- **The core never runs an LLM.** Journal → fact compaction works as: the core detects
  candidates (`memory_compact_candidates` — clustering + staleness over stored embeddings,
  pure math), an agent client distills them into `kind=fact` records (`sources` provenance)
  and tombstones the consumed journal entries; `memory_stats` reports `pendingCompaction`.
  The next maturity step is agent-driven too: the fact → knowledge promote path
  (`kn_upsert` with `sourceMemoryId`, `grimoire knowledge promote`) copies with provenance
  and never retracts the source.
  A dedicated memo-agent process is a v2 option, not v1.
- **Payload schema is additive-only** — it is a contract for stored data (ADR-005).

## Stack

| Layer | Technology |
|---|---|
| Runtime | .NET 10 / C# 14, single solution `Grimoire.sln` |
| Store | Qdrant (docker compose in `deploy/`) for memories; SQLite via Microsoft.Data.Sqlite for the knowledge face (embedded file, no service) |
| Embeddings | Ollama (default adapter) behind `IEmbeddingProvider`; ONNX in-proc adapter planned |
| MCP | ModelContextProtocol C# SDK (stdio) |
| HTTP | ASP.NET Core minimal APIs, loopback bind |
| SPA | Next.js 16 static export, React 19, TypeScript strict, Tailwind 4, React Query 5, FSD |
| Tests | xUnit + Shouldly + NSubstitute, `tests/` mirrors `src/` |

## Origin

Extracted from the Overmind board feature `132-deep-memories` (cross-project agent memory:
journal + encyclopedia) into a standalone product. Feature 132 remains on the Overmind board
as the Overmind-side integration point (startup recall in briefing tools); whether Overmind
later consumes Grimoire via MCP is the Overmind project's decision. Named via a 7-round
naming tournament (see `audits/naming-tournament-2026-10-17.md`, ADR-006).

## Docs

- `STRUCTURE.md` — repo layout and conventions
- `TECHNICAL-SOLUTIONS.md` — ADRs (decision history)
- `AGENTS.md` — agent entry point
- `BACKLOG/` — read-only mirror of the Overmind board (never hand-edit)
