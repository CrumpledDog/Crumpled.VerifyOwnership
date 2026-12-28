# Crumpled.VerifyOwnership

[![NuGet](https://img.shields.io/nuget/v/Crumpled.VerifyOwnership?logo=nuget)](https://www.nuget.org/packages/Crumpled.VerifyOwnership)
[![NuGet downloads](https://img.shields.io/nuget/dt/Crumpled.VerifyOwnership?logo=nuget)](https://www.nuget.org/packages/Crumpled.VerifyOwnership)
[![Build](https://github.com/CrumpledDog/Crumpled.VerifyOwnership/actions/workflows/ci.yml/badge.svg)](https://github.com/CrumpledDog/Crumpled.VerifyOwnership/actions/workflows/ci.yml)

Google Search Console and Bing Webmaster Tools site-ownership verification for Umbraco.

Both services' file-based verification methods normally require uploading a static file to your site's root
and leaving it there forever. This package serves those files automatically instead - configure one or more
verification entries per service and the right file starts responding immediately, with no file to deploy
or forget about. Each entry records who it belongs to and when it was added, so offboarding someone has a
clear "remove this one" action. A Settings-section backoffice panel lets admins add or remove entries at
any time, without a redeploy.

<img src="https://raw.githubusercontent.com/CrumpledDog/Crumpled.VerifyOwnership/develop/v1/icons/icon-verifyownership-128.png" width="120" height="120" alt="">

## Installation

```bash
dotnet add package Crumpled.VerifyOwnership --version "1.*"
```

That is for Umbraco 17, the current LTS. Use `2.*` for Umbraco 18 or `3.*` for Umbraco 19.

Configure under `Crumpled:VerifyOwnership` in `appsettings.json` (optional - entries can also be managed
entirely from the backoffice panel, which is seeded from this list the first time it runs):

```json
{
  "Crumpled": {
    "VerifyOwnership": {
      "Google": {
        "VerificationCodes": [
          { "Id": "1a2b3c4d5e6f7890", "PersonName": "Jane Doe (SEO Agency)" }
        ]
      },
      "Bing": {
        "VerificationCodes": [
          { "Id": "7B5625FF68322EE169CF17B5C4D878B3", "PersonName": "Jane Doe (SEO Agency)" }
        ]
      }
    }
  }
}
```

## How it works

**Google**'s [HTML-file verification method](https://support.google.com/webmasters/answer/9008080) asks you
to host a file named `google<code>.html` at your site's root, containing the single line
`google-site-verification: google<code>.html`. This package's middleware intercepts requests matching that
pattern and, if `<code>` is one of the configured verification codes, responds with the exact expected body
- nothing needs to be added to `wwwroot`.

**Bing**'s XML-file verification method asks you to host a single shared file named exactly `BingSiteAuth.xml`
(casing matters - some hosts are case-sensitive) at your site's root, listing every owner's 32-character
hexadecimal code as a `<user>` element:

```xml
<?xml version="1.0"?><users><user>7B5625FF68322EE169CF17B5C4D878B3</user></users>
```

Unlike Google's one-file-per-code method, this one file is shared across every configured Bing entry at
once - it isn't meaningfully "about" any single code, it's just a fact about the file as a whole. Codes are
stored and served with their original casing preserved (Bing's own examples use uppercase).

## Backoffice UI

A "Site Verification" panel appears under **Settings** with a section per service. The Google section lists
each entry with the code, the person it belongs to, the date it was added, and when it was last requested.
The Bing section lists entries the same way except for "last requested," which is shown once for the whole
section (e.g. "BingSiteAuth.xml last requested: ...") rather than per entry, since a single fetch of the
shared file touches every code at once. Both sections have a two-field form (code + person name) to add new
entries and a Remove action per entry. Changes take effect immediately (no restart needed).

![Site Verification dashboard showing the Google and Bing sections](https://raw.githubusercontent.com/CrumpledDog/Crumpled.VerifyOwnership/develop/v1/docs/dashboard-screenshot.png)

## Last requested tracking

Each successful request for a verification file is checked against its `User-Agent` header; if it loosely
looks like the relevant crawler (`google` for Google, `bing` for Bing - the Bing check is an even less
certain heuristic than Google's, since Microsoft's own docs don't confirm `bingbot` specifically is what
fetches the verification file), the "last requested" time is updated (throttled to at most once per hour).
This is a **best-effort hint, not a verified fact** - `User-Agent` is trivially spoofable by anyone.

By default this is tracked in the same key/value row your verification entries already live in. If your
site has a distributed cache configured (e.g. Redis via `AddStackExchangeRedisCache` in your own
`Program.cs`), you can opt in to tracking through it instead:

```json
{
  "Crumpled": {
    "VerifyOwnership": {
      "UseDistributedCache": true
    }
  }
}
```

**This flag is trusted as-is - it is not auto-detected.** A registered `IDistributedCache` doesn't reliably
indicate a real, farm-wide-shared cache is configured (some dependencies register the harmless in-process
`MemoryDistributedCache` as an ambient default even when nothing has been explicitly set up), so this
package can't safely guess on your behalf. Only enable this once you've genuinely registered a real
distributed cache yourself - if you enable it without one, the site will fail to start rather than silently
falling back.

This setting only affects where the "last requested" hint is stored - **your verification entries
themselves always stay in the key/value store**, regardless of this setting. If the distributed cache is
later cleared or evicted (a Redis tier change, a restart without persistence, etc.), the only consequence is
losing recent "last requested" timestamps - they're repopulated by the next successful request, and nothing
about which codes are configured is ever affected.

## Requirements

Each Umbraco major has its own package version line, so pick the one that matches your site:

| Package version | Umbraco CMS | Branch |
|---|---|---|
| `1.x` | 17 (`>= 17.8.3, < 18.0.0`) | `release/v1` |
| `2.x` | 18 (`>= 18.3.3, < 19.0.0`) | `release/v2` |
| `3.x` | 19 (`>= 19.0.0, < 20.0.0`) | `release/v3` |

```bash
# Umbraco 17
dotnet add package Crumpled.VerifyOwnership --version "1.*"

# Umbraco 18
dotnet add package Crumpled.VerifyOwnership --version "2.*"

# Umbraco 19
dotnet add package Crumpled.VerifyOwnership --version "3.*"
```

All lines get the same features and fixes; `2.x` and `3.x` are `1.x` rebuilt against Umbraco 18 and 19.

## DNS verification

A Google **Domain** property can only be verified through DNS. Install a DNS provider package and the dashboard
gains a DNS section for Google (a TXT record) and Bing (a CNAME record), where records can be added and removed. The person's name is written to the record's comment where the DNS host supports
comments, and kept in Umbraco otherwise:

```bash
dotnet add package Crumpled.VerifyOwnership.Dns.Cloudflare
```

Providers are released separately from this package and have their own setup and versions: see
[Crumpled.VerifyOwnership.Dns](https://github.com/CrumpledDog/Crumpled.VerifyOwnership.Dns). Without a provider the
dashboard is unchanged. Changing DNS needs access to the Settings section, and only verification records can be
listed or deleted.

## Contributing

See [CONTRIBUTING.md](https://github.com/CrumpledDog/Crumpled.VerifyOwnership/blob/develop/v1/CONTRIBUTING.md) for the branching strategy and formatting requirements.

Changes are made against `develop/v1` (Umbraco 17) only, and must then be merged forward to **both** `develop/v2`
(Umbraco 18) and `develop/v3` (Umbraco 19).

## License

[MIT](https://github.com/CrumpledDog/Crumpled.VerifyOwnership/blob/develop/v1/LICENSE)
