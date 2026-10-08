import { findPosts, getActionBar, POST_MARKER_ATTRIBUTE } from './linkedinDom'
import { createGenerateButton } from './panel'

const DEBOUNCE_MS = 300

function injectButtons() {
  for (const post of findPosts(document.body)) {
    const actionBar = getActionBar(post)
    if (!actionBar) continue
    post.setAttribute(POST_MARKER_ATTRIBUTE, '')
    actionBar.append(createGenerateButton(post))
  }
}

let timer: number | undefined
new MutationObserver(() => {
  window.clearTimeout(timer)
  timer = window.setTimeout(injectButtons, DEBOUNCE_MS)
}).observe(document.body, { childList: true, subtree: true })

injectButtons()
