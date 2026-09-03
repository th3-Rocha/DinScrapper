import {
  app,
  BrowserWindow,
  Tray,
  Menu,
  nativeImage,
  ipcMain,
  Notification,
  shell,
  nativeTheme,
} from 'electron'
import { join } from 'path'
import { existsSync, readFileSync, writeFileSync, mkdirSync } from 'fs'

nativeTheme.themeSource = 'dark'

// ─── Simple JSON store (no ESM deps) ────────────────────────────────────────
interface StoreData {
  apiUrl: string
  seenJobIds: number[]
  pollIntervalMinutes: number
  autoOpenChrome: boolean
  windowBounds: { width: number; height: number; x?: number; y?: number }
}

const DEFAULTS: StoreData = {
  apiUrl: '',
  seenJobIds: [],
  pollIntervalMinutes: 5,
  autoOpenChrome: false,
  windowBounds: { width: 1200, height: 760 },
}

function getStorePath(): string {
  const dir = app.getPath('userData')
  if (!existsSync(dir)) mkdirSync(dir, { recursive: true })
  return join(dir, 'store.json')
}

function readStore(): StoreData {
  try {
    const raw = readFileSync(getStorePath(), 'utf-8')
    return { ...DEFAULTS, ...JSON.parse(raw) }
  } catch {
    return { ...DEFAULTS }
  }
}

function writeStore(data: Partial<StoreData>): void {
  const current = readStore()
  writeFileSync(getStorePath(), JSON.stringify({ ...current, ...data }, null, 2))
}

function get<K extends keyof StoreData>(key: K): StoreData[K] {
  return readStore()[key]
}

function set<K extends keyof StoreData>(key: K, value: StoreData[K]): void {
  writeStore({ [key]: value })
}

// ─── State ───────────────────────────────────────────────────────────────────
let mainWindow: BrowserWindow | null = null
let tray: Tray | null = null
let pollTimer: ReturnType<typeof setInterval> | null = null
let isScraping = false

// ─── Window ──────────────────────────────────────────────────────────────────
function createWindow(): void {
  const bounds = get('windowBounds')

  mainWindow = new BrowserWindow({
    width: bounds.width,
    height: bounds.height,
    x: bounds.x,
    y: bounds.y,
    minWidth: 860,
    minHeight: 600,
    show: false,
    frame: false,
    backgroundColor: '#000000',
    icon: join(__dirname, '../../assets/icon.png'),
    webPreferences: {
      preload: join(__dirname, '../preload/preload.js'),
      sandbox: false,
      contextIsolation: true,
      nodeIntegration: false,
    },
  })


  mainWindow.webContents.on('did-fail-load', (_e, code, desc) => {
    console.error('[renderer] did-fail-load:', code, desc)
  })

  mainWindow.on('close', (e) => {
    e.preventDefault()
    mainWindow?.hide()
    if (process.platform === 'darwin') app.dock?.hide()
  })

  mainWindow.on('resized', saveBounds)
  mainWindow.on('moved', saveBounds)

  if (process.env.ELECTRON_RENDERER_URL) {
    console.log('[main] loading renderer from:', process.env.ELECTRON_RENDERER_URL)
    mainWindow.loadURL(process.env.ELECTRON_RENDERER_URL)
  } else {
    mainWindow.loadFile(join(__dirname, '../renderer/index.html'))
  }
}

function saveBounds(): void {
  if (!mainWindow) return
  const b = mainWindow.getBounds()
  set('windowBounds', { width: b.width, height: b.height, x: b.x, y: b.y })
}

// ─── Tray ────────────────────────────────────────────────────────────────────
function createTray(): void {
  const iconPath = join(__dirname, '../../assets/tray-icon.png')
  let img = nativeImage.createFromPath(iconPath)
  if (!img.isEmpty()) img = img.resize({ width: 16, height: 16 })
  tray = new Tray(img)
  tray.setToolTip('Jobnator')
  updateTrayMenu()
  tray.on('click', () => {
    if (mainWindow?.isVisible()) { mainWindow.hide() }
    else { mainWindow?.show(); mainWindow?.focus() }
  })
}

