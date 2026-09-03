import { useState, useEffect } from 'react'
import { SetupScreen } from './components/SetupScreen'
import { SettingsPage } from './components/SettingsPage'
import { JobList } from './components/JobList'
import { Sidebar } from './components/Sidebar'
import { Toaster } from "@/components/ui/toaster"

function Titlebar({ onSettings }: { onSettings?: () => void }) {
  return (
    <div className="titlebar">
      <div className="titlebar-left">
        <img src="../../assets/icon.png" alt="logo" style={{ width: 22, height: 22, borderRadius: 6 }} />
        <span className="titlebar-title">Jobnator</span>
      </div>
      <div className="titlebar-controls">
        {onSettings && (
          <button onClick={onSettings} title="Settings">⚙️</button>
        )}
        <button onClick={() => window.electron.minimize()}>─</button>
        <button onClick={() => window.electron.maximize()}>□</button>
        <button className="close" onClick={() => window.electron.close()}>✕</button>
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
    <div className="flex h-screen w-screen items-center justify-center">
      <div className="animate-spin rounded-full h-8 w-8 border-b-2 border-primary"></div>
    </div>
  )

  return (
    <div className="flex flex-col h-screen w-screen bg-background overflow-hidden text-foreground">
      <Titlebar onSettings={apiUrl && view === 'main' ? () => setView('settings') : undefined} />
      
      <div className="flex flex-1 overflow-hidden">
        {!apiUrl ? (
          <SetupScreen onConnected={setApiUrl} />
        ) : view === 'settings' ? (
          <SettingsPage onBack={() => setView('main')} />
        ) : (
          <>
            <Sidebar onDisconnect={() => setApiUrl(null)} />
            <JobList />
          </>
        )}
      </div>
      <Toaster />
    </div>
  )
}
