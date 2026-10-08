# Plan: Chrome extension that generates comments inside LinkedIn

**Date:** 08/10/2026
**Status:** Implemented (08/10/2026)

## Objective

Generate a comment for a LinkedIn post **without leaving LinkedIn**. A Chrome extension adds a
*Generate comment* button to every post. The button opens a small panel (tone + observations); the
panel calls the existing `POST /api/comments` with the post's text, and the generated comment is
typed into that post's LinkedIn comment box. The user reviews it and clicks **Post** themselves.

Concrete gains:

- No copy/paste of the post into the web app, and no Selenium call (`/api/content`) to fetch it: the
  text is read from the page the user is already looking at, so it also works for posts that need
  login.
- Same prompts, tone list, history and cost tracking as the web app: every call goes through
  `/api/comments`, so it is recorded in `CommentGeneration` (plan 004) and shows on the *Usage* screen.
- One click per post instead of switching tabs.

This plan is executed **iteratively** (decided with the user): the LinkedIn markup of the comment
box was not captured before writing it, so the selectors in Phase 3 are a best guess to be confirmed
and adjusted against the real page during execution.

## Current State

- Backend: `CommentsController` — `POST /api/comments` with `{ text, tone, observations }` →
  `{ comment }`; failures → `{ detail }` with 500, missing `text` → 400. CORS policy `AllowAll`
  (`Program.cs`). The port is `API_PORT` (no fixed default).
- Web: `src/web/src/pages/Home/index.tsx` has the tone list as 24 hard-coded `<option>`s
  (`✅ Agreement` … `🌟 Visionary`); the option text itself is sent as `tone`.
- No extension exists. `src/` has only `server/` and `web/`.

### What is known about LinkedIn's markup (feed, captured 07/10/2026)

LinkedIn's class names are obfuscated (`ebumkh`, `ebul3e`, …) and change between releases — they
must **never** be used. Stable hooks found in the captured feed posts:

| Need | Hook |
|---|---|
| Post card | `div[role="listitem"][componentkey^="update-card-"]` (also wraps promoted posts) |
| Post text | `[data-testid="expandable-text-box"]` — contains the **full** text even while "…more" is shown; line breaks are `<br>` |
| "…more" button | `[data-testid="expandable-text-button"]`, **inside** the text box (its text must be excluded) |
| Action bar | parent of the `button` that contains `svg#comment-small` (siblings: `svg#thumbs-up-outline-small`, `#repost-small`, `#send-privately-small`) |
| Comment button | `button:has(svg#comment-small)` |

**Not known yet:** the comment editor that opens after clicking *Comment* (element, `contenteditable`
/ `role="textbox"`, where it sits relative to the post card) and the single post page
(`/feed/update/urn:li:activity:…`) markup.

## Proposal

```
src/extension/                   (new yarn project, Manifest V3, Vite + TypeScript, plain CSS)
├── manifest.json                content script on https://www.linkedin.com/*, service worker, options page
├── src/
│   ├── background.ts            service worker: the only place that calls the API (fetch)
│   ├── content/
│   │   ├── index.ts             MutationObserver → finds posts, injects the button once per post
│   │   ├── linkedinDom.ts       ALL LinkedIn selectors + readPostText / openCommentBox / insertComment
│   │   ├── panel.ts             tone/observations panel (Shadow DOM) + states
│   │   └── panel.css
│   ├── options/                 options page: API origin, default tone, "Test connection"
│   │   ├── index.html, index.ts, styles.css
│   └── shared/
│       ├── tones.ts             the 24 tones (copy of the web app's list)
│       ├── settings.ts          chrome.storage.sync wrapper: apiOrigin, defaultTone
│       └── messages.ts          typed messages content ⇄ background
└── tests/                       Vitest + jsdom: linkedinDom.ts against synthetic fixtures
```

### Flow

```
click "Generate comment" on a post
  → panel: tone (default from settings), observations, [Generate]
  → content: readPostText(post)
  → chrome.runtime.sendMessage({ type: "generate-comment", text, tone, observations })
  → background: fetch(`${apiOrigin}/api/comments`) → { comment } | { detail }
  → content: openCommentBox(post) → insertComment(editor, comment)
  → panel shows the comment + [Copy] [Regenerate]; "Review it and click Post"
```

- **Text:** clone the text box, remove the "…more" button, turn `<br>` into `\n`, take `textContent`,
  trim. Empty text → the panel says so and no call is made.