function updateTrayMenu(): void {
  if (!tray) return
  const apiUrl = get('apiUrl')
  const interval = get('pollIntervalMinutes')
  tray.setContextMenu(Menu.buildFromTemplate([
    { label: '🔍 Jobnator', enabled: false },
    { type: 'separator' },
    { label: apiUrl ? `✅ ${apiUrl.slice(7, 30)}…` : '⚠️  Not configured', enabled: false },
    { label: `⏱ Poll every ${interval}min`, enabled: false },
    { type: 'separator' },
    { label: 'Show Window', click: () => { mainWindow?.show(); mainWindow?.focus() } },
    { label: '🚀 Scrape Now', enabled: !!apiUrl, click: triggerScrape },
    { type: 'separator' },
    { label: 'Quit', click: () => { mainWindow?.destroy(); app.quit() } },
  ]))
}

// ─── Polling ─────────────────────────────────────────────────────────────────
async function pollJobs(): Promise<void> {
  const apiUrl = get('apiUrl')
  if (!apiUrl) return
  try {
    const res = await fetch(`${apiUrl}/api/jobs`, { signal: AbortSignal.timeout(10000) })
    if (!res.ok) return
    const jobs: Array<{ id: number; title: string; company: string; isEasyApply: boolean; isEnglish: boolean; isUndefined: boolean; link: string }> = await res.json()
    const seenSet = new Set(get('seenJobIds'))
    const fresh = jobs.filter((j) => !seenSet.has(j.id))
    if (fresh.length > 0) {
      const allIds = [...seenSet, ...fresh.map((j) => j.id)]
      set('seenJobIds', allIds.slice(-500))
      
      const localFresh = fresh.filter((j) => !j.isEnglish && !j.isUndefined)
      if (localFresh.length > 0) {
        notifyNewJobs(localFresh)
        
        // Auto-open in Google Chrome only if enabled
        if (get('autoOpenChrome')) {
          const { exec } = require('child_process')
          localFresh.forEach(job => {
            if (job.link) {
              exec(`google-chrome-stable "${job.link}"`)
            }
          })
        }
      }
      mainWindow?.webContents.send('jobs-updated', fresh.length)
    }
    mainWindow?.webContents.send('poll-result', { ok: true, newCount: fresh.length, total: jobs.length })
  } catch (e) {
    console.error('[poll]', e)
    mainWindow?.webContents.send('poll-result', { ok: false, newCount: 0, total: 0 })
  }
}

function notifyNewJobs(jobs: Array<{ id: number; title: string; company: string; isEasyApply: boolean }>): void {
  if (!Notification.isSupported()) return
  const n = new Notification({
    title: jobs.length === 1 ? `🆕 ${jobs[0].title}` : `🆕 ${jobs.length} New Jobs Found!`,
    body: jobs.length === 1
      ? `${jobs[0].company}${jobs[0].isEasyApply ? ' • Easy Apply ⚡' : ''}`
      : jobs.slice(0, 3).map((j) => `• ${j.title} @ ${j.company}`).join('\n'),
    silent: false,
  })
  n.on('click', () => { mainWindow?.show(); mainWindow?.focus() })
  n.show()
}

function startPolling(): void {
  if (pollTimer) clearInterval(pollTimer)
  pollJobs()
  pollTimer = setInterval(pollJobs, get('pollIntervalMinutes') * 60 * 1000)
}

