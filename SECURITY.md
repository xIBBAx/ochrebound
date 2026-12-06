# Security Policy

## Supported Versions

Security fixes apply to the current `main` branch and the live production deployment at [ochrebound.ibrahimsultan.com](https://ochrebound.ibrahimsultan.com/).

## Scope

Ochrebound is a static WebGL 2 single-player application served on Cloudflare Workers with no user accounts, database, or server-side session storage. Security reports are most relevant to:

- Content Security Policy (CSP) bypasses, script injection, or unsafe DOM handling in the web shell (`tools/web/webgl_living.html`, `tools/web/webgl_site.py`).
- Static asset or Cloudflare Workers routing/header misconfigurations (`wrangler.jsonc`, `_headers`).
- Command injection or unsafe file handling in local build, art, or QA tooling (`tools/`).
- Accidental disclosure of credentials, tokens, or sensitive metadata in repository files.

Gameplay glitches, visual seams, or performance issues on specific GPUs are regular bugs and can be filed directly as public GitHub issues.

## Reporting a Vulnerability

Please report security issues privately first rather than opening a public issue:

- Use [GitHub Security Advisories](https://github.com/xIBBAx/ochrebound/security/advisories/new) on `xIBBAx/ochrebound` (preferred).

Please include clear reproduction steps, affected files or URLs, and expected vs. observed impact. Reports are triaged by the maintainer; confirmed issues are fixed on `main` and disclosed once a fix is live. There is currently no monetary bug bounty program.
