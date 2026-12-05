# Configuration

One config file, one env namespace, honest refusals. Defaults below are quoted
from the Options records in `src/Grimoire.Infrastructure/Configuration/`, not
from memory — if you find drift, the code wins and the bug is in this page.

## File and shape

`~/.grimoire/config.json` (written by `grimoire init` if missing). Sections map
to the Options records:

### `defaultTome`
String, default `default`. The tome an agent lands in when nothing in the
resolution chain (`docs/agent-wiring.md`) says otherwise. Note: it is a root
property — the `grimoire config set` verb addresses `section.property` pairs,
so this one key is edited in the file directly.

### `qdrant`
| Key | Default | Meaning |
|---|---|---|
| `endpoint` | `http://localhost:6334` | gRPC endpoint of the store |
| `apiKey` | none | optional auth |
| `collection` | `grimoire` | memory collection |
| `manifestCollection` | derived | tome manifest registry collection |
| `sessionCollection` | derived from `collection` | handshake registry; must not equal `collection` |

### `embedding`
| Key | Default | Meaning |
|---|---|---|
| `provider` | `ollama` | embeddings adapter: `ollama` (Ollama `/api/embeddings`) or `openai` (any OpenAI-compatible `/v1/embeddings` server — llama.cpp `llama-server`, vLLM, LM Studio) |
| `model` | `qwen3-embedding` | model name — pulled via `ollama pull` for the ollama provider, served by the endpoint for the openai provider (init checks it, see troubleshooting) |
| `endpoint` | `http://localhost:11434` | provider URL — Ollama, or the OpenAI-compatible server **root without the `/v1` suffix** (Grimoire appends `/v1/embeddings`; e.g. llama.cpp `llama-server` on its configured `--port`) |
| `dimensions` | `1024` | vector width; changing `dimensions` **or** `provider` requires `grimoire reindex` |

### `memory`
| Key | Default | Meaning |
|---|---|---|
| `sessionTtlHours` | 24 | session-scope lifetime; GC reaps expired **Active** records only (superseded/tombstoned young rows stay, reported as `RetainedPastTtl`) |
| `tombstoneRetentionDays` | 30 | age at which tombstones become GC-eligible |
| `nearDuplicateSimilarityThreshold` | 0.80 | remember-time near-duplicate hint |
| `dedupSimilarityThreshold` | 0.92 | same-fact detection |
| `relatedSimilarityThreshold` | 0.82 | relatedness surfacing |
| `digestSimilarityThreshold` | 0.60 | topic digest membership |
| `recallForeignProjectFactor` | 0.6 | score factor for foreign-project records |
| `recencyHalfLifeDays.session/project/global/personal` | 0.5 / 30 / 90 / 180 | recency decay per scope |
| `reindexBatchSize` | 64 | points per reindex batch |
| `dailyTag` | `daily-notes` | tag the daily write-once path stamps |
| `dailyTimeZone` | none (machine local) | zone for day-window math; a dead IANA id gets a named warning, not a silent fallback |
| `policyMaxCount` | 3 | knowledge records tagged `policy` the brief's policy section may render |
| `policyMaxTotalChars` | 500 | char purse of the brief's policy section; it never touches the facts budget |
| `reflectionDueThreshold` | 10 | pending compaction entries at which the brief's `compactionDue` block gains `reflectionDue: true`; below it the key is absent |

### `serve`
| Key | Default | Meaning |
|---|---|---|
| `port` | 4770 | loopback console port (the bind itself is not configurable — `127.0.0.1` only, see `SECURITY.md`) |
| `gcIntervalMinutes` | 30 | in-server GC sweep cadence |

### `sessions`
| Key | Default | Meaning |
|---|---|---|
| `retentionHours` | follows `memory.sessionTtlHours` when unset | handshake registry window pruned by the serve sweep |

### `knowledge`
| Key | Default | Meaning |
|---|---|---|
| `databasePath` | `<config dir>/knowledge.db` | SQLite file of the knowledge face (`~/.grimoire/knowledge.db`); relative or absolute paths are used as given, the directory is created on first open |

### `projects`
Registry of kebab-case aliases → absolute workspace paths (optional
`boardProjectId`, `displayName`, `description`), the source behind project
tags and `grimoire projects`.

## Environment overrides

Every property is overridable as `GRIMOIRE_SECTION__PROPERTY` (double
underscore), e.g. `GRIMOIRE_EMBEDDING__MODEL`, `GRIMOIRE_SERVE__PORT`. Env
beats file beats default. The loader refuses, loudly and with the name, an
override that:

- carries no property path (`GRIMOIRE_FOO`) — ConfigMerger rejects it;
- targets a non-section (`GRIMOIRE_FOO__BAR`);
- matches no configuration property (`GRIMOIRE_BIN` → `error [config]:
  Environment override 'GRIMOIRE_BIN' does not match any configuration
  property`);
- parses to the wrong type (boolean/number/shape checks per property).

This strictness is why the hook scripts use the `HOOK_` prefix for their
knobs: the CLI claims the whole `GRIMOIRE_*` namespace and a foreign knob in
it would break the call it configures. Three names are carved out as identity
variables, not config: `GRIMOIRE_ACTOR`, `GRIMOIRE_TOME`, `GRIMOIRE_HOME`.

## Refusals and sharp edges

- **Unknown keys in the file are rejected** — a typo in a hand-edited config
  fails loudly instead of being ignored.
- **Unknown env overrides are rejected** the same way:
  `GRIMOIRE_MEMORY__DAILYZONETIMEZONE` fails the load like any other name
  that matches no property.
- **`defaultTome` is the tail of the tome chain, not its head**:
  `GRIMOIRE_TOME` outranks it on the MCP and web faces and on the `--tome`
  flag; the four flag-less CLI reads resolve through the chain and land on
  this default last.
- **An unusable handshake window stops `serve` at startup** with a config
  error naming the knob: `sessions.retentionHours` (or its
  `memory.sessionTtlHours` fallback) that is not finite or not positive would
  retire live handshake rows instead of aged ones.
- **The topic-vote knobs are not config keys**: `NearTopicSimilarityThreshold`
  (0.75), `TopicAgreementCount` (2), `TopicConfidenceThreshold` (0.8) are
  defaults on `MemoryEngineOptions` that `EngineOptionsMapper` never reads —
  `GRIMOIRE_MEMORY__TOPICCONFIDENCETHRESHOLD` fails the load; retuning means
  editing the declared default.
- `sessionCollection` defaults to `<collection>-sessions`; all three
  collection names must be pairwise distinct (validator refuses collisions at
  load).

## Precedence in one list

1. explicit tool parameter (where the door takes one, e.g. `tome`);
2. `GRIMOIRE_*` env override;
3. `~/.grimoire/config.json`;
4. code default (the tables above).

Tome resolution is its own chain — see `docs/agent-wiring.md`.