- **Insert:** click the post's *Comment* button if no editor is open, wait (poll, up to ~3 s) for the
  editor inside the post card, focus it, select its content and use
  `document.execCommand("insertText", …)` so LinkedIn's editor receives real input events (setting
  `textContent` directly does not update its internal state, and *Post* stays disabled).
  *Regenerate* replaces the text the same way.
- **Fallback:** if the editor is not found or the inserted text is not there afterwards, the panel
  keeps the comment visible with *Copy* and says "Could not fill the comment box — copy it".
- **Never** clicks *Post*, never submits anything.
- **Errors:** API not configured → link to the options page; network error → "API not reachable at
  <origin>"; `{ detail }` → shown as is.

## Design Decisions

### 1. A button on each post, a panel per post, insert into the comment box (decided with the user)

The button sits in the post's action bar; the panel opens under it with tone and observations; the
result goes into LinkedIn's comment box and the user posts it.

*Alternatives considered and rejected:* toolbar popup (works only on a single post page, one more
click); one-click generation with a default tone (no observations); copy to clipboard only (an extra
paste per comment — kept only as the fallback).

### 2. API origin in an options page (decided with the user)

`apiOrigin` (e.g. `http://localhost:<API_PORT>`) and `defaultTone` live in `chrome.storage.sync`.
No default origin: until it is set, the panel links to the options page. *Test connection* calls
`GET /api/health`.

*Alternative considered and rejected:* fixed at build time — a rebuild for every port change.

### 3. The service worker calls the API, not the content script

A `fetch` from the content script runs as the `linkedin.com` page: an HTTPS public site calling
`http://localhost` is subject to CORS and Chrome's Private/Local Network Access checks (preflight
or permission prompt). The service worker with `host_permissions` for the API origin is not.
`host_permissions` covers `http://localhost/*` and `http://127.0.0.1/*`; any other origin saved in
the options page is requested at save time through `optional_host_permissions`.

*Alternative considered and rejected:* fetch in the content script — depends on the API's CORS
headers and on Chrome's local-network rules, which are still changing.

### 4. Plain TypeScript, no React, panel in a Shadow DOM

The content script runs on every LinkedIn page; the panel is a few inputs. Shadow DOM keeps
LinkedIn's CSS out of the panel and the panel's CSS out of LinkedIn. The options page is a single
form, also plain TypeScript.

*Alternative considered and rejected:* React (+ `@crxjs/vite-plugin`) — a framework runtime injected
into every LinkedIn tab for one small panel, plus a plugin to bundle it.

### 5. All LinkedIn selectors in `linkedinDom.ts`

LinkedIn changes its markup; when the extension breaks, only one file changes. No obfuscated class
names — only `data-testid`, `role`, `componentkey` prefixes and SVG icon ids. Posts are found from
the comment button upwards (`button:has(svg#comment-small)` → closest ancestor that contains a
`[data-testid="expandable-text-box"]`, taking the **first** one, so comments under the post are not
read), which also works where the `update-card-` wrapper is missing (single post page, to confirm).
Each processed post is marked with `data-linkedinutils` so the observer injects one button only.

*Alternative considered and rejected:* scraping the post through `/api/content` (Selenium) by URL —
slow, needs the post URL, and fails on posts that need login.

### 6. Separate yarn project, tone list copied

`src/extension` has its own `package.json`, like `src/web`. `shared/tones.ts` is a copy of the web
app's list (the backend accepts any string as `tone`).

*Alternative considered and rejected:* a shared package or importing from `src/web` — couples two
build setups for a 24-line list. The drift risk is noted below.

### 7. Build with Vite, two outputs

Content scripts cannot be ES modules, so `content/index.ts` is built as a single IIFE (Vite library
mode, second config); `background.ts` (module service worker) and the options page come from the
main Vite build. `manifest.json` is copied into `dist/`, which is loaded in Chrome with
*Load unpacked*. No store publishing.

## Phases

React/TypeScript work goes to the `Flowing-reactFrontendDeveloper` agent and follows the
`Flowing-React` skill and `~/.claude/references/REACT-REFERENCE.md` where they apply to non-React
TypeScript (naming, strict TypeScript, plain `styles.css`, no inline styles). No backend changes.

### Phase 1 — Scaffold, options page and API call

