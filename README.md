```
{  ·  ·  ·  ·  ·  }
 |   .-------.   |
 ·   | {:·:} |   ·
 |   '-------'   |
 ·      |·|      ·
{  ·  ·  '·'  ·  }

 ██████╗ ██████╗ ██╗███╗   ███╗ ██████╗ ██╗██████╗ ███████╗
██╔════╝ ██╔══██╗██║████╗ ████║██╔═══██╗██║██╔══██╗██╔════╝
██║  ███╗██████╔╝██║██╔████╔██║██║   ██║██║██████╔╝█████╗
██║   ██║██╔══██╗██║██║╚██╔╝██║██║   ██║██║██╔══██╗██╔══╝
╚██████╔╝██║  ██║██║██║ ╚═╝ ██║╚██████╔╝██║██║  ██║███████╗
 ╚═════╝ ╚═╝  ╚═╝╚═╝╚═╝     ╚═╝ ╚═════╝ ╚═╝╚═╝  ╚═╝╚══════╝
```

**One shared memory. Every agent. Every project.**
*The book the summoner writes results into.*

`await SummonAsync();` — part of the summoner's kit
overmind · **▸ grimoire** · squeezr · synchro · summonasync studio

---

## What it is

Persistent memory for AI coding agents — decisions, preferences, "the human
said X" — written down, searchable, surviving sessions, projects and agents.
Local-first, no cloud, no LLM in the core: it stores, scores and clusters;
the agents do the thinking.

One binary, three faces:

| Face | Command | Who uses it |
|---|---|---|
| MCP server | `grimoire mcp` (stdio) | AI agents — anything speaking MCP |
| Web console | `grimoire serve` (loopback HTTP + SPA), opened by `grimoire ui` | the human |
| CLI | `grimoire <command>` | scripts and quick queries |

## Why it exists

A developer with an agent crew can hold more context in flight — only if the
crew carries what it learns between sessions and projects. Otherwise the
explanation is the work. Overmind holds what one project knows; Grimoire is
the layer that survives the session — and every other project.

## The name

Seven rounds, seven themed universes, one user vote.
[The bracket](audits/naming-tournament-2026-10-17.md) is part of the repo
history. A grimoire is the agent's book of spells — everything it learned
about you, written where the next session can find it.

## Trade-offs

Read these before adopting; they weigh the same as the feature list.

- Semantic recall needs Qdrant + an embedding server (Ollama, or any
  OpenAI-compatible endpoint) — Docker and one model download before the
  memory gets smart.
- Loopback-only HTTP by design: no remote console, no phone, no team view.
- Young: 0.x. Contracts are described as frozen; a 0.x is a 0.x.
- Value depends on discipline — an unwritten memory store is an empty room.

## Install

