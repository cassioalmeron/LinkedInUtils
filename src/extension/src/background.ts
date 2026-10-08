import type {
  CheckHealthResponse,
  ExtensionMessage,
  GenerateCommentMessage,
  GenerateCommentResponse,
} from '@/shared/messages'
import { getSettings } from '@/shared/settings'

interface CommentResult {
  comment?: string
  detail?: string
}

const NOT_CONFIGURED = 'API origin is not configured. Open the extension options.'

async function readJson(response: Response): Promise<CommentResult | null> {
  try {
    return (await response.json()) as CommentResult
  } catch {
    return null
  }
}

async function generateComment(message: GenerateCommentMessage): Promise<GenerateCommentResponse> {
  const { apiOrigin } = await getSettings()
  if (!apiOrigin) return { ok: false, error: NOT_CONFIGURED }

  try {
    const response = await fetch(`${apiOrigin}/api/comments`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        text: message.text,
        tone: message.tone,
        observations: message.observations,
      }),
    })
    const body = await readJson(response)
    if (response.ok && body?.comment) return { ok: true, comment: body.comment }
    return { ok: false, error: body?.detail ?? `Request failed (${response.status})` }
  } catch {
    return { ok: false, error: `API not reachable at ${apiOrigin}` }
  }
}

async function checkHealth(): Promise<CheckHealthResponse> {
  const { apiOrigin } = await getSettings()
  if (!apiOrigin) return { ok: false, error: NOT_CONFIGURED }

  try {
    const response = await fetch(`${apiOrigin}/api/health`)
    return response.ok ? { ok: true } : { ok: false, error: `Health check failed (${response.status})` }
  } catch {
    return { ok: false, error: `API not reachable at ${apiOrigin}` }
  }
}

chrome.runtime.onMessage.addListener((message: ExtensionMessage, _sender, sendResponse) => {
  if (message.type === 'open-options') {
    void chrome.runtime.openOptionsPage()
    sendResponse({ ok: true })
    return false
  }
  const handler = message.type === 'generate-comment' ? generateComment(message) : checkHealth()
  void handler.then(sendResponse)
  return true
})
