# LinkedInUtils Chrome extension

Adds a *Generate comment* icon (sparkle) to every post on `www.linkedin.com`. Clicking it opens a
small panel (tone + observations); *Generate* reads the post text from the page, calls the
LinkedInUtils API (`POST /api/comments`) and types the comment into the post's comment box. You
review it and click LinkedIn's *Post* yourself — the extension never posts anything. *Regenerate*
replaces the text in the box. If the box cannot be filled, the panel shows the comment with *Copy*.

Every call goes through the same API as the web app, so it is recorded on the *Usage* screen.
Design and decisions: [plan 005](../../docs/plans/005-chrome-extension.md).

## Build and install

```bash
cd src/extension
yarn install
yarn build      # type-check + background/options build + content script (IIFE) → dist/
yarn lint
yarn test       # Vitest + jsdom
```

1. `chrome://extensions` → turn on *Developer mode* → *Load unpacked* → pick `src/extension/dist`.
2. Extension *Details* → *Extension options*: set the API address (`http://localhost:<API_PORT>`),
   the default tone, *Save*, then *Test connection* → "Connected".
3. After every `yarn build`: click *reload* on the extension and reload the LinkedIn tab.

An API address other than `localhost`/`127.0.0.1` asks for the host permission when saved.

## How it is built

| File | Role |
|---|---|
| `manifest.json` | Manifest V3: content script on `https://www.linkedin.com/*`, module service worker, options page |
| `src/background.ts` | Service worker — the **only** place that calls the API (avoids CORS / local-network checks on the LinkedIn page) |
| `src/content/index.ts` | Debounced `MutationObserver`; adds one icon per post |
| `src/content/linkedinDom.ts` | **All LinkedIn selectors**, `findPosts`, `readPostText`, `openCommentBox`, `insertComment` |
| `src/content/panel.ts`, `panel.css` | Panel in a Shadow DOM (LinkedIn's CSS does not reach it) |
| `src/options/` | Options page |
| `src/shared/` | Settings (`chrome.storage.sync`), typed messages, tone list |

The content script is built separately (`vite.content.config.ts`) as a single IIFE because content
scripts cannot be ES modules.

## When LinkedIn changes its markup

LinkedIn's class names are obfuscated and change often, so they are never used. Only these hooks
are, all in `src/content/linkedinDom.ts`:

| Need | Selector |
|---|---|
| Post text | `[data-testid="expandable-text-box"]` (the first one in the post; the full text is there even while "…more" is shown) |
| "…more" button (excluded from the text) | `[data-testid="expandable-text-button"]` |
| Comment button / action bar | `button:has(svg#comment-outline-feed-compact)` and its parent |
| Post card | `[role="listitem"]` |
| Comment editor | `EDITOR_SELECTOR = '[contenteditable="true"], [role="textbox"]'`, inside the post card |

If the icon disappears or the box is not filled: open DevTools → *Console*, enable the *Verbose*
level and filter by `LinkedInUtils` — the content script logs what it found or not. Fix the selector
in `linkedinDom.ts`, update the synthetic fixtures in `tests/linkedinDom.test.ts`, rebuild and
reload.

## Tone list

`src/shared/tones.ts` is a **copy** of the tone list in `src/web/src/pages/Home/index.tsx`. Add or
change a tone in both places.
