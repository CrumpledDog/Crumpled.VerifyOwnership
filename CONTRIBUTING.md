# Contributing

## Formatting

```bash
# Format all C# code (REQUIRED before committing)
dotnet format

# Verify formatting (used in CI)
dotnet format --verify-no-changes
```

All PRs must pass `dotnet format --verify-no-changes` in CI or they will be rejected.

### Anti-Patterns to Avoid

- Don't commit code that fails `dotnet format`
- Don't use real credentials or organization names in examples/docs
- Don't add features without updating documentation
- Don't use tabs for indentation
- Don't ignore logger warnings

## Branching Strategy

This project uses Git Flow with version-specific branches, one pair per supported Umbraco major version.

### Main Branches

- **`develop/v1`** - Main development branch for Umbraco 17, package `1.x` (protected, default branch)
- **`release/v1`** - Stable release branch for Umbraco 17 production releases (protected)
- **`beta/v1`** - Beta releases (protected, created only once actually needed)
- **`develop/v2`** / **`release/v2`** - The Umbraco 18 line, package `2.x`. Merge-only: see
  "Umbraco 17/18 branch lines" below
- **`develop/v3`** / **`release/v3`** - The Umbraco 19 line (.NET 11), package `3.x`. Merge-only, like v2

### Supporting Branches

- **`feature/v1/<feature-name>`** - New features
  - Branch from: `develop/v1`
  - Merge back into: `develop/v1`
  - Example: `feature/v1/add-bing-verification`

- **`hotfix/v1/<fix-name>`** - Urgent production fixes
  - Branch from: `release/v1`
  - Merge back into: `release/v1` and `develop/v1`
  - Example: `hotfix/v1/fix-token-regex`

### Branching Workflow

```bash
# Create a feature branch
git checkout develop/v1
git pull origin develop/v1
git checkout -b feature/v1/my-new-feature

# Work on your feature, commit regularly
git add .
git commit -m "feat: add new feature"

# Push your branch
git push -u origin feature/v1/my-new-feature

# Create a pull request to develop/v1
```

### Umbraco 17/18 branch lines (v1/v2) and git worktrees

The `develop/v3` line (Umbraco 19) works exactly like `develop/v2` as described here: its own worktree
(`../Crumpled.VerifyOwnership-v3`), `git config merge.ours.driver true`, and `git merge develop/v1` after every
change on v1. It builds with the .NET 11 SDK.

This repo supports two Umbraco CMS majors from parallel branch lines:

- `develop/v1` / `release/v1` — targets Umbraco CMS 17 (package `1.x`). **All feature and bugfix development
  happens here.**