Self-contained binaries with the web console inside the archive — no SDK, no
clone. Grab `install.sh` + your platform archive from
[GitHub Releases](https://github.com/summonasync/grimoire/releases/latest)
and run it (Windows: `install.ps1` under `pwsh`). Flags, defaults,
idempotence and the from-source path: **docs/installation.md**.

## Quickstart

```bash
# 1. Local infrastructure (Qdrant + Ollama, loopback only)
docker compose -f deploy/docker-compose.yml up -d
ollama pull qwen3-embedding

# 2. First run
grimoire init     # config + collection, then probes the model — loud remedy when missing
grimoire serve    # console on http://127.0.0.1:4770
grimoire ui       # opens the console in your browser

# 3. The day's read
grimoire report           # evening report of daily notes, grouped by actor
grimoire brief --daily    # the same day folded into the startup brief
```

## Docs

| Read | For |
|---|---|
| [docs/installation.md](docs/installation.md) | binary channel per OS, from source, first run |
| [docs/agent-wiring.md](docs/agent-wiring.md) | MCP registration, actor/tome chains, teaching block, SessionStart hook |
| [docs/how-it-works.md](docs/how-it-works.md) | memory model, tomes, scoring, corrections, brief budget, handshakes, knowledge store, tool table |
| [docs/reflection.md](docs/reflection.md) | the reflection ritual: outcomes on policy records, distill → consume → measure, replay discipline, signals |
| [docs/configuration.md](docs/configuration.md) | every key, default, env override and refusal |
| [docs/troubleshooting.md](docs/troubleshooting.md) | missing model, dead stores, port fights, SPA skew |
| [docs/platform-support.md](docs/platform-support.md) | what runs where — honestly |

System shape and decisions live in `docs/how-it-works.md`, `STRUCTURE.md` and
`TECHNICAL-SOLUTIONS.md` (ADRs); work tracking lives on the Overmind board.

## MCP tools

| Tool | What it is for |
|---|---|
| `kn_top` | top knowledge records of one tome, ranked by confidence then recency |
| `kn_search` | full-text search over knowledge records (SQLite FTS5, prefix-matched terms) |
| `kn_get` | one knowledge record whole — body, version history, edges, outcomes |
| `kn_upsert` | create or rewrite a knowledge record; a rewrite bumps the version, the old one stays readable; `sourceMemoryId` switches to the promote path |
| `kn_link` | upsert a typed edge between two records (`supports`, `contradicts`, …); dangling endpoints are rejected |
| `kn_outcome` | record a verdict (`Worked`/`Failed`/`Neutral`) on a record — stored with actor provenance, no scoring |
| `memory_brief` | one-call startup brief: persona, top facts, recent journal, tombstone digest; `daily: true` folds in the day's `daily-notes` |
| `memory_compact_candidates` | journal clusters worth distilling into facts |
| `memory_digest` | everything one tome knows about a topic — facts, still-news journal, tombstones that used to be true |
| `memory_forget` | retract with a reason (tombstone, never delete) |
| `memory_history` | the full supersede chain before you trust or overwrite |
| `memory_restore` | reverse a correction that was itself a mistake |
| `memory_list` | browse recent active memories by filter |
| `memory_note` | zero-ceremony journal write; neighbor-vote topic stamping — pass an explicit `topic` for anything you will ask about by topic |
| `memory_persona_get` | read the tome's persona document |
| `memory_recall` | hybrid-scored search before you assume |
| `memory_remember` | the durable write door: journal vs fact routing, scope choice, project identity rules |
| `memory_scry` | the one deliberate cross-tome read |
| `memory_stats` | counts, `pendingCompaction`, provider health, `serverVersion` |
| `memory_tome_create` | open a tome when nothing fits; the description is the routing hint |
| `projects` | read and amend the alias→workspace registry behind project-scope writes |
| `session_identity_set` | say who is talking — this session's actor alias and vendor for write provenance |

Twenty-two tools, pinned by wire-level contract snapshots and guarded against
drift by `ReadmeToolTableTests`; the full per-tool prose lives in
[docs/how-it-works.md](docs/how-it-works.md).

Topic stamping on `memory_note` has three knobs and none of them is a config
key: `NearTopicSimilarityThreshold` (0.75) decides which neighbors are near
enough to vote, `TopicAgreementCount` (2) how many must name the same topic,
and `TopicConfidenceThreshold` (0.8) the winner's own similarity required
before the stamp lands. They are defaults on `MemoryEngineOptions` — retuning
one means editing the default where it is declared.

The same knowledge store from the other two faces — `grimoire knowledge`:

```bash
grimoire knowledge list                     # table of records (--tome/--tag/--since/--until/--limit)
grimoire knowledge get <id>                 # one record: versions, edges, outcomes
grimoire knowledge top <tome>               # confidence-then-recency ranking
grimoire knowledge search <query>           # FTS5 match over title and body
grimoire knowledge upsert <body> --title <text> [--confidence 0.9] [--id <guid>]   # rewrite bumps the version
grimoire knowledge link <from> <to> <relation>
grimoire knowledge promote <memory-id>      # memory record → knowledge; source stays Active, near-dups warn
grimoire knowledge import-facts [--apply]   # bulk promote every fact of a tome; dry-run by default
grimoire knowledge export [--out file]      # jsonl, filterable like list
```

The console carries the same surface: the Knowledge tab in the SPA and the
`/api/knowledge*` loopback endpoints behind it. Storage is a SQLite database
next to the config file (`~/.grimoire/knowledge.db`, key
`knowledge.databasePath`) — no extra service; details in
[docs/how-it-works.md](docs/how-it-works.md).

## Distribution

The public channel is **GitHub Releases**: per-RID self-contained archives
(`win-x64`, `linux-x64`, `osx-arm64`) carrying binary + stamped SPA export +
`SHA256SUMS`, built by `scripts/release-pack.sh`; install scripts ship as
release assets. The dev channel is a dotnet tool from a local folder feed
(nuget.org declined for now):

```bash
dotnet pack src/Grimoire.Cli -c Release -o build/packages
dotnet tool install -g Grimoire --add-source build/packages --no-cache
grimoire --version    # -> grimoire 0.9.1
```

The console does not ride the tool package — `serve` reads the export from
`~/.grimoire/web` and warns honestly on version skew
(`docs/troubleshooting.md`). Release verification is local: the same gates
in Release configuration, evidence in `audits/release-<version>.md`
(precedent `audits/release-0.8.0-2026-11-10.md`).

## Development

See [CONTRIBUTING.md](CONTRIBUTING.md) — the contract, the commands, the
no-CI verification model.

```bash
dotnet build Grimoire.sln
dotnet test Grimoire.sln
dotnet format --verify-no-changes
(cd web && npm run lint && npx tsc --noEmit && npm run build)
```

## Roadmap

The Overmind board drives 0.x — releases land when the gates pass, no date
promises. 0.3.0–0.7.0 were internal milestones and live in git history.

- [x] **0.1.0** — memory core: hybrid recall (vector × recency × importance),
  tomes, tombstone corrections, cross-tome scry, background GC
- [x] **0.2.0** — one payload per MCP result, raw Unicode in tool output
- [x] **0.8.0** — handshake instructions, `grimoire install` routing block,
  tome manifests with a human-only purge door
- [x] **0.9.0** — live MCP session registry, daily section in the brief,
  `grimoire report`, recall escalation loop, unified filter semantics,
  honest responses on every edge path
- [x] **0.9.1** — tome guard on REST PATCH, `serverVersion` skew visibility,
  brief facts served whole in score order
- [ ] **0.9.2 — in the works** — community health files, public security
  hardening: Host/Origin filtering and a structured error catch-all (`070`)
- [ ] **beyond** — the board decides; small honest steps, nothing remote-bound

## License & security

Apache-2.0 — see [LICENSE](LICENSE) and [CHANGELOG.md](CHANGELOG.md).
Security model and private reporting: [SECURITY.md](SECURITY.md).

---

*summonasync — one dev, a swarm of agents, nothing leaves the machine.*
Everything here runs on your machine: the store lives in `~/.grimoire`, the
web face binds `127.0.0.1` only. If it does not — that is a bug, file it.

---

`await SummonAsync();` — part of the summoner's kit  
overmind · **▸ grimoire** · squeezr · synchro · syncrowatch · summonasync studio
