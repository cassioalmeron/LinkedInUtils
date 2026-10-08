import { sendMessage } from '@/shared/messages'
import { getSettings } from '@/shared/settings'
import { TONES } from '@/shared/tones'
import styles from './panel.css?inline'
import { insertComment, openCommentBox, readPostText } from './linkedinDom'

function createElement<K extends keyof HTMLElementTagNameMap>(
  tag: K,
  className?: string,
  text?: string,
): HTMLElementTagNameMap[K] {
  const element = document.createElement(tag)
  if (className) element.className = className
  if (text) element.textContent = text
  return element
}

function createHost(className?: string): { host: HTMLElement; root: ShadowRoot } {
  const host = createElement('div', className)
  const root = host.attachShadow({ mode: 'open' })
  root.append(createElement('style', undefined, styles))
  return { host, root }
}

function createField(label: string, control: HTMLElement, id: string): HTMLElement {
  const field = createElement('div', 'lu-field')
  const labelElement = createElement('label', undefined, label)
  labelElement.htmlFor = id
  control.id = id
  field.append(labelElement, control)
  return field
}

function createButton(className: string, text: string): HTMLButtonElement {
  const button = createElement('button', className, text)
  button.type = 'button'
  return button
}

const SVG_NAMESPACE = 'http://www.w3.org/2000/svg'
const SPARKLE_PATH = 'M12 2l2.4 6.6L21 11l-6.6 2.4L12 20l-2.4-6.6L3 11l6.6-2.4L12 2zm7 12l1 2.5 2.5 1-2.5 1-1 2.5-1-2.5-2.5-1 2.5-1 1-2.5z'

function createSparkleIcon(): SVGSVGElement {
  const svg = document.createElementNS(SVG_NAMESPACE, 'svg')
  svg.setAttribute('viewBox', '0 0 24 24')
  svg.setAttribute('width', '18')
  svg.setAttribute('height', '18')
  svg.setAttribute('fill', 'currentColor')
  svg.setAttribute('aria-hidden', 'true')
  const path = document.createElementNS(SVG_NAMESPACE, 'path')
  path.setAttribute('d', SPARKLE_PATH)
  svg.append(path)
  return svg
}

export function createGenerateButton(post: Element): HTMLElement {
  const { host: buttonHost, root: buttonRoot } = createHost('lu-host-button')
  const button = createButton('lu-button lu-icon-button', '')
  button.setAttribute('aria-label', 'Generate comment')
  button.title = 'Generate comment'
  button.setAttribute('aria-expanded', 'false')
  button.append(createSparkleIcon())
  buttonRoot.append(button)

  let panel: ReturnType<typeof createPanel> | null = null
  button.addEventListener('click', () => {
    if (!panel) {
      panel = createPanel(post)
      buttonHost.parentElement?.after(panel.host)
    }
    button.setAttribute('aria-expanded', String(panel.toggle()))
  })
  return buttonHost
}

function createPanel(post: Element) {
  const { host, root } = createHost()
  const panel = createElement('section', 'lu-panel')
  panel.setAttribute('aria-label', 'Generate comment')
  panel.hidden = true

  const toneSelect = createElement('select')
  for (const tone of TONES) toneSelect.add(new Option(tone, tone))
  const observations = createElement('textarea')
  observations.rows = 2

  const generateButton = createButton('lu-button lu-button-primary', 'Generate')
  const copyButton = createButton('lu-button', 'Copy')
  const regenerateButton = createButton('lu-button', 'Regenerate')
  const optionsButton = createButton('lu-button', 'Open options')

  const status = createElement('p', 'lu-status')
  status.setAttribute('role', 'status')
  status.setAttribute('aria-live', 'polite')
  const result = createElement('p', 'lu-result')

  const actions = createElement('div', 'lu-actions')
  actions.append(generateButton, copyButton, regenerateButton, optionsButton)
  panel.append(
    createField('Tone', toneSelect, 'lu-tone'),
    createField('Observations', observations, 'lu-observations'),
    actions,
    status,
    result,
  )
  root.append(panel)

  const showStatus = (message: string, isError = false) => {
    status.textContent = message
    status.classList.toggle('lu-status-error', isError)
  }

  const setResult = (comment: string, showComment: boolean) => {
    result.textContent = showComment ? comment : ''
    result.hidden = !showComment
    copyButton.hidden = !showComment
    regenerateButton.hidden = !comment
  }
  setResult('', false)
  optionsButton.hidden = true

  async function fillCommentBox(comment: string) {
    showStatus('Filling the comment box...')
    const editor = await openCommentBox(post)
    if (editor && insertComment(editor, comment)) {
      setResult(comment, false)
      showStatus('Comment inserted. Review it and click Post.')
    } else {
      setResult(comment, true)
      showStatus('Could not fill the comment box. Copy the comment instead.', true)
    }
  }

  async function generate() {
    optionsButton.hidden = true
    const text = readPostText(post)
    if (!text) {
      setResult('', false)
      showStatus('Could not read the text of this post.', true)
      return
    }

    const settings = await getSettings()
    if (!settings.apiOrigin) {
      setResult('', false)
      showStatus('The API origin is not configured.', true)
      optionsButton.hidden = false
      return
    }

    generateButton.disabled = true
    regenerateButton.disabled = true
    showStatus('Generating...')
    try {
      const response = await sendMessage({
        type: 'generate-comment',
        text,
        tone: toneSelect.value,
        observations: observations.value,
      })
      if (response.ok) {
        await fillCommentBox(response.comment)
      } else {
        setResult('', false)
        showStatus(response.error, true)
      }
    } catch {
      setResult('', false)
      showStatus('The extension could not reach its background service. Reload the page.', true)
    } finally {
      generateButton.disabled = false
      regenerateButton.disabled = false
    }
  }

  generateButton.addEventListener('click', () => void generate())
  regenerateButton.addEventListener('click', () => void generate())
  optionsButton.addEventListener('click', () => void sendMessage({ type: 'open-options' }))
  copyButton.addEventListener('click', () => {
    navigator.clipboard.writeText(result.textContent ?? '').then(
      () => showStatus('Copied.'),
      () => showStatus('Could not copy to the clipboard.', true),
    )
  })

  let toneLoaded = false
  return {
    host,
    toggle(): boolean {
      panel.hidden = !panel.hidden
      if (!panel.hidden && !toneLoaded) {
        toneLoaded = true
        void getSettings().then((settings) => {
          toneSelect.value = settings.defaultTone
        })
      }
      return !panel.hidden
    },
  }
}
