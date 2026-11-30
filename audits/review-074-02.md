verdict: PASS · feature:074 · task:T1

# review-074-02 — T1 Version 0.10.1 + refresh deploy (LIGHT)

Commit under review: baa20c0 on feat/074-web-security-deps (parent c798c5f).
Task: 50d4454e-5f9b-4a69-80eb-86fc59adedb5 (order 2), spec 5fefbed0 (D2a/D3a).

## Checklist

1. Version diff surface — PASS. `git show baa20c0` touches exactly two files:
   `Directory.Build.props` (0.10.0 → 0.10.1) and `CHANGELOG.md` (new
   `## [0.10.1] — 2026-11-30` section). Branch product diff 62a9d14..baa20c0 is
   exactly `web/package-lock.json` + those two files, plus the process artifact
   `audits/review-074-01.md` (not product). No strays. package.json is
   untouched — audit fix stayed inside existing ranges, consistent with
   dependency-only AC5.
2. CHANGELOG voice/shape — PASS. Matches the house style (Keep-a-Changelog
   headings, `### Added`, feature reference "(074)", bullet wrapping style
   identical to 0.10.0). The entry honestly names the 7 Next.js GHSAs plus the
   `@typescript-eslint` chain via `npm audit fix` and the live deploy under the
   0.10.1 stamp — the "7 GHSAs + eslint chain" split matches the feature body
   (8 advisories total, seven against next 16.0.0–16.4.4).
3. Live-state truth — PASS (read-only):
   - `grimoire --version` → `grimoire 0.10.1`.
   - `systemctl --user is-active grimoire-serve` → `active`.
   - `~/.grimoire/web/grimoire-web.json` → productVersion 0.10.1, webSha
     baa20c0 (the reviewed commit), builtAt 2026-11-30T16:37:43Z.
   - `http://grimoire.localhost:4761/api/health` → status ok, vectorSearch up
     (qdrant + embedding up); its version field is Overmind's own
     `1.0.0+4ef90c8…` — the front, not the product.
   - Direct serve 127.0.0.1:4770 → `/api/version` = 0.10.1, `/health` =
     healthy (store + embeddings reachable).
   - SPA root on 4770 serves fresh `_next/static` chunks. Nothing was
     restarted or modified.
4. Suite floor — PASS. Coder's two-run evidence accepted (2872/2873 with
   proxies set — only the known UiCommandTests loopback trap; 2873/2873 with
   proxies unset). Live spot-run: Grimoire.Core.Tests 900/900 passed (19s).
5. Obstacles quality — PASS. Both notes accurate:
   - ".NET HttpClient does not honor CIDR entries in no_proxy" — factually
     correct; WebProxy bypass matching has no CIDR range support, so 127.0.0.1
     probes ride HTTP_PROXY regardless of proxy liveness. Run-1 evidence
     (red with proxy UP) supports it.
   - "4761 is Overmind's front, grimoire on 4770" — confirmed live: 4761
     reports Overmind's version, 4770 answers with the product's 0.10.1. No
     misleading claims.

## Findings

- BLOCKERS: none.
- WARNING/SUGGESTION: none raised. Minor observation only — `eslint-config-next`
  16.4.2 vs `next` 16.4.6 dev-toolchain skew was already noted by review-074-01
  and is out of T1 scope.

Spec compliance: D2a (honest 0.10.1 bump) and D3a (pack → install → serve
restart → smoke) both executed; deploy followed the 2026-11-30 0.10.0 pattern
per constraints; branch not pushed, PR checkpoint left to the orchestrator as
contracted.
