import { sendMessage } from '@/shared/messages'
import { getSettings, isLocalOrigin, normalizeOrigin, saveSettings } from '@/shared/settings'
import { TONES } from '@/shared/tones'

const form = document.querySelector<HTMLFormElement>('#options-form')!
const originInput = document.querySelector<HTMLInputElement>('#api-origin')!
const toneSelect = document.querySelector<HTMLSelectElement>('#default-tone')!
const testButton = document.querySelector<HTMLButtonElement>('#test-connection')!
const statusElement = document.querySelector<HTMLParagraphElement>('#status')!

function showStatus(message: string, isError = false) {
  statusElement.textContent = message
  statusElement.classList.toggle('options-status-error', isError)
}

function parseOrigin(): string | null {
  try {
    return normalizeOrigin(originInput.value)
  } catch {
    return null
  }
}

async function load() {
  for (const tone of TONES) toneSelect.add(new Option(tone, tone))
  const settings = await getSettings()
  originInput.value = settings.apiOrigin
  toneSelect.value = settings.defaultTone
}

async function save(): Promise<boolean> {
  const apiOrigin = parseOrigin()
  if (!apiOrigin) {
    showStatus('Enter a valid URL, for example http://localhost:5000.', true)
    return false
  }

  if (!isLocalOrigin(apiOrigin)) {
    const granted = await chrome.permissions.request({ origins: [`${apiOrigin}/*`] })
    if (!granted) {
      showStatus(`Permission to access ${apiOrigin} was not granted.`, true)
      return false
    }
  }

  await saveSettings({ apiOrigin, defaultTone: toneSelect.value })
  originInput.value = apiOrigin
  showStatus('Saved.')
  return true
}

async function testConnection() {
  if (!(await save())) return
  testButton.disabled = true
  showStatus('Testing...')
  try {
    const response = await sendMessage({ type: 'check-health' })
    if (response.ok) showStatus('Connected')
    else showStatus(response.error, true)
  } finally {
    testButton.disabled = false
  }
}

form.addEventListener('submit', (event) => {
  event.preventDefault()
  void save()
})
testButton.addEventListener('click', () => void testConnection())
void load()