- `src/extension`: `package.json` (yarn; scripts `build`, `lint`, `test`), `tsconfig.json`,
  `vite.config.ts` + `vite.content.config.ts`, `eslint.config.js`, `manifest.json` (MV3,
  `permissions: ["storage"]`, `host_permissions` localhost/127.0.0.1, `optional_host_permissions`
  `["http://*/*", "https://*/*"]`, content script on `https://www.linkedin.com/*`), `@types/chrome`.
- `shared/settings.ts`, `shared/messages.ts`, `shared/tones.ts`, `background.ts` (handles
  `generate-comment` and `check-health`, returns `{ ok, comment }` / `{ ok: false, error }`).
- Options page: API origin, default tone, *Save*, *Test connection*.
- `.gitignore`: `src/extension/node_modules`, `src/extension/dist`.

**Acceptance:** `yarn build` in `src/extension` produces `dist/manifest.json`, `dist/content.js` (no
`import` statements) and the options page; `yarn lint` passes; manual: *Load unpacked* `dist/`
without errors on `chrome://extensions`, saving `http://localhost:<API_PORT>` and clicking *Test
connection* with the API running shows "Connected".

### Phase 2 — Button, panel and text on the feed

- `linkedinDom.ts`: `findPosts(root)`, `getActionBar(post)`, `readPostText(post)`.
- `content/index.ts`: `MutationObserver` on `document.body` (debounced), injects the button once per
  post; `panel.ts` + `panel.css`: tone select (default from settings), observations, *Generate*,
  loading/error states, generated comment with *Copy* and *Regenerate*.
- Tests (Vitest + jsdom) with **synthetic** fixtures reproducing the hooks in *Current State* (no real
  LinkedIn content in the repo): text with `<br>` and the "…more" button → exact text with `\n` and
  no "more"; a post with comments → only the post text; `findPosts` ignores already marked posts.

**Acceptance:** `yarn test`, `yarn build` and `yarn lint` pass; manual on `linkedin.com/feed`: every
post (promoted included) shows one *Generate comment* button, also after scrolling loads more posts;
*Generate* shows a comment in the panel; the call appears on the web app's *Usage* screen with the
full post text (not cut at "…more").

### Phase 3 — Fill the comment box (iterative)

- `linkedinDom.ts`: `openCommentBox(post)`, `insertComment(editor, text)` as in *Proposal*; the
  editor selector starts as `[contenteditable="true"], [role="textbox"]` inside the post card and is
  **adjusted against the real page** with the user.
- Panel: after generating, fill the box; *Regenerate* replaces it; fallback message + *Copy* when
  filling fails.
- Check the single post page (`/feed/update/urn:li:activity:…`) and adjust `findPosts` if needed.
- Record in the Execution Log the final selectors and anything that differs from this plan.

**Acceptance:** `yarn test`, `yarn build`, `yarn lint` pass; manual on the feed and on a single post
page: after *Generate*, the post's comment box is open and contains the comment, LinkedIn's *Post*
button is enabled, and nothing is posted until the user clicks it; *Regenerate* replaces the text
(no duplicate); with the editor hidden/removed via DevTools the panel shows the fallback with *Copy*.

### Phase 4 — Docs

- `src/extension/README.md`: build, *Load unpacked*, options, how to update selectors.
- Root `README.md`: the extension in the layout and run instructions; project `.claude/CLAUDE.md`:
  layout entry, plan `005`, gotcha "LinkedIn selectors live only in `linkedinDom.ts`".

**Acceptance:** the three files mention `src/extension`, `yarn build` and *Load unpacked*;
`.claude/CLAUDE.md` lists plan `005`.

## Affected Files

**Extension (new):** `src/extension/**` (manifest, Vite configs, `background.ts`, `content/*`,
`options/*`, `shared/*`, `tests/*`, `README.md`).
**Repo:** `.gitignore`, `README.md`, `.claude/CLAUDE.md`.
**Backend / web:** none.

## Risks

- **LinkedIn changes its markup** — the button disappears or the text/editor is not found. Mitigation:
  only stable hooks, all in `linkedinDom.ts`, the *Copy* fallback, and tests that pin the expected
  structure.
- **The comment editor ignores programmatic text** — *Post* stays disabled or the text vanishes on
  focus. Mitigation: `execCommand("insertText")` (real input events); if that fails in Phase 3,
  try a synthetic `paste` event with `DataTransfer`, and keep the fallback.
