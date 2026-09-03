import { useState, useEffect } from 'react'
import { useStore } from '../hooks/useStore'

interface Props { onDisconnect: () => void }

const INTERVALS = [2, 5, 15, 30, 60] as const

export function Sidebar({ onDisconnect }: Props) {
  const { apiUrl, pollInterval, setPollInterval } = useStore()
  const [autostart, setAutostartState] = useState(false)
  const [autoOpenChrome, setAutoOpenChromeState] = useState(false)
  const [toast, setToast] = useState<{ msg: string; ok: boolean } | null>(null)

  // Load autostart setting on mount
  useEffect(() => {
    window.electron.getAutostart().then(setAutostartState)
    window.electron.getAutoOpenChrome().then(setAutoOpenChromeState)
  }, [])

  const showToast = (msg: string, ok = true) => {
    setToast({ msg, ok })
    setTimeout(() => setToast(null), 3000)
  }

  const handleInterval = async (min: number) => {
    await setPollInterval(min)
    showToast(`Polling every ${min} minute${min > 1 ? 's' : ''}`)
  }

  const handleClear = async () => {
    await window.electron.clearSeenJobs()
    showToast('Seen jobs cleared — re-notifying on next poll')
  }

  const handleAutostart = async () => {
    const next = !autostart
    await window.electron.setAutostart(next)
    setAutostartState(next)
    showToast(next ? '✅ App will start with the system' : '🚫 Autostart disabled')
  }

  const handleAutoOpenChrome = async () => {
    const next = !autoOpenChrome
    await window.electron.setAutoOpenChrome(next)
    setAutoOpenChromeState(next)
    showToast(next ? '🌐 Chrome vai roubar foco pra abrir as vagas' : '🚫 Chrome auto-open disabled')
  }

  const handleDisconnect = async () => {
    await window.electron.setApiUrl('')
    onDisconnect()
  }

  return (
    <>
      <aside className="sidebar">
        {/* Connection */}
        <div className="s-section">
          <div className="s-label">Connection</div>
          <div className="s-row" style={{ marginBottom: 10 }}>
            <div className="dot ok" />
            <span style={{ fontSize: 12, fontWeight: 600 }}>Connected</span>
          </div>
          <div className="mono">{apiUrl}</div>
          <button className="btn btn-ghost btn-sm" style={{ width: '100%' }} onClick={handleDisconnect}>
            🔌 Disconnect
          </button>
        </div>

        {/* Polling interval */}
        <div className="s-section">
          <div className="s-label">Poll Interval</div>
          <p style={{ fontSize: 11, color: 'var(--text-muted)', marginBottom: 10, lineHeight: 1.5 }}>
            How often to check for new jobs in background
          </p>
          <div className="chips">
            {INTERVALS.map((m) => (
              <button key={m} className={`chip ${pollInterval === m ? 'on' : ''}`} onClick={() => handleInterval(m)}>
                {m < 60 ? `${m}m` : '1h'}
              </button>
            ))}
          </div>
        </div>

        {/* Startup */}
        <div className="s-section">
          <div className="s-label">Startup</div>
          <p style={{ fontSize: 11, color: 'var(--text-muted)', marginBottom: 12, lineHeight: 1.5 }}>
            Launch silently in the system tray when you log in, without opening the window.
          </p>

          {/* Toggle switch */}
          <div
            style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', cursor: 'pointer' }}
            onClick={handleAutostart}
          >
            <div>
              <div style={{ fontSize: 13, fontWeight: 500, color: 'var(--text-primary)' }}>
                Open at login
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 2 }}>
                {autostart ? 'Enabled — starts with system' : 'Disabled'}
              </div>
            </div>

            {/* Visual toggle pill */}
            <div style={{
              width: 40, height: 22, borderRadius: 11, flexShrink: 0,
              background: autostart ? '#6366f1' : 'var(--glass-border)',
              transition: 'background 0.2s',
              position: 'relative', cursor: 'pointer',
              border: autostart ? '1px solid #6366f1' : '1px solid rgba(255,255,255,0.12)',
              boxShadow: autostart ? '0 0 10px rgba(99,102,241,0.4)' : 'none',
            }}>
              <div style={{
                position: 'absolute', top: 2,
                left: autostart ? 20 : 2,
                width: 16, height: 16, borderRadius: '50%',
                background: '#fff',
                transition: 'left 0.2s cubic-bezier(0.4,0,0.2,1)',
                boxShadow: '0 1px 4px rgba(0,0,0,0.4)',
              }} />
            </div>
          </div>
        </div>

        {/* Auto open Chrome */}
        <div className="s-section">
          <div className="s-label">Auto-open Chrome</div>
          <p style={{ fontSize: 11, color: 'var(--text-muted)', marginBottom: 12, lineHeight: 1.5 }}>
            Abre abas do Chrome instantaneamente (pode roubar foco!).
          </p>

          {/* Toggle switch */}
          <div
            style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', cursor: 'pointer' }}
            onClick={handleAutoOpenChrome}
          >
            <div>
              <div style={{ fontSize: 13, fontWeight: 500, color: 'var(--text-primary)' }}>
                Abrir links no Chrome
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 2 }}>
                {autoOpenChrome ? 'Habilitado' : 'Desabilitado'}
              </div>
            </div>

            {/* Visual toggle pill */}
            <div style={{
              width: 40, height: 22, borderRadius: 11, flexShrink: 0,
              background: autoOpenChrome ? '#6366f1' : 'var(--glass-border)',
              transition: 'background 0.2s',
              position: 'relative', cursor: 'pointer',
              border: autoOpenChrome ? '1px solid #6366f1' : '1px solid rgba(255,255,255,0.12)',
              boxShadow: autoOpenChrome ? '0 0 10px rgba(99,102,241,0.4)' : 'none',
            }}>
              <div style={{
                position: 'absolute', top: 2,
                left: autoOpenChrome ? 20 : 2,
                width: 16, height: 16, borderRadius: '50%',
                background: '#fff',
                transition: 'left 0.2s cubic-bezier(0.4,0,0.2,1)',
                boxShadow: '0 1px 4px rgba(0,0,0,0.4)',
              }} />
            </div>
          </div>
        </div>

        {/* Notifications */}
        <div className="s-section">
          <div className="s-label">Notifications</div>
          <p style={{ fontSize: 11, color: 'var(--text-muted)', marginBottom: 10, lineHeight: 1.5 }}>
            The app tracks already-notified jobs. Reset to get notified again on all.
          </p>
          <button className="btn btn-ghost btn-sm" style={{ width: '100%' }} onClick={handleClear}>
            🔔 Reset Seen Jobs
          </button>
        </div>

        <div style={{ flex: 1 }} />

        <div style={{
          padding: '12px 16px', borderTop: '1px solid var(--glass-border)',
          fontSize: 11, color: 'var(--text-muted)', textAlign: 'center', lineHeight: 1.6,
        }}>
          Jobnator Desktop<br />
          <span style={{ opacity: 0.5 }}>Stays in tray when closed</span>
        </div>
      </aside>

      {toast && <div className={`toast ${toast.ok ? 'ok' : 'err'}`}>{toast.msg}</div>}
    </>
  )
}
