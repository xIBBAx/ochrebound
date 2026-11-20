# Brands and legal: the three Pillars (Claude Code, Codex, OpenCode) and Tripo3D

Research date: 2026-11-20. Scope: what the official sources say about showing the real Claude Code, Codex and OpenCode marks on in-game buildings ("Pillars"), plus Tripo3D terms and short company facts for a credits card.

**This is research, not legal advice.** The policies below were read on 2026-11-20 and can change at any time. Re-check them before shipping. I did not contact any company or submit any form.

## How to read the evidence labels

- **VERIFIED**: I read the text myself on the company's own page, file or repository on 2026-11-20. Quotes are exact.
- **SNIPPET**: the company's own page refused automated fetches (HTTP 403), so the text comes from search-engine extracts of that page. The wording is probably right, but read the live page in a normal browser before relying on it.
- **UNVERIFIED**: no primary source confirmed it. Do not ship it as fact.

## Short answer

| Brand | Official logo files offered? | Logo on a game building without asking? | Name in the game's own font? |
|---|---|---|---|
| Anthropic / Claude Code | Yes, in Anthropic's press kit (includes a "Claude Code logo" lockup and the "Claude Spark") | **No.** Prior approval needed (Trademark Guidelines; Claude Code legal page says written permission) | Not granted by the policy. Possible only under nominative fair use (see section 6) |
| OpenAI / Codex | Yes, on openai.com/brand (OpenAI wordmark and Blossom). **No Codex mark is offered** | **No.** "Use the logo without permission" is on OpenAI's list of don'ts (SNIPPET) | Not granted by the policy. Possible only under nominative fair use |
| OpenCode (by Anomaly) | Yes, many SVG/PNG files at opencode.ai/brand | **Permitted as the policy reads**, if unmodified, no endorsement suggested, not on merchandise, no words beside the logo | Yes, written exactly "OpenCode" |

---

## 1. Anthropic / Claude / Claude Code

### 1.1 Which pages exist

