import { DEFAULT_TONE } from './tones'

export interface Settings {
  apiOrigin: string
  defaultTone: string
}

const DEFAULT_SETTINGS: Settings = { apiOrigin: '', defaultTone: DEFAULT_TONE }

export async function getSettings(): Promise<Settings> {
  const stored: Partial<Settings> = await chrome.storage.sync.get(['apiOrigin', 'defaultTone'])
  return {
    apiOrigin: stored.apiOrigin ?? DEFAULT_SETTINGS.apiOrigin,
    defaultTone: stored.defaultTone ?? DEFAULT_SETTINGS.defaultTone,
  }
}

export async function saveSettings(settings: Settings): Promise<void> {
  await chrome.storage.sync.set(settings)
}

export function normalizeOrigin(value: string): string {
  return new URL(value.trim()).origin
}

export function isLocalOrigin(origin: string): boolean {
  const { hostname } = new URL(origin)
  return hostname === 'localhost' || hostname === '127.0.0.1'
}
