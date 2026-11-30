const COMMENT_BUTTON = 'button:has(svg#comment-outline-feed-compact)'
const TEXT_BOX = '[data-testid="expandable-text-box"]'
// Best guess; adjust against the real page (see the "[LinkedInUtils]" debug logs).
export const EDITOR_SELECTOR = '[contenteditable="true"], [role="textbox"]'
const POST_CARD = '[role="listitem"]'
const LOG_PREFIX = '[LinkedInUtils]'
const TEXT_MORE_BUTTON = '[data-testid="expandable-text-button"]'

export const POST_MARKER_ATTRIBUTE = 'data-linkedinutils'

function findPostRoot(commentButton: Element): Element | null {
  let current = commentButton.parentElement
  while (current && !current.querySelector(TEXT_BOX)) current = current.parentElement
  return current
}

export function findPosts(root: ParentNode): Element[] {
  const candidates = new Set<Element>()
  for (const button of root.querySelectorAll(COMMENT_BUTTON)) {
    const post = findPostRoot(button)
    if (post) candidates.add(post)
  }
  const outermost = [...candidates].filter(
    (post) => ![...candidates].some((other) => other !== post && other.contains(post)),
  )
  return outermost.filter((post) => !post.hasAttribute(POST_MARKER_ATTRIBUTE))
}

export function getActionBar(post: Element): Element | null {
  return post.querySelector(COMMENT_BUTTON)?.parentElement ?? null
}

export function readPostText(post: Element): string {
  const textBox = post.querySelector(TEXT_BOX)
  if (!textBox) return ''
  const clone = textBox.cloneNode(true) as Element
  clone.querySelectorAll(TEXT_MORE_BUTTON).forEach((element) => element.remove())
  clone.querySelectorAll('br').forEach((lineBreak) => lineBreak.replaceWith('\n'))
  return (clone.textContent ?? '').trim()
}

function findEditor(post: Element): HTMLElement | null {
  const card = post.closest(POST_CARD) ?? post
  return card.querySelector<HTMLElement>(EDITOR_SELECTOR)
}

const wait = (ms: number) => new Promise<void>((resolve) => setTimeout(resolve, ms))

export async function openCommentBox(post: Element, timeoutMs = 3000, intervalMs = 100): Promise<HTMLElement | null> {
  let editor = findEditor(post)
  if (editor) {
    console.debug(LOG_PREFIX, 'comment editor already open', editor)
    return editor
  }

  const commentButton = post.querySelector<HTMLElement>(COMMENT_BUTTON)
  if (!commentButton) {
    console.debug(LOG_PREFIX, 'comment button not found in the post')
    return null
  }
  commentButton.click()

  for (let waited = 0; waited < timeoutMs; waited += intervalMs) {
    await wait(intervalMs)
    editor = findEditor(post)
    if (editor) {
      console.debug(LOG_PREFIX, 'comment editor found after click', editor)
      return editor
    }
  }
  console.debug(LOG_PREFIX, `comment editor not found with "${EDITOR_SELECTOR}" in`, post.closest(POST_CARD) ?? post)
  return null
}

const normalize = (value: string) => value.replace(/\s+/g, ' ').trim()

function containsComment(editor: HTMLElement, text: string): boolean {
  return normalize(editor.textContent ?? '').includes(normalize(text))
}

function selectContents(editor: HTMLElement) {
  editor.focus()
  const range = document.createRange()
  range.selectNodeContents(editor)
  const selection = window.getSelection()
  selection?.removeAllRanges()
  selection?.addRange(range)
}

function tryInsertText(editor: HTMLElement, text: string): boolean {
  selectContents(editor)
  try {
    return typeof document.execCommand === 'function' && document.execCommand('insertText', false, text)
  } catch {
    return false
  }
}

function tryPaste(editor: HTMLElement, text: string): boolean {
  if (typeof DataTransfer === 'undefined' || typeof ClipboardEvent === 'undefined') return false
  selectContents(editor)
  const clipboardData = new DataTransfer()
  clipboardData.setData('text/plain', text)
  editor.dispatchEvent(new ClipboardEvent('paste', { clipboardData, bubbles: true, cancelable: true }))
  return true
}

export function insertComment(editor: HTMLElement, text: string): boolean {
  tryInsertText(editor, text)
  if (containsComment(editor, text)) return true

  console.debug(LOG_PREFIX, 'insertText did not fill the editor, trying paste')
  tryPaste(editor, text)
  const filled = containsComment(editor, text)
  if (!filled) console.debug(LOG_PREFIX, 'could not fill the editor', editor)
  return filled
}
