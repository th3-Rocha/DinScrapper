import { contextBridge, ipcRenderer } from 'electron'

// Expose a safe API to the renderer process
contextBridge.exposeInMainWorld('electron', {
  // Config
  getApiUrl: () => ipcRenderer.invoke('get-api-url'),
  setApiUrl: (url: string) => ipcRenderer.invoke('set-api-url', url),
  getPollInterval: () => ipcRenderer.invoke('get-poll-interval'),
  setPollInterval: (minutes: number) => ipcRenderer.invoke('set-poll-interval', minutes),
  getSeenCount: () => ipcRenderer.invoke('get-seen-count'),
  clearSeenJobs: () => ipcRenderer.invoke('clear-seen-jobs'),
  getAutostart: () => ipcRenderer.invoke('get-autostart'),
  setAutostart: (enable: boolean) => ipcRenderer.invoke('set-autostart', enable),
  getAutoOpenChrome: () => ipcRenderer.invoke('get-auto-open-chrome'),
  setAutoOpenChrome: (enable: boolean) => ipcRenderer.invoke('set-auto-open-chrome', enable),

  // Data fetching
  fetchJobs: () => ipcRenderer.invoke('fetch-jobs'),
  fetchSettings: () => ipcRenderer.invoke('fetch-settings'),
  saveSettings: (settings: unknown) => ipcRenderer.invoke('save-settings', settings),
  deleteAllJobs: () => ipcRenderer.invoke('delete-all-jobs'),
  fetchScraperStatus: () => ipcRenderer.invoke('fetch-scraper-status'),
  triggerScrape: () => ipcRenderer.invoke('trigger-scrape'),
  openUrl: (url: string) => ipcRenderer.invoke('open-url', url),

  // Events from main → renderer
  onJobsUpdated: (cb: (newCount: number) => void) => {
    ipcRenderer.on('jobs-updated', (_e, newCount) => cb(newCount))
    return () => ipcRenderer.removeAllListeners('jobs-updated')
  },
  onPollResult: (cb: (result: { ok: boolean; newCount: number; total: number }) => void) => {
    ipcRenderer.on('poll-result', (_e, result) => cb(result))
    return () => ipcRenderer.removeAllListeners('poll-result')
  },
  onScrapeStatus: (
    cb: (data: { isScraping: boolean; result?: unknown; error?: string }) => void
  ) => {
    ipcRenderer.on('scrape-status', (_e, data) => cb(data))
    return () => ipcRenderer.removeAllListeners('scrape-status')
  },

  // Window controls
  minimize: () => ipcRenderer.send('window-minimize'),
  maximize: () => ipcRenderer.send('window-maximize'),
  close: () => ipcRenderer.send('window-close'),
})