async function triggerScrape(): Promise<void> {
  const apiUrl = get('apiUrl')
  if (!apiUrl || isScraping) return
  isScraping = true
  mainWindow?.webContents.send('scrape-status', { isScraping: true })
  try {
    await fetch(`${apiUrl}/api/scraper/run`, { method: 'POST', signal: AbortSignal.timeout(10000) })
    for (let i = 0; i < 30; i++) {
      await new Promise((r) => setTimeout(r, 2000))
      try {
        const s = await fetch(`${apiUrl}/api/scraper/status`, { signal: AbortSignal.timeout(5000) })
        const d = await s.json()
        if (!d.isScraping) {
          mainWindow?.webContents.send('scrape-status', { isScraping: false, result: d.lastResult })
          pollJobs()
          break
        }
      } catch { /* continue */ }
    }
  } catch (e) {
    mainWindow?.webContents.send('scrape-status', { isScraping: false, error: String(e) })
  } finally {
    isScraping = false
  }
}

// ─── IPC ─────────────────────────────────────────────────────────────────────
ipcMain.handle('get-api-url', () => get('apiUrl'))
ipcMain.handle('get-poll-interval', () => get('pollIntervalMinutes'))
ipcMain.handle('get-seen-count', () => get('seenJobIds').length)
ipcMain.handle('get-auto-open-chrome', () => get('autoOpenChrome'))
ipcMain.handle('set-api-url', (_e, url: string) => {
  set('apiUrl', url); set('seenJobIds', []); updateTrayMenu(); startPolling()
})
ipcMain.handle('set-poll-interval', (_e, min: number) => {
  set('pollIntervalMinutes', min); updateTrayMenu(); startPolling()
})
ipcMain.handle('set-auto-open-chrome', (_e, enable: boolean) => set('autoOpenChrome', enable))
ipcMain.handle('fetch-jobs', async () => {
  const url = get('apiUrl'); if (!url) return []
  try { return await (await fetch(`${url}/api/jobs`, { signal: AbortSignal.timeout(10000) })).json() }
  catch { return [] }
})
ipcMain.handle('fetch-settings', async () => {
  const url = get('apiUrl'); if (!url) return null
  try { return await (await fetch(`${url}/api/settings`, { signal: AbortSignal.timeout(10000) })).json() }
  catch { return null }
})
ipcMain.handle('fetch-scraper-status', async () => {
  const url = get('apiUrl'); if (!url) return null
  try { return await (await fetch(`${url}/api/scraper/status`, { signal: AbortSignal.timeout(5000) })).json() }
  catch { return null }
})
ipcMain.handle('save-settings', async (_e, payload: Record<string, unknown>) => {
  const url = get('apiUrl'); if (!url) throw new Error('No API URL')
  const res = await fetch(`${url}/api/settings`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
    signal: AbortSignal.timeout(10000),
  })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return await res.json()
})
ipcMain.handle('delete-all-jobs', async () => {
  const url = get('apiUrl'); if (!url) throw new Error('No API URL')
  const res = await fetch(`${url}/api/jobs`, { method: 'DELETE', signal: AbortSignal.timeout(10000) })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return await res.json()
})
ipcMain.handle('trigger-scrape', () => { triggerScrape() })
ipcMain.handle('clear-seen-jobs', () => set('seenJobIds', []))
ipcMain.handle('open-url', (_e, url: string) => shell.openExternal(url))
ipcMain.handle('get-autostart', () => app.getLoginItemSettings().openAtLogin)
ipcMain.handle('set-autostart', (_e, enable: boolean) => {
  app.setLoginItemSettings({
    openAtLogin: enable,
    openAsHidden: true, // start minimized to tray silently
  })
})
ipcMain.on('window-minimize', () => mainWindow?.minimize())
ipcMain.on('window-maximize', () => mainWindow?.isMaximized() ? mainWindow.unmaximize() : mainWindow?.maximize())
ipcMain.on('window-close', () => mainWindow?.hide())

// ─── Lifecycle ────────────────────────────────────────────────────────────────
app.whenReady().then(() => {
  createWindow()
  createTray()
  if (get('apiUrl')) startPolling()
})
app.on('activate', () => mainWindow ? mainWindow.show() : createWindow())
