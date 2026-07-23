import { useState } from 'react'

interface Props { onConnected: (url: string) => void }

export function SetupScreen({ onConnected }: Props) {
  const [url, setUrl] = useState('')
  const [testing, setTesting] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const connect = async () => {
    const trimmed = url.trim().replace(/\/$/, '')
    if (!trimmed) return
    setTesting(true); setError(null)
    try {
      const res = await fetch(`${trimmed}/api/settings`, { signal: AbortSignal.timeout(8000) })
      if (!res.ok) throw new Error(`HTTP ${res.status}`)
      await window.electron.setApiUrl(trimmed)
      onConnected(trimmed)
    } catch (e) {
      setError(`Could not connect.\nMake sure the backend is running.\n\n${e instanceof Error ? e.message : String(e)}`)
    } finally {
      setTesting(false)
    }
  }

  return (
    <div className="setup">
      <div className="setup-icon">
        <img src="../../assets/icon.png" alt="DinScrapper" />
      </div>
      <h1 className="setup-h">Connect to Backend</h1>
      <p className="setup-sub">
        Enter the same URL you'd scan with the QR code in the mobile app.
        The backend shows it in the console on startup.
      </p>
      <div className="setup-card">
        <div className="ig">
          <label className="lbl">Backend URL</label>
          <input
            className="inp"
            type="url"
            placeholder="http://192.168.1.x:5056  or  https://yourapp.herokuapp.com"
            value={url}
            onChange={(e) => setUrl(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && connect()}
            disabled={testing}
            autoFocus
            style={{ userSelect: 'text' }}
          />
        </div>
        {error && <div className="err-box">{error}</div>}
        <button className="btn btn-primary" style={{ width: '100%' }} onClick={connect} disabled={testing || !url.trim()}>
          {testing
            ? <><span className="spinner" style={{ width: 14, height: 14 }} />Testing…</>
            : '⚡ Connect'}
        </button>
        <p style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 14, textAlign: 'center', lineHeight: 1.5 }}>
          Local network: include the port, e.g. <strong style={{ color: 'var(--text-secondary)' }}>:5056</strong>
          <br />Remote (Heroku, Railway…): just the URL, no port needed
        </p>
      </div>
    </div>
  )
}