- **Anthropic Trademark Guidelines**: https://www.anthropic.com/legal/trademark-guidelines (Effective Aug 1, 2024; PDF copy at https://assets.claude.com/f7874b435aabdaee5f836e888b4439b9b56a934b.pdf). VERIFIED.
- **Press kit**: the Newsroom (https://www.anthropic.com/news) has a "Contact us or download our press kit" block. Its "Media assets" card links "Download press kit" to `/press-kit`. https://www.anthropic.com/press-kit redirects to a ZIP at https://assets.claude.com/ae59ca4ca194dac9c9dc3bc78c5829468cb0e8af.zip (about 26 MB). VERIFIED.
- **Claude Code legal page**: https://code.claude.com/docs/en/legal-and-compliance has a "Using the Claude Code name and logo" rule. VERIFIED.
- **Consumer Terms** "Use of our brand" clause: https://www.anthropic.com/legal/consumer-terms (Effective Oct 8, 2025). VERIFIED.
- **No dedicated brand page**: https://www.anthropic.com/brand and https://www.anthropic.com/press both return 404. claude.com/brand and claude.com/press redirect to claude.ai and returned 403 to automated fetches, so whether a brand page exists there is UNVERIFIED.

### 1.2 What the Trademark Guidelines say (VERIFIED, exact)

- Scope: "Our trademarks include our names, logos, brand elements, and anything we use to identify our goods and services."
- Permission: "You may only use our trademarks as specifically permitted by us and only in materials we approve beforehand. We may terminate permission to use our trademarks at any time."
- Files and no changes: "We will supply an image (or images) of the trademark(s) for your use and specific requirements regarding size, pixels, spacing, and the like. No alterations of our trademarks (changes to color, font, proportion, or otherwise) are permitted."
- No implied relationship: "You may not use our trademarks in a manner that implies Anthropic's sponsorship or endorsement, or a relationship or affiliation with Anthropic, except as we expressly authorize."
- Reputation: "You may not use our trademarks in any manner that could diminish or damage the reputation of Anthropic or our goods or services."
- Display rules: "Refrain from placing the trademarks on any background that interferes with the trademarks' readability or display." "Maintain a reasonable space between each side of our trademark and other graphic or textual elements." "Do not use a trademark symbol with the trademarks."
- Goodwill: "By using our trademarks, you agree that we own all rights to these trademarks exclusively, and any goodwill generated from your use of our trademarks inures solely to our benefit."
- Contact: "If you have an existing business relationship with Anthropic and want to use our trademarks in a press release, on your website, or in another context, please email marketing@anthropic.com."

The guidelines say nothing specific about games, apps, "works with" badges or fan works. Their general rule ("only as specifically permitted by us and only in materials we approve beforehand") covers all of these.

### 1.3 Claude Code-specific rules (VERIFIED, exact)

- Claude Code legal page: "**Using the Claude Code name and logo.** You can accurately say, in plain text, that your product has Claude Code preinstalled or that it runs Claude Code. But you can't use the Claude Code or Anthropic names or logos as part of your own product, feature, or company name, in your own logo, or in a way that suggests Anthropic built, endorses, or is partnered with your product. Any other use of Anthropic's names or logos is governed by our Trademark Guidelines and requires our written permission."
- Consumer Terms: "Use of our brand. You may not, without our prior written permission, use our name, logos, or other trademarks in connection with products or services other than the Services, or in any other way that implies our affiliation, endorsement, or sponsorship. To seek permission, please email us at marketing@anthropic.com."
- Agent SDK branding rules (https://code.claude.com/docs/en/agent-sdk/overview, for products built on the SDK). Not permitted: "'Claude Code' or 'Claude Code Agent'" and "Claude Code-branded ASCII art or visual elements that mimic Claude Code." Also: "Your product should maintain its own branding and not appear to be Claude Code or any Anthropic product."
- The `anthropics/claude-code` repository has no open-source licence. Its LICENSE.md reads: "© Anthropic PBC. All rights reserved. Use is subject to Anthropic's Commercial Terms of Service."

**What this means for the Pillar's name.** A building called "Claude Code Pillar" may count as using "Claude Code" "as part of your own product, feature ... name". That is my reading, not settled. A neutral building name, with the real tool named only on the plaque or credits card, avoids the question.

### 1.4 Official logo files (VERIFIED by listing the ZIP)

The press kit ZIP is the only official download I found. Logos are not hosted as separate files. Paths inside the ZIP:

```
Anthropic media resources/Anthropic logos/Claude logos/
  1 Claude logo/SVG/Claude logo - Slate.svg | Claude logo - Ivory.svg | Claude logo - One-color.svg   (+ PNG/ copies)
  2 Claude Code logo/SVG/Claude Code logo - Slate.svg | Claude Code logo - Ivory.svg | Claude Code logo - One-color.svg   (+ PNG/ copies)
  3 Claude Spark/SVG/Claude Spark - Clay.svg   (+ PNG/Claude Spark - Clay.png)
  4 Claude icon/SVG/ClaudeIcon-Rounded.svg | ClaudeIcon-Square.svg   (+ PNG/ copies)
Anthropic media resources/Anthropic logos/Anthropic logos/1 Anthropic logo/, 2 Anthropic symbol/  (SVG + PNG)
```

The "Claude Code logo" files are a lockup: the orange spark, then the words "Claude Code" (I rendered the Slate and Ivory SVGs to check). The ZIP has no usage-rules document. Its only PDF is executive bios. **A press kit download is not permission.** The Trademark Guidelines still apply.

### 1.5 Colours

- **Claude Spark: `#D97757`.** VERIFIED in two places:
  - The official file `Claude Spark - Clay.svg` has a single fill, `#D97757`. "Clay" is the colour name in the file name.
  - Anthropic's own `anthropics/skills` repository, `skills/brand-guidelines/SKILL.md`, lists "Orange: `#d97757` - Primary accent".
- Other values in the official logo SVGs: Slate text `#151514`, Ivory text `#FAF9F5`. The Claude icon SVGs use a gradient from `#D97757` to `#DC6038`.
- The same SKILL.md lists more colours: "Dark: `#141413`", "Light: `#faf9f5`", "Mid Gray: `#b0aea5`", "Light Gray: `#e8e6dc`", "Blue: `#6a9bcc`", "Green: `#788c5d`".

### Sources (section 1)

- https://www.anthropic.com/legal/trademark-guidelines
- https://assets.claude.com/f7874b435aabdaee5f836e888b4439b9b56a934b.pdf
- https://www.anthropic.com/news (Media assets, "Download press kit")
- https://www.anthropic.com/press-kit → https://assets.claude.com/ae59ca4ca194dac9c9dc3bc78c5829468cb0e8af.zip
- https://code.claude.com/docs/en/legal-and-compliance
- https://code.claude.com/docs/en/agent-sdk/overview
- https://www.anthropic.com/legal/consumer-terms
- https://github.com/anthropics/claude-code/blob/main/LICENSE.md
- https://github.com/anthropics/skills/blob/main/skills/brand-guidelines/SKILL.md

---

## 2. OpenAI / Codex

### 2.1 Access note

https://openai.com/brand (title "Design Guidelines") returned **HTTP 403** to every automated fetch, including WebFetch. The quotes below are **SNIPPET** quality: search-engine extracts of that page, consistent across several searches. Read the live page in a browser before relying on the exact wording. A copy kept by a web archive was not used: fetching it was blocked as a way around the site's refusal.

### 2.2 Rules on OpenAI logos and the Blossom (SNIPPET)

- Scope: the page says that "The 'OpenAI' name, the OpenAI logo, the 'ChatGPT' and 'GPT' brands, and other OpenAI trademarks, are property of OpenAI." It is written for "partners, resellers, customers, developers, consultants, publishers, and any other third parties".
- Permitted use (from "How to use our Logos"): "By using our logos, you agree to our Marks usage terms. Use the logo only when it directly relates to OpenAI services. Use the logo exactly as provided and acknowledge that it belongs to OpenAI."
- Prohibited uses (the don'ts in the same section):
  - "Use the logo without permission or outside OpenAI's terms."
  - "Misrepresent your relationship with OpenAI, imply endorsement, or confuse users about sponsorship."
  - "Place the logo on tangible merchandise, promotional items, or modify it in any way."
  - "Incorporate the logo into your own branding, trademark, or design a similar logo."
- Wordmark and Blossom: "Our primary wordmark requires prescribed clear space and should NOT be used with the Blossom." "DON'T add any colors to the Blossom." Search summaries also say the Blossom must not be used as primary branding or combined with unauthorised elements.
- Mark usage terms:
  - "The permission we grant is non-exclusive (we can give it to others) and non-transferrable (you cannot give it to others)."
  - "We may terminate permission to use our Marks at any time, and usage must stop promptly."
  - "Do not feature our Marks more prominently than your own company's name or marks."
  - "By using OpenAI's Marks, you agree that we own them and that any goodwill generated by your use benefits us."
  - "We can review the use of our Marks and require changes if needed."
- Contact: "For legal inquiries, please contact legal@openai.com. For everything else, including permission requests for the use of our logos, questions about these guidelines, or communications that go beyond the cases outlined above, please contact partnercomms@openai.com."
- Related OpenAI terms (SNIPPET):
  - Terms of Use: "You may only use our name and logo in accordance with our Brand Guidelines."
  - App Developer Terms: "You may not otherwise use OpenAI Assets without our prior written consent."

### 2.3 Product names (ChatGPT, GPT, Codex)

- UNVERIFIED: naming rules such as "Powered by GPT-4" being acceptable and "MeowlyticsGPT" not. These come only from third-party summaries of older (2023) versions of the page. I could not confirm them on openai.com, and nothing confirmed a rule that names "Codex".
- The brand page's search description says it offers "guidance for using our wordmarks, typography, trademarks, and brand assets". Treat "ChatGPT" and "Codex" as OpenAI trademarks covered by that page.

### 2.4 Official logo files

- The page offers official logo downloads ("Explore OpenAI brand guidelines and download official logos"), and downloading means agreeing to the Mark usage terms (SNIPPET).
- **Exact file URLs: UNVERIFIED.** The page could not be fetched, so get them from openai.com/brand in a browser.

### 2.5 Codex repository and a Codex-specific mark (VERIFIED)

- https://github.com/openai/codex is licensed **Apache-2.0** (GitHub API `license.spdx_id`, and the LICENSE file). NOTICE reads "OpenAI Codex / Copyright 2025 OpenAI".
- Apache-2.0 section 6 gives no trademark rights: "This License does not grant permission to use the trade names, trademarks, service marks, or product names of the Licensor, except as required for reasonable and customary use in describing the origin of the Work and reproducing the content of the NOTICE file."
- **No Codex mark is published for third parties.**
  - The repo has no logo files. Its only branded image is a screenshot, `.github/codex-cli-splash.png`. A code search for SVGs found only small skill icons.
  - OpenAI's Codex docs mention that users can "use the Codex logo as the app icon" inside the ChatGPT desktop app (https://learn.chatgpt.com/docs/codex-manual.md, July 2026 release notes). That is an in-app setting, not a download.
  - Whether openai.com/brand itself lists a Codex mark is UNVERIFIED (page blocked). Search extracts mention only the wordmark and the Blossom.
- Official descriptions (VERIFIED):
  - README: "Codex CLI is a coding agent from OpenAI that runs locally on your computer."
  - Repo description: "Lightweight coding agent that runs in your terminal".

### Sources (section 2)

- https://openai.com/brand/ (HTTP 403 to automated fetch; SNIPPET quotes)
- https://openai.com/policies/row-terms-of-use/ (SNIPPET)
- https://openai.com/policies/developer-apps-terms/ (SNIPPET)
- https://github.com/openai/codex (README, LICENSE, NOTICE; VERIFIED through the GitHub API)
- https://developers.openai.com/codex/llms.txt (VERIFIED)
- https://learn.chatgpt.com/docs/codex-manual.md (VERIFIED)

---

## 3. OpenCode (by Anomaly)

### 3.1 Who makes it (VERIFIED)

- Maker: **Anomaly**. Press page: "Anomaly is the company behind OpenCode. It builds open source tools for developers."
- Legal entity: **ANOMALY INNOVATIONS, INC.** The Terms of Use say "These Terms of Use ... are a binding contract between you and ANOMALY INNOVATIONS, INC.". They are governed by Delaware law.
- GitHub: org `anomalyco` ("Anomaly"), repo https://github.com/anomalyco/opencode (default branch `dev`).
- Licence: **MIT** (GitHub API; the LICENSE file begins "MIT License / Copyright (c) 2025 opencode").
- Docs one-liner: "OpenCode is an open source coding agent. It's available as a terminal-based interface, desktop app, or web app." (https://opencode.ai/docs)
- Press short version: "OpenCode is an open source coding agent by Anomaly, with apps for desktop, the terminal and mobile, and an SDK."

### 3.2 What the brand page permits and forbids (VERIFIED, exact)

- Trademarks: "OpenCode and the OpenCode logo are trademarks of Anomaly. Do not use them to suggest that Anomaly endorses or sponsors you, in your product or company name, or on merchandise without permission. For questions, email press@anoma.ly."
- Press page: "You can use these files to write about OpenCode. Do not change them, and do not suggest that OpenCode endorses your work."
- Naming: "Write OpenCode as one word, with a capital O and a capital C. Do not write Opencode, Open Code, OpenCode AI or Open-Code." Also: "Use the lowercase opencode only in code and package names".
- Project names: "Lead with your own name, so it is clear that the project is yours. Write Linear for OpenCode or name the package opencode-linear. Do not write OpenCode Linear or Linear by OpenCode."
- Usage:
  - "Use the light versions on light backgrounds and the dark versions on dark backgrounds. The logo and the wordmark are separate, so use one or the other, never both together."
  - Clear space: "Keep at least two strokes of space on every side of the logo and the wordmark."
- Do not:
  - "Do not recolor the logo in new colors."
  - "Do not use a single bright color."
  - "Do not fill the logo with a gradient."
  - "Do not swap the tones."
  - "Do not stretch or squash the logo."
  - "Do not add drop shadows."
  - "Do not add glows or outlines."
  - "Do not put other words next to the logo."
  - "Do not use low-contrast grey on grey."
  - "Do not put the grey two-tone logo on a colored background, where its greys turn muddy."
- Integrations: "Plugins, providers and tools that work with OpenCode, and projects built with it, can say so. Use a badge or a partner lockup, and name your project so it is clear that it is yours." For badges: "do not change the colors or the text". The badges come in "Works with OpenCode" and "Built with OpenCode" styles.
- Pixel sizes (useful for a 2D game):
  - "The logo's proportions are fixed at 4:5 ... Scale it in steps of 4 × 5px, so every edge and every stroke lands on a whole pixel."
  - Minimum sizes: logo "At least 16 × 20px, with a 4px stroke"; wordmark "At least 117 × 21px, with a 3px stroke".

### 3.3 Official logo files (VERIFIED: each URL below returned HTTP 200 on 2026-11-20)

All assets in one ZIP: https://opencode.ai/files/site/2026-11/opencode-brand-assets.zip

Individual files: `https://opencode.ai/brand/files/<name>`, each available as `.svg` and `.png` unless noted.

| File stem | What the page calls it |
|---|---|
| `opencode-logo-light` / `opencode-logo-dark` | Logo, light / dark |
| `opencode-logo-light-square` / `opencode-logo-dark-square` | Square logo (padding for square crops) |
| `opencode-logo-transparent-light` / `opencode-logo-transparent-dark` | "Default" logo. The page says to use it "almost everywhere". Its inner shade is transparent. Note: the `-light` file is labelled "Dark" (dark ink, for light backgrounds) |
| `opencode-wordmark-light` / `opencode-wordmark-dark` | Wordmark |
| `opencode-wordmark-transparent-light` / `opencode-wordmark-transparent-dark` | Default wordmark |
| `opencode-wordmark-simple-light` / `opencode-wordmark-simple-dark` | Simple single-colour wordmark |
| `opencode-wordmark-solid-light` / `opencode-wordmark-solid-dark` | "Simple" wordmark for flat coloured backgrounds |
| `opencode-avatar-dark-1024.png` / `opencode-avatar-light-1024.png` | 1024px avatars (PNG only) |

Badges: https://opencode.ai/files/site/2026-11/brand/badges/opencode-built-with-a-light.zip (also `-dark`, and `opencode-works-with-a-light.zip` / `-dark`).

Colours (logo and wordmark only):
- Light set: Ink `#1F1F1F`, Ink 70% `#626262`, Ink 20% `#D2D2D2`.
- Dark set: Ink `#EEEEEE`, Ink 72% `#AEAEAE`, Ink 28% `#4B4B4B`.
- The page says to use them "for the logo and the wordmark only, not for other text or backgrounds". The fetched `opencode-logo-transparent-light.svg` uses `#1F1F1F` with a 0.2 fill-opacity shade, which matches.

### Sources (section 3)

- https://opencode.ai/brand (and Markdown twin https://opencode.ai/brand.md)
- https://opencode.ai/press
- https://opencode.ai/docs
- https://opencode.ai/legal and https://opencode.ai/legal/terms-of-service
- https://github.com/anomalyco/opencode and https://github.com/anomalyco/opencode/blob/dev/LICENSE (GitHub API)
- https://anoma.ly

---

## 4. Tripo3D (https://www.tripo3d.ai/)

### 4.1 Access note

Every page on www.tripo3d.ai (home, /terms, /privacy, /pricing, help pages) returned **HTTP 403** to automated fetches.

- VERIFIED: the developer site has the same "Terms of User Agreement", with "Last updated: July 11, 2025", at https://developers.tripo3d.ai/en/terms. The API docs are also fetchable.
- SNIPPET (newer): search results show that the live www.tripo3d.ai/terms has **"Last updated" November 13, 2026**, and that its free-plan wording changed. I could not read that version.

### 4.2 Terms of User Agreement, developer-site copy, July 11, 2025 (VERIFIED, exact)

- Operator: "Holymolly Ltd ('Holymolly', 'Company')", with Tripo as the service name. Governing law: "THE LAWS OF HONG KONG". Disputes go to HKIAC arbitration seated in Hong Kong.
- Free users (5.2.1): "For Users who access and use the Services free of charge ('Free Users'), Tripo retains all rights, including without limitation the rights to use, copy, reproduce, modify, adapt, publish, translate, create derivative works from, distribute, promote, transfer, authorize, license, optimize, derive revenue or other remuneration from, communicate to the public, perform, and display the Inputs and Outputs submitted or generated by Free Users, as well as all Intellectual Property rights arising therefrom."
- Paid users (5.2.2): "Paid Users generally have all rights (including but not limited to: use, copy, reproduce, modify, adapt, publish, translate, create derivative works from, distribute, promote, transfer, authorize and license, optimize, derive revenue or other remuneration from, and communicate to the public, perform and display) of the Inputs and Outputs by the paid Users and the Intellectual Property Rights based on the Inputs and Outputs by the paid Users."
  - Condition: this is "subject to ... the consent and authorization to authorize the Company to use and display the Inputs and Outputs as may be necessary for Service provision ... royalty-free, perpetual, irrevocable, worldwide, non-exclusive basis".
- Training (last sentence of the paid-user paragraph): "For the avoidance of doubt, Company will not use Inputs and Outputs as training data to train, validate, test, or improve any AI Technology." Because of where it sits, it reads as covering paid users. Free users get no such promise.
- Commercial use (3.2): "you may use Outputs for lawful commercial or non-commercial purposes, so long as such Outputs are not distributed or made available to third parties in a manner inconsistent with this Agreement or applicable laws". Also forbidden: using Outputs "to create models or services that directly compete with Holymolly".
- No exclusivity: "It is possible for other Users to receive Outputs that are similar or identical to yours. Tripo does not provide any guarantee of exclusivity for Outputs".
- Storage and retention:
  - "Tripo has no obligation to store any of Inputs and Outputs".
  - "If you do not choose, the system may default to its most permissive setting."
  - On termination, content in public areas "may be retained in perpetuity".

### 4.3 Live terms, November 13, 2026 (SNIPPET / UNVERIFIED)

Search extracts of www.tripo3d.ai/terms describe a rewritten section 5.2:
- Free-tier outputs are public by default. The creator waives copyright where the law allows, so anyone may use them, including commercially, without credit. Uploaded source files are excluded.
- Paid content stays with the user, can be used commercially and kept private, and stays "paid" after a downgrade.
- Making paid work public gives Tripo a promotional licence.

Search extracts of Tripo's pricing page and blog contradict this for the free plan: "IP belongs to Tripo", "commercial use with attribution", "CC BY 4.0". **Free-plan rights are unresolved.** Read the live terms and pricing page in a browser before relying on free-plan output.

### 4.4 Privacy, training and retention

- API FAQ (VERIFIED, https://docs.tripo3d.ai/other/support-faq.html):
  - "7. Will API inputs and generated models be used for training? No. We do not use any customer data for training."
  - "The Tripo API does not collect, store, or process users' personal data."
  - "Tripo will retain user inputs and generated data for XXX." (an unfilled placeholder, as published)
  - "For enterprise customers, Tripo can set data retention periods on request."
- Privacy Policy, www.tripo3d.ai/privacy (SNIPPET): the operator is Holymolly Limited. "We do not use personal information to train our models." Anonymised or aggregated data, including prompts and outputs, may be used to improve the service. Deleting content triggers deletion "subject to applicable law and our deletion process". The search showed an effective date of November 13, 2026.

### 4.5 Pricing and commercial use per plan

- API (VERIFIED, https://developers.tripo3d.ai/en/pricing): pay-as-you-go, "1 credit = $0.01 USD". For example, Image to 3D is $0.20 without texture and $0.30 with standard texture. API users pay, so the paid-user terms apply. The FAQ says web-app and API billing are separate.
- Web-app plans (free vs paid tiers, credit counts, public vs private models): UNVERIFIED. The pricing page returned 403, and search extracts disagree (for example, 200 vs 300 free credits per month).

### 4.6 What this means for Ochrebound (my reading)

Generate on a paid plan or the API. Check the "private" setting before each generation. Keep a dated PDF or screenshot of the terms in force when each asset is made. Do not upload anything you lack rights to: section 3.1 makes you responsible for Inputs.

### Sources (section 4)

- https://developers.tripo3d.ai/en/terms (VERIFIED, July 11, 2025)
- https://developers.tripo3d.ai/en/pricing (VERIFIED)
- https://docs.tripo3d.ai/other/support-faq.html (VERIFIED)
- https://www.tripo3d.ai/terms, https://www.tripo3d.ai/privacy, https://www.tripo3d.ai/product-doc/getting-started/pricing-credits (HTTP 403; SNIPPET only)

---

## 5. Credits card: "about the real tools"

Company lines leave out people's personal details on purpose. Avoid star counts or user numbers: they change weekly.

| Company | Line for the card | Status and source |
|---|---|---|
| **Anthropic** | Anthropic is a frontier AI company building reliable, interpretable, and steerable artificial intelligence systems. Founded in 2021. San Francisco, California. | VERIFIED. Description and "Founded in 2021": https://www.anthropic.com/events/builder-summit-bengaluru. The Series B post also says "Since its founding at the beginning of 2021": https://www.anthropic.com/news/anthropic-raises-series-b-to-build-safe-reliable-ai. City: the Privacy Policy gives "Anthropic PBC with a registered address at ... San Francisco, CA 94104" (https://www.anthropic.com/legal/privacy). Also: "Anthropic is a public benefit corporation" (https://www.anthropic.com/company) |
| **OpenAI** | OpenAI is an AI research and deployment company. Announced in December 2015. San Francisco, California. | SNIPPET. "OpenAI is an AI research and deployment company": https://openai.com/about/. The "Introducing OpenAI" post is dated December 11, 2015: https://openai.com/index/introducing-openai/. "Ten years" says "we didn't officially get started for another few weeks, in early January of 2016": https://openai.com/index/ten-years/. **San Francisco: UNVERIFIED on an OpenAI page** (all openai.com pages returned 403). Only encyclopedia-type sites confirmed it |
| **Anomaly** (maker of OpenCode) | Anomaly is the company behind OpenCode. It builds open source tools for developers. | VERIFIED, https://opencode.ai/press. Legal name Anomaly Innovations, Inc. (https://opencode.ai/legal/terms-of-service). **Founding year and HQ: UNVERIFIED by Anomaly's own pages.** Y Combinator's directory lists "Founded: 2010", "Location: Toronto, Canada", "Batch: Winter 2021" (https://www.ycombinator.com/companies/opencode). The Terms give a San Francisco mailing address for arbitration opt-outs. Leave year and city off, or credit them to YC |

Product one-liners from each tool's own docs (all VERIFIED):

- **Claude Code**: "Claude Code is an agentic coding tool that reads your codebase, edits files, runs commands, and integrates with your development tools." (https://code.claude.com/docs/en/overview; the page goes on: "Available in your terminal, IDE, desktop app, and browser.")
- **Codex**: "Codex CLI is a coding agent from OpenAI that runs locally on your computer." (https://github.com/openai/codex README). Docs index line: "Build with the Codex CLI, IDE extension, and cloud automation to speed up development." (https://developers.openai.com/codex/llms.txt)
- **OpenCode**: "OpenCode is an open source coding agent. It's available as a terminal-based interface, desktop app, or web app." (https://opencode.ai/docs). The press page adds: first release 2025, MIT licensed (https://opencode.ai/press).

---

## 6. Non-affiliation disclaimer: general guidance (US, not legal advice)

### Nominative fair use

US law lets you use someone else's trademark to refer to their own product. The Ninth Circuit set the test in *New Kids on the Block v. News America Publishing*, 971 F.2d 302 (9th Cir. 1992, decided July 24, 1992). VERIFIED, exact:

> "a commercial user is entitled to a nominative fair use defense provided he meets the following three requirements: First, the product or service in question must be one not readily identifiable without use of the trademark; second, only so much of the mark or marks may be used as is reasonably necessary to identify the product or service; and third, the user must do nothing that would, in conjunction with the mark, suggest sponsorship or endorsement by the trademark holder."

Footnote 7 of the same opinion explains why **a stylised logo is riskier than the plain name**:

> "Thus, a soft drink competitor would be entitled to compare its product to Coca-Cola or Coke, but would not be entitled to use Coca-Cola's distinctive lettering."

INTA's fact sheet (updated December 16, 2020) states the same three conditions for a general audience: "(1) the product or service in question is not readily identifiable without use of the trademark; (2) only so much of the mark as is reasonably necessary to identify the product or service is used; and (3) use of the mark does not suggest sponsorship or endorsement by the trademark owner." Not every court applies the same test, and other countries use different doctrines (the INTA sheet names the EU, Canada and Japan among others).

### What follows for Ochrebound (my reading of the sources, not legal advice)

- Plain names in the game's own font fit the test best. Official logos go beyond "only so much ... as is reasonably necessary", unless the owner grants permission or its policy allows the use (OpenCode).
- A disclaimer supports the third condition but does not override a company's own logo terms.
- Anthropic forbids a trademark symbol on its marks ("Do not use a trademark symbol with the trademarks"). Write ownership in words, not with ™ or ®.

### Sample disclaimer (adjust to what you actually ship)

> Ochrebound is an independent game. It is not affiliated with, sponsored by, or endorsed by Anthropic, OpenAI or Anomaly. Claude and Claude Code are trademarks of Anthropic, PBC. OpenAI and Codex are trademarks of OpenAI. OpenCode and the OpenCode logo are trademarks of Anomaly. These names refer only to the real tools.

Place it on the credits card and the store page. A short version can go near first contact with the Pillars ("Real tools, no affiliation. See credits.").

### Sources (section 6)

- https://law.resource.org/pub/us/case/reporter/F2/971/971.F2d.302.90-56258.90-56219.html (full opinion, VERIFIED)
- https://www.inta.org/fact-sheets/fair-use-of-trademarks-intended-for-a-non-legal-audience/ (VERIFIED)

---

## 7. Compliance plan options

Options: **(a)** official logo, unmodified, on a plaque, with a disclaimer. **(b)** name only, in the game's own typography. **(c)** written permission needed first.

### Anthropic: Claude Code Pillar

- **(a) Not allowed without approval.** Deciding sentence (Trademark Guidelines, VERIFIED): "You may only use our trademarks as specifically permitted by us and only in materials we approve beforehand." For Claude Code specifically: "Any other use of Anthropic's names or logos is governed by our Trademark Guidelines and requires our written permission."
- **(b) Not granted by the policy.** The guidelines count "our names" as trademarks. The only plain-text use the Claude Code page allows is for products that ship or run Claude Code: "You can accurately say, in plain text, that your product has Claude Code preinstalled or that it runs Claude Code." Any other plain-name use relies on nominative fair use (section 6), not on Anthropic's permission.
- **(c) Required for the logo.** Contact named in the policy: marketing@anthropic.com. Consumer Terms: "To seek permission, please email us at marketing@anthropic.com." If approved, Anthropic "will supply an image ... and specific requirements regarding size, pixels, spacing".

### OpenAI: Codex Pillar

- **(a) Not allowed without permission.** Deciding sentence (SNIPPET): on the list of don'ts, "Use the logo without permission or outside OpenAI's terms." Also "Use the logo only when it directly relates to OpenAI services" and "Place the logo on tangible merchandise, promotional items, or modify it in any way" (don't). **There is no Codex logo to use.** The only official marks offered are the OpenAI wordmark and the Blossom, and the wordmark "should NOT be used with the Blossom".
- **(b) Not granted by the policy.** Terms of Use (SNIPPET): "You may only use our name and logo in accordance with our Brand Guidelines." Plain-name use relies on nominative fair use.
- **(c) Required for the logo.** Policy: "For everything else, including permission requests for the use of our logos ... please contact partnercomms@openai.com." (SNIPPET)

### OpenCode: OpenCode Pillar

- **(a) Permitted as the policy reads, within its rules.** Deciding sentence (VERIFIED): "Do not use them to suggest that Anomaly endorses or sponsors you, in your product or company name, or on merchandise without permission."
  - The page needs permission only for endorsement claims, product or company names, and merchandise. A building logo in the game is none of these.
  - Press page condition: "Do not change them, and do not suggest that OpenCode endorses your work."
  - Rules to follow in the game:
    - Use the unmodified file. No recolouring, tint, lighting or grading: "Do not recolor the logo in new colors", and no glows or outlines.
    - No words beside the logo ("Do not put other words next to the logo").
    - Logo or wordmark, never both.
    - Two strokes of clear space.
    - Scale in 4 × 5 px steps; at least 16 × 20 px for the logo or 117 × 21 px for the wordmark.
    - Light or dark variant to match the background.
  - The policy does not mention games or in-world depictions. If you want certainty, ask press@anoma.ly.
- **(b) Allowed.** Naming rule: "Write OpenCode as one word, with a capital O and a capital C." Name the building so the game leads: "Lead with your own name, so it is clear that the project is yours".
- **(c) Needed only** for merchandise, for OpenCode in the game's or company's name, or for anything suggesting endorsement.

### Practical notes for all three (my reading)

- **Logos as pixel art.** Redrawing or downscaling a logo into pixel art is an alteration. Each policy bans that:
  - Anthropic: "No alterations ... (changes to color, font, proportion, or otherwise)".
  - OpenAI: "modify it in any way".
  - OpenCode: recolour, gradient, stretch, glow and similar are all on its don't list.

  Render any official logo from the vector file, at whole-pixel scale, on an unlit layer that skips colour grading, fog and bloom.
- **Building names.** "Claude Code Pillar" or "OpenCode Pillar" may run into the Claude Code naming rule (section 1.3) and OpenCode's lead-with-your-own-name rule. A neutral in-world name, with the real tool named on the plaque or credits, is the cleaner pattern.
- **A path you can ship today.** Use (b) for Claude Code and Codex: plain names in the game's own font, no logos, the disclaimer in section 6, and no colour schemes that copy the brands. Use (a) for OpenCode under its rules. Swap in the Anthropic and OpenAI logos only if written permission arrives. Keep the permission emails with the build.
- **Contacts named in the policies (I contacted none of them):** marketing@anthropic.com, partnercomms@openai.com (legal: legal@openai.com), press@anoma.ly.
