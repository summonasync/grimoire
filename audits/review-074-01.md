verdict: PASS · feature:074 · task:T0
# review-074-01 — T0 Advisory fix + web gates (LIGHT, lockfile-only)

Reviewed: commit 6aaf545 (parent 62a9d14), branch feat/074-web-security-deps, worktree 072-teron.
Scope of review: LIGHT — dependency-only diff, no source code to walk.

## Checklist

### 1. Diff surface — PASS
`git diff 62a9d14..6aaf545 --stat`: exactly one file, `web/package-lock.json` (129+/115−). No source, no package.json, no config, no version files, no CHANGELOG. Commit identity: gorefiend <gorefiend@summonasync.dev>, English message, Co-Authored-By trailer present.

### 2. Audit truth — PASS
`npm audit` in web/: `found 0 vulnerabilities` (was 8 moderate per feature body).
Spot-check of the lockfile diff — all moves are upgrades, zero downgrades:
- `next` 16.4.2 → 16.4.6 (all nine `@next/swc-*` platform binaries + `@next/env` ride along). 16.4.6 > 16.4.4 — the advisory range 16.0.0–16.4.4 is closed.
- `@typescript-eslint` chain 8.71.2 → 8.74.0, all 11 packages land on the same 8.74.0 family (eslint-plugin, parser, project-service, scope-manager, tsconfig-utils, types, typescript-estree, type-utils, utils, visitor-keys, typescript-eslint meta). Coherent.
- Transitive bumps plausible and version-consistent with upstream dep changes: `semver` 7.8.5→7.8.6, `ignore` 7.0.12→7.0.17, `brace-expansion` 5.0.12→5.1.2 (nested under typescript-estree), `minimatch` 10.2.6→11.0.9 — driven by typescript-estree's own dep change `minimatch: ^10.2.2` → `^11.0.1`.
- Supply-chain hygiene: every added `resolved` URL is an `https://registry.npmjs.org/...tgz` tarball; 26 added integrity fields, all `sha512-`, none missing; no git+/file:/codeload/github-tarball URLs injected. The only non-registry URL hit in the diff is an unchanged context line (`funding` → github.com/sponsors/isaacs).

### 3. License hygiene — PASS
One new package in the lockfile: `@isaacs/nonrecursive-glob-match@1.1.0`, new dependency of minimatch 11 (replacing minimatch's direct brace-expansion dep). License field: `BlueOak-1.0.0` — OSI-approved (2024), permissive MIT-style, no copyleft, no commercial clause. No GPL/AGPL/commercial entries anywhere in the diff.

### 4. Gates — PASS
- `npm run lint` (eslint .): exit 0.
- `npx tsc --noEmit`: exit 0.
- `npm run build`: skipped per review contract (build already proven by the coder; lint+tsc is the fast pair for a lockfile-only diff).

### 5. No scope creep — PASS
Single-file diff. Version files untouched (T1's business), no CHANGELOG edit, package.json untouched since the existing `^16.0.0` ranges already covered the patched versions.

## Findings (non-blocking notes)
- NOTE: `eslint-config-next` stays at 16.4.2 while `next` moved to 16.4.6. npm audit fix only bumps vulnerable chains; this is a dev-toolchain-only mismatch, fine to align in a later chore.
- NOTE: minimatch 11 narrows engines to `node: 20 || >=22` (from 18). Dev-toolchain only (typescript-estree), lint/tsc ran clean on this box's node.

## Verdict
PASS. Task artifact acceptance criteria met: audit 0, dependency-only diff confirmed, lint/tsc green.
