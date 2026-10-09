import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Activity, Briefcase, Filter, Search, Settings as SettingsIcon } from 'lucide-react'
import { useEffect, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import icon from '../assets/icon.png'
import { api, bridge, type Prefs } from './bridge'
import { ToastProvider } from './components/ui'
import i18n from './i18n'
import ActivityPage from './pages/Activity'
import JobsPage from './pages/Jobs'
import ProfilesPage from './pages/Profiles'
import RulesPage from './pages/Rules'
import SettingsPage from './pages/Settings'
import Setup from './pages/Setup'

type PageId = 'jobs' | 'rules' | 'profiles' | 'activity' | 'settings'

export default function App() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const [prefs, setPrefs] = useState<Prefs | null>(null)
  const [page, setPage] = useState<PageId>('jobs')
  const [openJobId, setOpenJobId] = useState<number | null>(null)
  const [lastPoll, setLastPoll] = useState<{ ok: boolean; at: string } | null>(null)

  const reloadPrefs = () => bridge.getPrefs().then((p) => {
    setPrefs(p)
    if (p.language) i18n.changeLanguage(p.language)
  })
  useEffect(() => { reloadPrefs() }, [])

  useEffect(() => {
    const offs = [
      bridge.onJobsChanged(() => qc.invalidateQueries({ queryKey: ['jobs'] })),
      bridge.onPoll((r) => setLastPoll(r)),
      bridge.onOpenJob((id) => { setPage('jobs'); setOpenJobId(id) }),
    ]
    return () => offs.forEach((off) => off())
  }, [qc])

  const counts = useQuery({ queryKey: ['jobs', 'counts'], queryFn: () => api.jobs.counts(), enabled: !!prefs?.connected, refetchInterval: 60_000 })

  if (!prefs) return null
  if (!prefs.connected) return <ToastProvider><Setup onConnected={reloadPrefs} /></ToastProvider>

  const nav: { id: PageId; label: string; icon: ReactNode; count?: number }[] = [
    { id: 'jobs', label: t('nav.jobs'), icon: <Briefcase size={18} />, count: counts.data?.new },
    { id: 'rules', label: t('nav.rules'), icon: <Filter size={18} /> },
    { id: 'profiles', label: t('nav.profiles'), icon: <Search size={18} /> },
    { id: 'activity', label: t('nav.activity'), icon: <Activity size={18} /> },
    { id: 'settings', label: t('nav.settings'), icon: <SettingsIcon size={18} /> },
  ]

  return (
    <ToastProvider>
      <div className="layout">
        <aside className="sidebar">
          <div className="brand"><img src={icon} alt="" />Jobnator</div>
          {nav.map((n) => (
            <button key={n.id} className={`nav${page === n.id ? ' active' : ''}`} onClick={() => setPage(n.id)}>
              {n.icon}{n.label}{n.count ? <span className="count">{n.count}</span> : null}
            </button>
          ))}
          <div className="sidebar-footer">
            {lastPoll && <div><span className="dot" style={{ background: lastPoll.ok ? 'var(--success)' : 'var(--danger)' }} /> {new Date(lastPoll.at).toLocaleTimeString()}</div>}
            <div title={prefs.serverUrl}>{prefs.serverUrl.replace(/^https?:\/\//, '').slice(0, 26)}</div>
          </div>
        </aside>
        <main className="main">
          {page === 'jobs' && <JobsPage openJobId={openJobId} onOpened={() => setOpenJobId(null)} />}
          {page === 'rules' && <RulesPage />}
          {page === 'profiles' && <ProfilesPage />}
          {page === 'activity' && <ActivityPage />}
          {page === 'settings' && <SettingsPage prefs={prefs} onChanged={reloadPrefs} />}
        </main>
      </div>
    </ToastProvider>
  )
}
