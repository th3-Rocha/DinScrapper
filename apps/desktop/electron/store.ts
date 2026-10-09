import { app } from 'electron'
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

/** Local desktop preferences (the server keeps everything else). */
export interface DesktopPrefs {
  serverUrl: string
  token: string
  language: string
  pollIntervalMinutes: number
  autoOpen: boolean
  notify: boolean
  /** Ids of jobs already notified, so restarts don't re-notify. */
  notifiedIds: number[]
  windowBounds: { width: number; height: number; x?: number; y?: number }
}

const DEFAULTS: DesktopPrefs = {
  serverUrl: '',
  token: '',
  language: '',
  pollIntervalMinutes: 5,
  autoOpen: false,
  notify: true,
  notifiedIds: [],
  windowBounds: { width: 1200, height: 780 },
}

const file = () => {
  const dir = app.getPath('userData')
  if (!existsSync(dir)) mkdirSync(dir, { recursive: true })
  return join(dir, 'prefs.json')
}

let cache: DesktopPrefs | null = null

export function getPrefs(): DesktopPrefs {
  if (cache) return cache
  try {
    cache = { ...DEFAULTS, ...JSON.parse(readFileSync(file(), 'utf-8')) }
  } catch {
    cache = { ...DEFAULTS }
  }
  return cache!
}

export function setPrefs(patch: Partial<DesktopPrefs>): DesktopPrefs {
  cache = { ...getPrefs(), ...patch }
  writeFileSync(file(), JSON.stringify(cache, null, 2))
  return cache
}
