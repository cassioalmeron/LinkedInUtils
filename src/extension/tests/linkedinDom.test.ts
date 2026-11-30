import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  findPosts,
  getActionBar,
  insertComment,
  openCommentBox,
  POST_MARKER_ATTRIBUTE,
  readPostText,
} from '@/content/linkedinDom'

const ICON = '<svg id="comment-outline-feed-compact"></svg>'

function postHtml(textHtml: string, extra = ''): string {
  return `
    <div role="listitem" componentkey="update-card-1">
      <div class="body"><span data-testid="expandable-text-box">${textHtml}</span></div>
      <div class="bar"><button>Like</button><button>${ICON} Comment</button></div>
      ${extra}
    </div>`
}

beforeEach(() => {
  document.body.innerHTML = ''
})

describe('readPostText', () => {
  it('turns <br> into line breaks and drops the "more" button', () => {
    document.body.innerHTML = postHtml(
      'First line<br>Second line<br><br>Third line<button data-testid="expandable-text-button">…more</button>',
    )
    const [post] = findPosts(document.body)
    expect(readPostText(post)).toBe('First line\nSecond line\n\nThird line')
  })

  it('reads only the post text when comments follow it', () => {
    const comments =
      '<div><span data-testid="expandable-text-box">A comment</span><button>' + ICON + '</button></div>'
    document.body.innerHTML = postHtml('The post', comments)
    const [post] = findPosts(document.body)
    expect(readPostText(post)).toBe('The post')
  })

  it('returns an empty string when there is no text box', () => {
    document.body.innerHTML = '<div></div>'
    expect(readPostText(document.body.firstElementChild!)).toBe('')
  })
})

describe('findPosts', () => {
  it('finds each post once and ignores marked posts', () => {
    document.body.innerHTML = postHtml('One') + postHtml('Two')
    const posts = findPosts(document.body)
    expect(posts).toHaveLength(2)

    posts[0].setAttribute(POST_MARKER_ATTRIBUTE, '')
    expect(findPosts(document.body)).toEqual([posts[1]])
  })

  it('does not treat comments under a post as posts', () => {
    const comment =
      '<div class="comment"><span data-testid="expandable-text-box">A comment</span><div>' +
      `<button>${ICON}</button></div></div>`
    document.body.innerHTML = postHtml('The post', comment)
    expect(findPosts(document.body)).toHaveLength(1)
  })
})

describe('getActionBar', () => {
  it('returns the parent of the comment button', () => {
    document.body.innerHTML = postHtml('Text')
    const [post] = findPosts(document.body)
    expect(getActionBar(post)).toBe(post.querySelector('.bar'))
  })
})

describe('openCommentBox', () => {
  const EDITOR = '<div contenteditable="true" class="editor"></div>'

  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  function setup(editorHtml = ''): Element {
    document.body.innerHTML = postHtml('Text', editorHtml)
    return findPosts(document.body)[0]
  }

  it('returns an editor that is already open without clicking', async () => {
    const post = setup(EDITOR)
    const clicked = vi.fn()
    post.querySelector('button:has(svg#comment-outline-feed-compact)')!.addEventListener('click', clicked)

    const editor = await openCommentBox(post)

    expect(editor).toBe(post.querySelector('.editor'))
    expect(clicked).not.toHaveBeenCalled()
  })

  it('clicks the comment button and finds an editor that appears afterwards', async () => {
    const post = setup()
    post.querySelector('button:has(svg#comment-outline-feed-compact)')!.addEventListener('click', () => {
      setTimeout(() => post.insertAdjacentHTML('beforeend', EDITOR), 250)
    })

    const pending = openCommentBox(post, 1000, 100)
    await vi.advanceTimersByTimeAsync(1000)

    expect(await pending).toBe(post.querySelector('.editor'))
  })

  it('returns null when no editor appears before the timeout', async () => {
    const post = setup()

    const pending = openCommentBox(post, 500, 100)
    await vi.advanceTimersByTimeAsync(600)

    expect(await pending).toBeNull()
  })

  it('does not match editors outside the post card', async () => {
    const post = setup()
    document.body.insertAdjacentHTML('beforeend', EDITOR)

    const pending = openCommentBox(post, 300, 100)
    await vi.advanceTimersByTimeAsync(400)

    expect(await pending).toBeNull()
  })
})

describe('insertComment', () => {
  it('returns false when neither insertText nor paste fills the editor', () => {
    document.body.innerHTML = '<div contenteditable="true" id="e"></div>'
    const editor = document.getElementById('e')!
    document.execCommand = vi.fn(() => false)

    expect(insertComment(editor, 'Hello')).toBe(false)
  })

  it('returns true when insertText fills the editor', () => {
    document.body.innerHTML = '<div contenteditable="true" id="e"></div>'
    const editor = document.getElementById('e')!
    document.execCommand = vi.fn((_command: string, _ui?: boolean, value?: string) => {
      editor.textContent = value ?? ''
      return true
    })

    expect(insertComment(editor, 'Hello  world')).toBe(true)
    expect(document.execCommand).toHaveBeenCalledWith('insertText', false, 'Hello  world')
  })
})
