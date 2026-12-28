# Copilot / Agent Instructions — Crumpled.VerifyOwnership

Google Search Console site-ownership verification for Umbraco. See [README.md](../README.md) for the
feature overview and [CONTRIBUTING.md](../CONTRIBUTING.md) for the full branching strategy.

## Merge Forward to v2 AND v3 — Check This Every Time

There are three lines, each in its own git worktree:

| Branch | Umbraco | Worktree |
|---|---|---|
| `develop/v1` | 17 | this clone - all development happens here |
| `develop/v2` | 18 | `../Crumpled.VerifyOwnership-v2` |
| `develop/v3` | 19 (.NET 11) | `../Crumpled.VerifyOwnership-v3` |

**A change is not finished until it is on all three.** Whenever anything lands on `develop/v1` (your own push or a
merged pull request), merge it into `develop/v2` **and** `develop/v3` before considering the task complete. Never do
one and leave the other. The default is that everything carries forward; skip a line only for something genuinely
specific to an older Umbraco major, and say so to the user. If you cannot merge yet (for example the pull request is
still open), tell the user which lines are outstanding.

In each of the two worktrees:

1. `git pull`, then `git merge develop/v1` (after `git fetch`; never cherry-pick).
2. Check `git diff develop/v1 HEAD --stat`. Only the version files listed below should differ. A missing setting or
   package in them breaks the build, and `merge=ours` does not protect a file that only `develop/v1` has changed.
3. Build, test and `dotnet format --verify-no-changes`. If `Client/src/**` changed, rebuild the client, regenerating
   it first against that line's running DemoSite if the API changed.
4. Push, and wait for CI on every line.

Push `develop/v1` first. Fast-forward a `release/vN` branch only when actually cutting that release. Validate any
edited workflow YAML with a parser before pushing - a malformed `.github/workflows/*.yml` is rejected outright and
silently skips CI on every branch it reaches.

Commit messages drive the version. **Never start a line of a commit body with the words `BREAKING CHANGE`** unless
the change is genuinely breaking: the parser treats any such line (colon or not) as a breaking note, which forces a
major release on that branch and can only be undone by rewording and force-pushing.

## Repo shape

```
src/
  Crumpled.VerifyOwnership/            - the whole package: options, store, middleware, Management API,
                                          Composers, and the embedded Client/ (Lit/TS backoffice UI)
  Crumpled.VerifyOwnership.DemoSite/   - minimal Umbraco site (17 on v1, 18 on v2, 19 on v3), CI-only fixture (no starter kit)
tests/
  Crumpled.VerifyOwnership.Tests/
```

Single packable project, generated from Umbraco's own `umbraco-extension` dotnet template (not a
hand-rolled Core/Client split) - the Client folder lives inside the same `.csproj`, not a separate one.

## One repo, several Umbraco majors

`develop/v1`/`release/v1` (Umbraco 17, package `1.x`) is where all development happens. `develop/v2`/`release/v2`
(Umbraco 18, package `2.x`) and `develop/v3`/`release/v3` (Umbraco 19, package `3.x`) only ever receive merges
*from* v1: never branch features directly against them. Don't switch branches in the v1 clone; use the worktrees, so
`node_modules`, `bin`/`obj` and the local SQLite databases never mix between majors. Run
`git config merge.ours.driver true` once per clone/worktree. See CONTRIBUTING.md's "Umbraco version branch lines"
section for the full workflow.

The version files are marked `merge=ours` in `.gitattributes` and differ on purpose: `Directory.Packages.props`,
`Directory.Build.props`, `global.json`, `.releaserc`, `openapi-route.txt` and `Client/package.json` + lockfile.
`<TargetFramework>` lives in `Directory.Build.props`, not in the project files. A dependency update or new package
has to be made in these files on each line by hand.

`.github/workflows/*.yml` are **shared**, not `merge=ours`: change them on `develop/v1` and merge forward, and keep
anything that touches an Umbraco-version-specific URL working on every major (e.g. the health check polls both
`/umbraco/swagger/<name>/swagger.json` and `/umbraco/openapi/<name>.json`). The first commit of a new line carries a
breaking-change footer so semantic-release starts it at the next major.

The one genuine code-level difference between majors (Swashbuckle vs native OpenAPI document registration)
lives in `Composers/OpenApiRegistration.Umbraco17.cs`/`.Umbraco18Plus.cs`, conditionally compiled via
`$(UmbracoTargetMajor)` from the repo-root `Directory.Build.props`. Everything else in the Composer/
Controllers/Middleware/Services/Options is version-agnostic and merges cleanly across the branches.

## DNS verification

`DnsVerification/` decides what a verification record looks like for each search engine;
`DnsVerificationController` only ever lists, creates or deletes records of those shapes, and needs the Settings
section. Providers implement `IDnsProvider` from `Crumpled.VerifyOwnership.Dns.Abstractions` and live in the
[Crumpled.VerifyOwnership.Dns](https://github.com/CrumpledDog/Crumpled.VerifyOwnership.Dns) repository, with their
own versions. Never add a provider to this repository. The DemoSite has an in-memory one
(`Demo:FakeDnsProvider`). The Abstractions version is pinned in `Directory.Packages.props` on each line.

Alphas of Abstractions are only on GitHub Packages (`https://nuget.pkg.github.com/CrumpledDog/index.json`), so
restoring one locally needs that source configured with a token that has `read:packages`. The workflows already have
it. A stable core release needs a stable Abstractions as its lower bound (NU5104).

## Formatting

`dotnet format --verify-no-changes` must pass in CI. Run `dotnet format` before committing.

## Settings schema

The package's `Crumpled:VerifyOwnership` options are described in
`src/Crumpled.VerifyOwnership/appsettings-schema.Crumpled.VerifyOwnership.json` (shipped in the nupkg and registered
through `buildTransitive/`, so consuming sites get appsettings IntelliSense). Whenever you add, rename or remove an
option, update that file in the same change.

## API changes & codegen

If you change `VerifyOwnershipConfigController` (routes, request/response models), regenerate the
TypeScript client: start `Crumpled.VerifyOwnership.DemoSite` (`dotnet run`, `https://localhost:44499`),
then `cd src/Crumpled.VerifyOwnership/Client && npm run generate-client`. Never hand-edit `src/api/*.gen.ts`
- it's gitignored and CI always regenerates it. Never use raw `fetch()` in Client code - always the
generated SDK functions from `src/api/index.js`.

## Versioning

No hardcoded versions in the `.csproj` — semantic-release computes the version from Conventional Commits
and injects it at pack time via `/p:PackageVersion=`. Don't hand-edit version numbers anywhere.
