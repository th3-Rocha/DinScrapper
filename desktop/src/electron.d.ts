// Type declarations for the Electron API exposed via preload
interface ElectronAPI {
  getApiUrl: () => Promise<string>
  setApiUrl: (url: string) => Promise<boolean>
  getPollInterval: () => Promise<number>
  setPollInterval: (minutes: number) => Promise<boolean>
  getSeenCount: () => Promise<number>
  clearSeenJobs: () => Promise<boolean>
  getAutostart: () => Promise<boolean>
  setAutostart: (enable: boolean) => Promise<void>
  getAutoOpenChrome: () => Promise<boolean>
  setAutoOpenChrome: (enable: boolean) => Promise<void>
  fetchJobs: () => Promise<Job[]>
  fetchSettings: () => Promise<BackendSettings | null>
  saveSettings: (settings: BackendSettings) => Promise<BackendSettings>
  deleteAllJobs: () => Promise<void>
  fetchScraperStatus: () => Promise<ScraperStatus | null>
  triggerScrape: () => Promise<boolean>
  openUrl: (url: string) => Promise<void>
  onJobsUpdated: (cb: (newCount: number) => void) => () => void
  onPollResult: (cb: (result: PollResult) => void) => () => void
  onScrapeStatus: (cb: (data: ScrapeStatusEvent) => void) => () => void
  minimize: () => void
  maximize: () => void
  close: () => void
}

interface Job {
  id: number
  title: string
  company: string
  location: string
  workplaceType: string
  link: string
  timePosted: string
  applicantCount: string
  isEasyApply: boolean
  description: string
  isEnglish: boolean
  postedAt?: string
  dateScraped?: string
}

interface BackendSettings {
  keywords: string
  location: string
  workplaceType: number
  scrapeIntervalMinutes: number
}

interface ScraperStatus {
  isScraping: boolean
  lastResult?: {
    status: string
    jobsNew: number
    errorMessage?: string
  }
}

interface PollResult {
  ok: boolean
  newCount: number
  total: number
}

interface ScrapeStatusEvent {
  isScraping: boolean
  result?: ScraperStatus['lastResult']
  error?: string
}

declare global {
  interface Window {
    electron: ElectronAPI
  }
}
