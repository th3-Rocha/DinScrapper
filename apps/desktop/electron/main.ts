import {
  ApiError, createApi, pickLanguage, resources, shouldNotify, type Api, type JobSummary,
} from '@jobnator/shared'
import { app, BrowserWindow, ipcMain, Menu, nativeImage, nativeTheme, Notification, shell, Tray } from 'electron'
import i18next from 'i18next'
import { join } from 'node:path'
import { getPrefs, setPrefs, type DesktopPrefs } from './store'

nativeTheme.themeSource = 'system'

const i18n = i18next.createInstance()
i18n.init({ resources, lng: pickLanguage(getPrefs().language || app.getLocale()), fallbackLng: 'en', interpolation: { escapeValue: false } })

let win: BrowserWindow | null = null
let tray: Tray | null = null
let pollTimer: NodeJS.Timeout | null = null
let api: Api | null = null

function rebuildApi() {
  const { serverUrl, token } = getPrefs()
  api = serverUrl && token ? createApi({ baseUrl: serverUrl, token }) : null
}

// ─── Window ──────────────────────────────────────────────────────────────────
function createWindow() {
  const b = getPrefs().windowBounds
  win = new BrowserWindow({
    ...b,
    minWidth: 900,
    minHeight: 600,
    show: false,
    title: 'Jobnator',
    backgroundColor: nativeTheme.shouldUseDarkColors ? '#09090b' : '#f4f4f5',
    icon: join(__dirname, '../../assets/icon.png'),
    autoHideMenuBar: true,
    webPreferences: {
      preload: join(__dirname, '../preload/preload.js'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true,
    },
  })
  win.once('ready-to-show', () => {
    if (!process.argv.includes('--hidden')) win?.show()
  })
  win.on('close', (e) => {
    // Closing hides to the tray; quit from the tray menu.
    if (!(app as unknown as { quitting?: boolean }).quitting) {
      e.preventDefault()
      win?.hide()
    }
  })
  const saveBounds = () => win && setPrefs({ windowBounds: win.getBounds() })
  win.on('resized', saveBounds)
  win.on('moved', saveBounds)
  // Links open in the default browser, never inside the app.
  win.webContents.setWindowOpenHandler(({ url }) => {
    if (/^https?:\/\//.test(url)) shell.openExternal(url)
    return { action: 'deny' }
  })

  // Surface renderer problems in the terminal / system log.
  win.webContents.on('console-message', (e) => {
    if (e.level === 'error' || e.level === 'warning') console.error(`[renderer:${e.level}] ${e.message}`)
  })
  win.webContents.on('render-process-gone', (_e, d) => console.error('[renderer] gone:', d.reason))
  win.webContents.on('did-finish-load', () => console.log('[renderer] loaded'))

  if (process.env.ELECTRON_RENDERER_URL) win.loadURL(process.env.ELECTRON_RENDERER_URL)
  else win.loadFile(join(__dirname, '../renderer/index.html'))
}

function showWindow() {
  win?.show()
  win?.focus()
}

// ─── Tray ────────────────────────────────────────────────────────────────────
function createTray() {
  let icon = nativeImage.createFromPath(join(__dirname, '../../assets/tray-icon.png'))
  if (!icon.isEmpty()) icon = icon.resize({ width: 18, height: 18 })
  tray = new Tray(icon)
  tray.setToolTip('Jobnator')
  tray.on('click', () => (win?.isVisible() ? win.hide() : showWindow()))
  updateTray()
}

function updateTray(newCount?: number) {
  if (!tray) return
  const { serverUrl, pollIntervalMinutes } = getPrefs()
  tray.setToolTip(newCount ? `Jobnator — ${i18n.t('notifications.newJobs', { count: newCount })}` : 'Jobnator')
  tray.setContextMenu(Menu.buildFromTemplate([
    { label: 'Jobnator', enabled: false },
    { label: serverUrl ? serverUrl.replace(/^https?:\/\//, '') : '—', enabled: false },
    { label: i18n.t('profiles.every', { count: pollIntervalMinutes }), enabled: false },
    { type: 'separator' },
    { label: i18n.t('nav.jobs'), click: showWindow },
    { label: i18n.t('jobs.scrapeNow'), enabled: !!api, click: () => api?.scraper.trigger().catch(() => undefined) },
    { type: 'separator' },
    { label: i18n.t('common.close'), click: () => { (app as unknown as { quitting?: boolean }).quitting = true; app.quit() } },
  ]))
}

// ─── Polling & notifications ─────────────────────────────────────────────────
async function poll() {
  if (!api) return
  try {
    const [page, settings] = await Promise.all([api.jobs.list({ status: ['new'], limit: 50 }), api.settings.get()])
    const prefs = getPrefs()
    const notified = new Set(prefs.notifiedIds)
    const fresh = page.items.filter((j) => !notified.has(j.id))
    if (fresh.length > 0) {
      setPrefs({ notifiedIds: [...prefs.notifiedIds, ...fresh.map((j) => j.id)].slice(-1000) })
      // The first poll after connecting only records what's already there.
      if (prefs.notifiedIds.length > 0) {
        const wanted = fresh.filter((j) => shouldNotify(j, settings))
        if (wanted.length > 0) {
          if (prefs.notify) notify(wanted)
          if (prefs.autoOpen) wanted.forEach((j) => shell.openExternal(j.url))
        }
      }
      win?.webContents.send('jobs-changed', fresh.length)
    }
    updateTray(page.items.length)
    win?.webContents.send('poll', { ok: true, at: new Date().toISOString() })
  } catch (e) {
    win?.webContents.send('poll', { ok: false, at: new Date().toISOString(), error: e instanceof Error ? e.message : String(e) })
  }
}

function notify(jobs: JobSummary[]) {
  if (!Notification.isSupported()) return
  const n = new Notification({
    title: jobs.length === 1 ? jobs[0].title : i18n.t('notifications.newJobs', { count: jobs.length }),
    body: jobs.length === 1
      ? [jobs[0].company, i18n.t(`workplace.${jobs[0].workplaceType}`), jobs[0].location].filter(Boolean).join(' · ')
      : jobs.slice(0, 4).map((j) => `• ${j.title} — ${j.company}`).join('\n'),
  })
  n.on('click', () => {
    showWindow()
    if (jobs.length === 1) win?.webContents.send('open-job', jobs[0].id)
  })
  n.show()
}

function startPolling() {
  if (pollTimer) clearInterval(pollTimer)
  pollTimer = null
  if (!api) return
  poll()
  pollTimer = setInterval(poll, Math.max(1, getPrefs().pollIntervalMinutes) * 60_000)
}

// ─── IPC ─────────────────────────────────────────────────────────────────────
type IpcResult = { ok: true; data: unknown } | { ok: false; status: number; message: string; errors: Record<string, string[]> }

/** Generic bridge: the renderer calls api methods by path ("jobs.list"), the main process does the HTTP. */
ipcMain.handle('api', async (_e, path: string, args: unknown[]): Promise<IpcResult> => {
  if (!api) return { ok: false, status: 401, message: 'Not connected', errors: {} }
  try {
    let target: unknown = api
    let owner: unknown = api
    for (const key of path.split('.')) {
      owner = target
      target = (target as Record<string, unknown>)[key]
    }
    if (typeof target !== 'function') throw new Error(`Unknown API method ${path}`)
    return { ok: true, data: await (target as (...a: unknown[]) => unknown).apply(owner, args) }
  } catch (e) {
    if (e instanceof ApiError) return { ok: false, status: e.status, message: e.message, errors: e.errors }
    return { ok: false, status: 0, message: e instanceof Error ? e.message : String(e), errors: {} }
  }
})

ipcMain.handle('prefs:get', () => {
  const { token: _token, notifiedIds: _ids, ...visible } = getPrefs()
  return { ...visible, connected: !!api, autostart: app.getLoginItemSettings().openAtLogin }
})

ipcMain.handle('prefs:set', (_e, patch: Partial<DesktopPrefs> & { autostart?: boolean }) => {
  const { autostart, ...rest } = patch
  if (autostart !== undefined) app.setLoginItemSettings({ openAtLogin: autostart, args: ['--hidden'] })
  setPrefs(rest)
  if (rest.language) i18n.changeLanguage(pickLanguage(rest.language))
  if (rest.pollIntervalMinutes) startPolling()
  updateTray()
})

/** Validates URL + token with /ping before saving them. */
ipcMain.handle('connect', async (_e, serverUrl: string, token: string): Promise<IpcResult> => {
  try {
    const candidate = createApi({ baseUrl: serverUrl, token: token.trim(), timeoutMs: 20000 })
    const ping = await candidate.ping()
    setPrefs({ serverUrl: candidate.baseUrl, token: token.trim(), notifiedIds: [] })
    rebuildApi()
    startPolling()
    updateTray()
    return { ok: true, data: ping }
  } catch (e) {
    if (e instanceof ApiError) return { ok: false, status: e.status, message: e.message, errors: e.errors }
    return { ok: false, status: 0, message: String(e), errors: {} }
  }
})

ipcMain.handle('disconnect', () => {
  setPrefs({ serverUrl: '', token: '', notifiedIds: [] })
  rebuildApi()
  startPolling()
  updateTray()
})

ipcMain.handle('open-url', (_e, url: string) => {
  if (/^https?:\/\//.test(url)) shell.openExternal(url)
})

ipcMain.handle('poll-now', () => poll())

// ─── Lifecycle ───────────────────────────────────────────────────────────────
if (!app.requestSingleInstanceLock()) {
  app.quit()
} else {
  app.on('second-instance', showWindow)
  app.whenReady().then(() => {
    rebuildApi()
    createWindow()
    createTray()
    startPolling()
  })
  app.on('activate', showWindow)
  app.on('before-quit', () => { (app as unknown as { quitting?: boolean }).quitting = true })
}