- `develop/v2` / `release/v2` — targets Umbraco CMS 18 (package `2.x`). This line is merge-only — never branch
  a feature or hotfix directly off it; changes only arrive there via `git merge develop/v1` (never
  `git cherry-pick`, so the same change doesn't get re-flagged as a conflict on every later merge).

After any change lands on `develop/v1`, merge it forward:

```bash
cd ../Crumpled.VerifyOwnership-v2     # the develop/v2 worktree (see below)
git merge develop/v1
# rebuild if Client/src/** changed: npm run generate-client && npm run build (v2 DemoSite running)
git push origin develop/v2             # push develop/v1 first, then develop/v2
```

`release/v2` is promoted from `develop/v2` only when cutting a v2 release (the same way `release/v1` is from
`develop/v1`). The first commit on `develop/v2` carries a `BREAKING CHANGE:` footer so semantic-release starts
the line at `2.0.0` instead of continuing `1.x`. Workflow files are shared across both lines (not `merge=ours`),
so edit them on `develop/v1` and keep them working for both Umbraco majors.

Switching between `develop/v1` and `develop/v2` with a plain `git checkout` in one working copy leaves stale
artifacts behind: `node_modules` installed against the wrong `@umbraco-cms/backoffice` version, `bin`/`obj`
build output from the other major, and a local runtime database migrated by the wrong Umbraco major. A
[git worktree](https://git-scm.com/docs/git-worktree) avoids this entirely. Run this once from inside the
`develop/v1` clone:

```bash
# <path> can be any folder that doesn't already exist - a sibling directory
# next to your existing clone is the usual convention, e.g. ../Crumpled.VerifyOwnership-v2
git worktree add <path> develop/v2
```

`cd` into `<path>` to work on `develop/v2` from then on — its own `npm install`, `dotnet build`, and local
database stay completely independent of your `develop/v1` working copy.

Useful commands:
```bash
git worktree list           # see every worktree and which branch it has checked out
git worktree remove <path>  # remove one you no longer need (must be clean - commit or stash first)
git worktree prune          # forget worktrees whose folder you deleted by hand
```

#### Setting up and using the v2 worktree

One-time setup, from the `develop/v1` clone:

```bash
git fetch origin
git worktree add ../Crumpled.VerifyOwnership-v2 develop/v2
cd ../Crumpled.VerifyOwnership-v2
git config merge.ours.driver true            # per worktree - required before the first merge
cd src/Crumpled.VerifyOwnership/Client && npm ci
```

Generated output (`Client/src/api/**` and the built bundle under `src/Crumpled.VerifyOwnership/wwwroot/`) is
gitignored, so **each worktree builds its own**: start the DemoSite (`dotnet run` in
`src/Crumpled.VerifyOwnership.DemoSite`), then run `npm run generate-client && npm run build` in the Client folder.
The v1 and v2 copies differ in their OpenAPI discovery route (Umbraco 17 vs 18), so regenerate in each worktree
rather than copying generated files between them. The generated SDK names are the same on both lines (the Umbraco 17
composer reuses Umbraco's own `OperationIdHandler` naming, scoped by `[MapToApi]`).

Day to day:

1. Make and push the change on `develop/v1` as normal.
2. `cd ../Crumpled.VerifyOwnership-v2 && git pull && git merge develop/v1` (never cherry-pick).
3. If the merge touched `Client/src/**`, regenerate and rebuild the client there (against a running v2 DemoSite).
4. Push `develop/v2` — always after `develop/v1` has been pushed.

Things to know:

- A branch can only be checked out in **one** worktree at a time, so `git checkout develop/v2` in the v1 clone will
  refuse. Don't try to work around it - `cd` to the other worktree instead.
- Each worktree has its own `bin`/`obj`, `node_modules` and local SQLite database (`umbraco/Data`), so they never
  interfere with each other. Open each folder in its own editor window.
- Both DemoSites use `https://localhost:44499`, so run one at a time (or start the second with `--urls`).
- The `merge=ours` files (`Directory.*.props`, `global.json`, `.releaserc`, `openapi-route.txt`, `Client/package.json` + lockfile) keep each branch's own
  version during a merge. If you change one of them deliberately (for example a new `.releaserc` rule), apply the
  change on **both** branches by hand - the merge will not carry it across.

A handful of files are intended to always diverge between the two branch lines (see `/.gitattributes`
`merge=ours` entries): `Directory.Packages.props` (the `Umbraco.Cms.*` package version pins),
`Directory.Build.props` (`<UmbracoTargetMajor>` and `<TargetFramework>`), `global.json` (the .NET SDK), `.releaserc` (each branch line's own semantic-release
config), `openapi-route.txt` (the OpenAPI discovery route - Umbraco 17 exposes it at
`/umbraco/swagger/<name>/swagger.json`, Umbraco 18 at `/umbraco/openapi/<name>.json`; `generate-openapi.js` reads it), and
`Client/package.json`/`package-lock.json` (the `@umbraco-cms/backoffice` version pin). Run
`git config merge.ours.driver true` once per clone/worktree for this to take effect. The one genuine
code-level difference between the two majors -
OpenAPI document registration (Umbraco 17 uses Swashbuckle, Umbraco 18 uses ASP.NET Core's native OpenAPI) -
is isolated into `Composers/OpenApiRegistration.Umbraco17.cs`/`.Umbraco18Plus.cs`, both present in the source
tree on both branches but conditionally excluded from compilation via `$(UmbracoTargetMajor)` in the
`.csproj`. If a merge from `develop/v1` into `develop/v2` hits a genuine breaking-API conflict elsewhere
(not just a version-range bump), resolve it file-by-file rather than introducing more conditional
compilation — only reconsider that approach if conflicts become frequent.

## Commit Messages

This project uses [Conventional Commits](https://www.conventionalcommits.org/) for automated versioning and
changelog generation via semantic-release.

Format: `<type>[optional scope]: <description>`

Common types: `feat` (minor bump), `fix` (patch bump), `chore`/`refactor`/`style`/`test`/`build`/`ci`/`docs`/`perf`/`deps`
(patch bump). A `BREAKING CHANGE:` footer (or `!` after the type) triggers a major bump.

**Never start a line of a commit body with the words `BREAKING CHANGE`** unless the change really is breaking. The
parser treats *any* line beginning `BREAKING CHANGE` (with or without a colon) as a breaking-change note, so even a
sentence about such footers forces a major release. Mention it mid-sentence or in the subject instead.
