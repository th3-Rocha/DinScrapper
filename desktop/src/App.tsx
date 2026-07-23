import { useState, useEffect } from 'react'
import { SetupScreen } from './components/SetupScreen'
import { SettingsPage } from './components/SettingsPage'
import { JobList } from './components/JobList'
import { Sidebar } from './components/Sidebar'

function Titlebar({ onSettings }: { onSettings?: () => void }) {
  return (
    <div className="titlebar">
      <div className="titlebar-left">
        <img src="../../assets/icon.png" alt="logo" style={{ width: 22, height: 22, borderRadius: 6 }} />
        <span className="titlebar-title">DinScrapper</span>
      </div>
      <div className="titlebar-controls">
        {onSettings && (
          <button className="wbtn" onClick={onSettings} title="Settings">⚙️</button>
        )}
        <button className="wbtn" onClick={() => window.electron.minimize()}>─</button>
        <button className="wbtn" onClick={() => window.electron.maximize()}>□</button>
        <button className="wbtn close" onClick={() => window.electron.close()}>✕</button>
      </div>
    </div>
  )
}

export default function App() {
  const [apiUrl, setApiUrl] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [view, setView] = useState<'main' | 'settings'>('main')

  useEffect(() => {
    window.electron.getApiUrl().then((url) => {
      setApiUrl(url || null)
      setLoading(false)
    })
  }, [])

  if (loading) return (
    <div className="shell" style={{ alignItems: 'center', justifyContent: 'center' }}>
      <div className="spinner" style={{ width: 32, height: 32 }} />
    </div>
  )

  return (
    <div className="shell">
      <Titlebar onSettings={apiUrl && view === 'main' ? () => setView('settings') : undefined} />
      <div className="body">
        {!apiUrl
          ? <SetupScreen onConnected={setApiUrl} />
          : view === 'settings'
            ? <SettingsPage onBack={() => setView('main')} />
            : <><Sidebar onDisconnect={() => setApiUrl(null)} /><JobList /></>
        }
      </div>
    </div>
  )
}
