import { ApiError, type Api } from '@jobnator/shared'

export interface Prefs {
  serverUrl: string
  language: string
  pollIntervalMinutes: number
  autoOpen: boolean
  notify: boolean
  autostart: boolean
  connected: boolean
}

type IpcResult = { ok: true; data: unknown } | { ok: false; status: number; message: string; errors: Record<string, string[]> }

interface Bridge {
  call: (path: string, args: unknown[]) => Promise<IpcResult>
  getPrefs: () => Promise<Prefs>
  setPrefs: (patch: Partial<Prefs>) => Promise<void>
  connect: (url: string, token: string) => Promise<IpcResult>
  disconnect: () => Promise<void>
  openUrl: (url: string) => Promise<void>
  pollNow: () => Promise<void>
  onJobsChanged: (cb: (count: number) => void) => () => void
  onPoll: (cb: (r: { ok: boolean; at: string; error?: string }) => void) => () => void
  onOpenJob: (cb: (id: number) => void) => () => void
}

declare global {
  interface Window {
    jobnator: Bridge
  }
}

export const bridge = window.jobnator

export function unwrap<T>(r: IpcResult): T {
  if (r.ok) return r.data as T
  throw new ApiError(r.status, r.message, r.errors)
}

/** Same shape as the shared API client, but every call goes through the main process (no CORS, token stays in main). */
function proxy(path: string[]): unknown {
  return new Proxy(() => undefined, {
    get: (_t, key) => proxy([...path, String(key)]),
    apply: async (_t, _this, args: unknown[]) => unwrap(await bridge.call(path.join('.'), args)),
  })
}

export const api = proxy([]) as Api