- **LinkedIn's terms** — automated activity can get an account restricted. The extension only reads
  the visible post and fills a draft on a user click; it never posts, likes or scrolls by itself.
- **Tone list drift** — the web app and the extension each have a copy; a new tone must be added in
  both (noted in the README).
- **No API authentication** — the extension sends post texts to whatever origin is configured.
  Acceptable for a local, personal tool; the API must not be exposed publicly as is (same as plan 004).

## Out of Scope

- Publishing to the Chrome Web Store, Firefox/Edge builds, auto-update.
- Clicking *Post*, reacting, or any automatic action without a click.
- Replies to comments, messages, articles, or posts outside `www.linkedin.com`.
- Reading images, videos, documents or the post's comments.
- Backend changes (a tone list endpoint, authentication, tagging calls as "extension").
- Sharing code between `src/web` and `src/extension`.

## Execution Log

### Phase 1 — Scaffold, options page and API call — Done (08/10/2026)
- Done by: Flowing-reactFrontendDeveloper; orchestrator (`src/extension/.gitignore`, same pattern as `src/web`)
- Acceptance: `yarn build` → passed (`dist/manifest.json`, `dist/content.js` with no `import`, options page);
  `yarn lint` → passed; *Load unpacked* + options → passed (user)
- Compliance review: 2 iterations — 1 fixed (options page CSS classes prefixed `options-*`), 0 won't fix, 0 remaining
- Deviations: options page emitted at `dist/src/options/index.html` (`options_ui`, `open_in_tab`);
  `DEFAULT_TONE` = first tone (`✅ Agreement`); `yarn test` runs Vitest with `--passWithNoTests` until Phase 2;
  root `.gitignore` untouched — `src/extension/.gitignore` instead, like `src/web`
- Pending: none

### Phase 2 — Button, panel and text on the feed — Done (08/10/2026)
- Done by: Flowing-reactFrontendDeveloper
- Acceptance: `yarn test` → passed (6 tests); `yarn build` → passed (`content.js` IIFE, no `import`, panel CSS inlined);
  `yarn lint` → passed; buttons on every post / *Generate* / *Usage* screen → passed (user)
- Compliance review: 1 iteration — 0 findings
- Deviations: a candidate post that contains another candidate's comment button is dropped (so comments
  do not get their own button) — to confirm on the real feed; "API not configured" is checked in the
  content script by reading settings (the API call itself still goes through the background); new
  `open-options` message; `jsdom` dev dependency for the tests; panel classes prefixed `lu-`
- Pending: none. User feedback: put the comment straight into LinkedIn's comment box instead of
  showing it with a *Copy* button (Phase 3)

### Phase 3 — Fill the comment box (iterative) — Done (08/10/2026)
- Done by: Flowing-reactFrontendDeveloper
- Acceptance: `yarn test` → passed (12 tests); `yarn build` → passed (no `import` in `content.js`);
  `yarn lint` → passed; feed / single post page / Post enabled / Regenerate → passed (user)
- Compliance review: 1 iteration — 0 findings
- Deviations (decided with the user): the comment is no longer shown in the panel with *Copy* — after
  *Generate* it goes straight into the comment box and the panel only says "Comment inserted"; the
  comment + *Copy* appear only as the fallback. The action-bar button is icon-only (inline SVG
  sparkle, `aria-label`/`title` "Generate comment").
- Selectors (first guess): editor `EDITOR_SELECTOR = '[contenteditable="true"], [role="textbox"]'`,
  searched inside `post.closest('[role="listitem"]') ?? post`; insert via `execCommand("insertText")`,
  then a synthetic `paste` event; debug logs prefixed `[LinkedInUtils]`
- Pending: none — the first-guess editor selector worked on the real page, no adjustment needed

### Phase 4 — Docs — Done (08/10/2026)
- Done by: orchestrator
- Acceptance: `README.md`, `src/extension/README.md` and `.claude/CLAUDE.md` mention `src/extension`,
  `yarn build` and *Load unpacked* → passed; `.claude/CLAUDE.md` lists plan `005` → passed
- Compliance review: 1 iteration — no matching guideline for README files, 0 findings
- Deviations: `src/extension/README.md` written by the orchestrator (docs, not code); it also
  documents the selector table, the debug logs and the tone-list copy
- Pending: none
