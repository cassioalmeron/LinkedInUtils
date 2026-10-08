export interface GenerateCommentMessage {
  type: 'generate-comment'
  text: string
  tone: string
  observations: string
}

export interface CheckHealthMessage {
  type: 'check-health'
}

export interface OpenOptionsMessage {
  type: 'open-options'
}

export type ExtensionMessage = GenerateCommentMessage | CheckHealthMessage | OpenOptionsMessage

export type GenerateCommentResponse = { ok: true; comment: string } | { ok: false; error: string }

export type CheckHealthResponse = { ok: true } | { ok: false; error: string }

export type ResponseFor<T extends ExtensionMessage> = T extends GenerateCommentMessage
  ? GenerateCommentResponse
  : T extends CheckHealthMessage
    ? CheckHealthResponse
    : { ok: true }

export function sendMessage<T extends ExtensionMessage>(message: T): Promise<ResponseFor<T>> {
  return chrome.runtime.sendMessage(message)
}
