// Mirrors server/src/Jobnator.Api/Contracts/Dtos.cs. Enums are camelCase strings.

export type WorkplaceType = 'unknown' | 'onSite' | 'remote' | 'hybrid'
export type JobLanguage = 'unknown' | 'en' | 'pt' | 'it'
export type JobStatus = 'new' | 'seen' | 'saved' | 'applied' | 'dismissed' | 'hidden'
export type RuleTarget = 'company' | 'title' | 'description' | 'location'
export type RuleMatchType = 'contains' | 'wholeWord' | 'exact' | 'regex'
export type RuleAction = 'drop' | 'hide' | 'allow'
export type ScrapeRunStatus = 'running' | 'ok' | 'empty' | 'captcha' | 'authWall' | 'timeout' | 'error'
export type NotificationMode = 'perJob' | 'digest'
export type AppLanguage = 'en' | 'pt-BR' | 'it'
export type JobSource = 'linkedIn' | 'gupy' | 'himalayas' | 'jobrapido' | 'talent'
export type JobSort = 'scraped' | 'posted' | 'applicants' | 'score'

export const WORKPLACE_TYPES: WorkplaceType[] = ['remote', 'hybrid', 'onSite']
export const JOB_LANGUAGES: JobLanguage[] = ['pt', 'en', 'it']
export const JOB_STATUSES: JobStatus[] = ['new', 'seen', 'saved', 'applied', 'dismissed', 'hidden']
export const RULE_TARGETS: RuleTarget[] = ['company', 'title', 'description', 'location']
export const RULE_MATCH_TYPES: RuleMatchType[] = ['contains', 'wholeWord', 'exact', 'regex']
export const RULE_ACTIONS: RuleAction[] = ['drop', 'hide', 'allow']
export const APP_LANGUAGES: AppLanguage[] = ['en', 'pt-BR', 'it']
export const JOB_SOURCES: JobSource[] = ['linkedIn', 'gupy', 'talent', 'himalayas', 'jobrapido']

export interface Page<T> {
  items: T[]
  nextCursor: string | null
}

export interface JobSummary {
  id: number
  source: JobSource
  externalId: string
  profileId: number | null
  title: string
  company: string
  location: string
  workplaceType: WorkplaceType
  employmentType: string
  language: JobLanguage
  isEasyApply: boolean
  applicantCount: number | null
  applicantCountRaw: string
  postedAt: string | null
  url: string
  matchScore: number
  scrapedAt: string
  status: JobStatus
  statusChangedAt: string
  note: string | null
  duplicateOfJobId: number | null
  hiddenByRuleId: number | null
  snippet: string
}

export interface JobDetail {
  job: JobSummary
  description: string
}

export interface JobCounts {
  new: number
  seen: number
  saved: number
  applied: number
  dismissed: number
  hidden: number
}

export interface JobQuery {
  status?: JobStatus[]
  language?: JobLanguage[]
  workplace?: WorkplaceType[]
  source?: JobSource[]
  profileId?: number
  q?: string
  sort?: JobSort
  cursor?: string | null
  limit?: number
}

export interface Profile {
  id: number
  name: string
  keywords: string
  location: string
  workplaceTypes: WorkplaceType[]
  sources: JobSource[]
  titleMustContain: string[]
  acceptedLanguages: JobLanguage[]
  maxApplicants: number | null
  maxPages: number
  intervalMinutes: number
  enabled: boolean
  createdAt: string
}

export type ProfileInput = Omit<Profile, 'id' | 'createdAt'>

export interface Rule {
  id: number
  profileId: number | null
  target: RuleTarget
  matchType: RuleMatchType
  value: string
  action: RuleAction
  enabled: boolean
  hitCount: number
  lastHitAt: string | null
  createdAt: string
}

export type RuleInput = Pick<Rule, 'target' | 'matchType' | 'value' | 'action' | 'profileId' | 'enabled'>

export interface RuleTestResult {
  checked: number
  matches: number
  examples: string[]
}

export interface ScrapeRun {
  id: number
  profileId: number | null
  profileName: string | null
  source: JobSource
  startedAt: string
  finishedAt: string | null
  status: ScrapeRunStatus
  cardsFound: number
  new: number
  skipped: number
  parseErrors: number
  filteredByReason: Record<string, number>
  errorMessage: string | null
}

export interface ScraperStatus {
  isRunning: boolean
  profileId: number | null
  lastRun: ScrapeRun | null
  isPaused: boolean
  nextRunAt: string | null
}

export interface Settings {
  language: AppLanguage
  scraperPaused: boolean
  retentionDays: number
  notificationMode: NotificationMode
  notifyLanguages: JobLanguage[]
  notifyWorkplaceTypes: WorkplaceType[]
  notifySources: JobSource[]
  notifyMinMatchScore: number
  notifyMaxApplicants: number | null
  notifyEasyApplyOnly: boolean
  timeZone: string
  quietHoursStart: string | null
  quietHoursEnd: string | null
  highlightKeywords: string[]
  healthAlertThreshold: number
}

export interface Device {
  id: number
  name: string
  platform: string
  language: AppLanguage
  notificationsEnabled: boolean
  createdAt: string
  lastSeenAt: string
}

export interface RegisterDeviceInput {
  pushToken: string
  name?: string
  platform?: string
  language?: AppLanguage
  notificationsEnabled?: boolean
}

export interface Stats {
  jobsPerDay: { date: string; count: number }[]
  topCompanies: { company: string; count: number }[]
  filterReasons: Record<string, number>
  statusCounts: JobCounts
  runsLast24h: number
  newLast24h: number
  lastRun: ScrapeRun | null
}

export interface Backup {
  version: 1
  settings: Settings
  profiles: ProfileInput[]
  rules: (Omit<RuleInput, 'profileId'> & { profileName: string | null })[]
}

export interface Ping {
  ok: boolean
  serverTime: string
  version: string
}
