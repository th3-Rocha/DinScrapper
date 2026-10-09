import { ApiError, createApi, normalizeServerUrl, type Api } from '@jobnator/shared'
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { KEYS, storage } from './storage'

interface Session {
  url: string
  token: string
}

interface SessionContextValue {
  session: Session | null
  loading: boolean
  api: Api | null
  /** Validates the pair with GET /ping and saves it. Throws ApiError on failure. */
  connect: (url: string, token: string) => Promise<void>
  disconnect: () => Promise<void>
}

const SessionContext = createContext<SessionContextValue | null>(null)

export function SessionProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    Promise.all([storage.get(KEYS.serverUrl), storage.get(KEYS.token)]).then(([url, token]) => {
      if (url && token) setSession({ url, token })
      setLoading(false)
    })
  }, [])

  const connect = useCallback(async (rawUrl: string, token: string) => {
    const url = normalizeServerUrl(rawUrl)
    await createApi({ baseUrl: url, token: token.trim(), timeoutMs: 20000 }).ping()
    await storage.set(KEYS.serverUrl, url)
    await storage.set(KEYS.token, token.trim())
    setSession({ url, token: token.trim() })
  }, [])

  const disconnect = useCallback(async () => {
    await Promise.all([storage.remove(KEYS.serverUrl), storage.remove(KEYS.token), storage.remove(KEYS.deviceId)])
    setSession(null)
  }, [])

  const api = useMemo(() => (session ? createApi({ baseUrl: session.url, token: session.token }) : null), [session])

  return (
    <SessionContext.Provider value={{ session, loading, api, connect, disconnect }}>{children}</SessionContext.Provider>
  )
}

export function useSession() {
  const ctx = useContext(SessionContext)
  if (!ctx) throw new Error('useSession outside SessionProvider')
  return ctx
}

/** The API client; only use inside screens that require a session. */
export function useApi(): Api {
  const { api } = useSession()
  if (!api) throw new Error('No session')
  return api
}

export function errorMessage(e: unknown, t: (k: string) => string): string {
  if (e instanceof ApiError) {
    if (e.status === 0) return t('errors.network')
    if (e.isUnauthorized) return t('errors.unauthorized')
    const first = Object.values(e.errors)[0]?.[0]
    return first ?? e.message
  }
  return t('errors.generic')
}
