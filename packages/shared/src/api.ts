import type {
  Backup, Device, JobCounts, JobDetail, JobQuery, JobStatus, JobSummary, Page, Ping, Profile, ProfileInput,
  RegisterDeviceInput, Rule, RuleAction, RuleInput, RuleTarget, RuleTestResult, ScrapeRun, ScraperStatus, Settings, Stats,
} from './types'

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    message: string,
    public readonly errors: Record<string, string[]> = {},
  ) {
    super(message)
  }

  get isUnauthorized() {
    return this.status === 401
  }
}

export interface ApiConfig {
  baseUrl: string
  token: string
  timeoutMs?: number
}

/** Normalizes "my-app.herokuapp.com/" → "https://my-app.herokuapp.com". */
export function normalizeServerUrl(raw: string): string {
  let url = raw.trim().replace(/\/+$/, '')
  if (url && !/^https?:\/\//i.test(url)) url = `https://${url}`
  return url
}

/** Parses the pairing QR: jobnator://pair?url=<server>&token=<token>. */
export function parsePairingLink(text: string): { url: string; token: string } | null {
  const match = /^jobnator:\/\/pair\?(.+)$/i.exec(text.trim())
  if (!match) return null
  const params = new Map<string, string>()
  for (const pair of match[1].split('&')) {
    const [k, v = ''] = pair.split('=')
    params.set(decodeURIComponent(k), decodeURIComponent(v))
  }
  const url = params.get('url')
  const token = params.get('token')
  return url && token ? { url: normalizeServerUrl(url), token } : null
}

function toQuery(params: Record<string, string | number | undefined | null>): string {
  const parts = Object.entries(params)
    .filter(([, v]) => v !== undefined && v !== null && v !== '')
    .map(([k, v]) => `${encodeURIComponent(k)}=${encodeURIComponent(String(v))}`)
  return parts.length ? `?${parts.join('&')}` : ''
}

export type Api = ReturnType<typeof createApi>

export function createApi(config: ApiConfig) {
  const base = normalizeServerUrl(config.baseUrl)

  async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
    const controller = new AbortController()
    const timer = setTimeout(() => controller.abort(), config.timeoutMs ?? 15000)
    let res: Response
    try {
      res = await fetch(`${base}${path}`, {
        method,
        headers: {
          Authorization: `Bearer ${config.token}`,
          Accept: 'application/json',
          ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        },
        body: body !== undefined ? JSON.stringify(body) : undefined,
        signal: controller.signal,
      })
    } catch (e) {
      throw new ApiError(0, controller.signal.aborted ? 'Request timed out' : 'Network error')
    } finally {
      clearTimeout(timer)
    }

    if (res.status === 204) return undefined as T
    const text = await res.text()
    const data = text ? safeJson(text) : undefined
    if (!res.ok) {
      const problem = (data ?? {}) as { title?: string; detail?: string; errors?: Record<string, string[]> }
      throw new ApiError(res.status, problem.detail ?? problem.title ?? `HTTP ${res.status}`, problem.errors ?? {})
    }
    return data as T
  }

  const get = <T>(path: string) => request<T>('GET', path)
  const post = <T>(path: string, body?: unknown) => request<T>('POST', path, body ?? {})
  const put = <T>(path: string, body: unknown) => request<T>('PUT', path, body)
  const patch = <T>(path: string, body: unknown) => request<T>('PATCH', path, body)
  const del = <T>(path: string) => request<T>('DELETE', path)
  const v1 = '/api/v1'

  return {
    baseUrl: base,
    ping: () => get<Ping>(`${v1}/ping`),

    jobs: {
      list: (q: JobQuery = {}) =>
        get<Page<JobSummary>>(`${v1}/jobs${toQuery({
          status: q.status?.join(','), language: q.language?.join(','), workplace: q.workplace?.join(','),
          source: q.source?.join(','), profileId: q.profileId, q: q.q, sort: q.sort, cursor: q.cursor, limit: q.limit,
        })}`),
      counts: () => get<JobCounts>(`${v1}/jobs/counts`),
      get: (id: number) => get<JobDetail>(`${v1}/jobs/${id}`),
      update: (id: number, body: { status?: JobStatus; note?: string }) => patch<JobSummary>(`${v1}/jobs/${id}`, body),
      block: (id: number, body: { target: RuleTarget; value?: string; action?: RuleAction }) =>
        post<{ rule: Rule; hiddenCount: number }>(`${v1}/jobs/${id}/block`, body),
      /** Deletes new/seen/dismissed/hidden jobs (or the given statuses). Saved and applied are kept. */
      clear: (statuses?: JobStatus[]) => del<{ deleted: number }>(`${v1}/jobs${toQuery({ status: statuses?.join(',') })}`),
      /** Deletes every job, including saved and applied. */
      clearAll: () => del<{ deleted: number }>(`${v1}/jobs?all=true`),
    },

    profiles: {
      list: () => get<Profile[]>(`${v1}/profiles`),
      get: (id: number) => get<Profile>(`${v1}/profiles/${id}`),
      create: (body: ProfileInput) => post<Profile>(`${v1}/profiles`, body),
      update: (id: number, body: ProfileInput) => put<Profile>(`${v1}/profiles/${id}`, body),
      remove: (id: number) => del<void>(`${v1}/profiles/${id}`),
    },

    rules: {
      list: () => get<Rule[]>(`${v1}/rules`),
      create: (body: RuleInput) => post<Rule>(`${v1}/rules`, body),
      update: (id: number, body: RuleInput) => put<Rule>(`${v1}/rules/${id}`, body),
      remove: (id: number) => del<void>(`${v1}/rules/${id}`),
      test: (body: Pick<RuleInput, 'target' | 'matchType' | 'value'>) => post<RuleTestResult>(`${v1}/rules/test`, body),
    },

    scraper: {
      trigger: (profileId?: number) => post<{ queued: boolean; alreadyRunning: boolean }>(`${v1}/scrape-runs`, { profileId: profileId ?? null }),
      runs: (limit = 20) => get<ScrapeRun[]>(`${v1}/scrape-runs${toQuery({ limit })}`),
      status: () => get<ScraperStatus>(`${v1}/scrape-runs/current`),
    },

    settings: {
      get: () => get<Settings>(`${v1}/settings`),
      update: (body: Settings) => put<Settings>(`${v1}/settings`, body),
    },

    devices: {
      list: () => get<Device[]>(`${v1}/devices`),
      register: (body: RegisterDeviceInput) => post<Device>(`${v1}/devices`, body),
      update: (id: number, body: Partial<Pick<Device, 'name' | 'language' | 'notificationsEnabled'>>) => put<Device>(`${v1}/devices/${id}`, body),
      remove: (id: number) => del<void>(`${v1}/devices/${id}`),
      test: (id: number) => post<{ sent: boolean }>(`${v1}/devices/${id}/test`),
    },

    stats: () => get<Stats>(`${v1}/stats`),
    exportBackup: () => get<Backup>(`${v1}/export`),
    importBackup: (backup: Backup) => post<{ profiles: number; rulesAdded: number }>(`${v1}/import`, backup),
  }
}

function safeJson(text: string): unknown {
  try {
    return JSON.parse(text)
  } catch {
    return undefined
  }
}
