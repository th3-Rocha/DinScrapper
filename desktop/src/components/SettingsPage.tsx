import { useState, useEffect } from 'react'

interface BackendSettings {
  keywords: string
  location: string
  workplaceType: number
  scrapeIntervalMinutes: number
}

type WorkplaceType = 1 | 2 | 3

const WORKPLACE_OPTIONS: { value: WorkplaceType; label: string; icon: string; desc: string }[] = [
  { value: 1, label: 'On-site', icon: '🏢', desc: 'Presencial' },
  { value: 2, label: 'Remote', icon: '💻', desc: 'Remoto' },
  { value: 3, label: 'Hybrid', icon: '🏠', desc: 'Híbrido' },
]

const INTERVAL_OPTIONS: { value: number; label: string }[] = [
  { value: 15, label: '15 min' },
  { value: 30, label: '30 min' },
  { value: 60, label: '1 hora' },
  { value: 180, label: '3 horas' },
]

const KEYWORD_PRESETS: { label: string; value: string; strict?: boolean }[] = [
  { label: 'C# / .NET (Strict)', strict: true, value: 'title:("C#" OR "C Sharp" OR "CSharp" OR ".NET" OR "ASP.NET" OR "Dotnet" OR ".NET Core")' },
  { label: 'Node.js / TS (Strict)', strict: true, value: 'title:("Node.js" OR "Node" OR "NestJS" OR "TypeScript" OR "Express" OR "Fastify")' },
  { label: 'Java / Spring (Strict)', strict: true, value: 'title:("Java" OR "Spring" OR "SpringBoot" OR "Kotlin")' },
  { label: 'Python / Django (Strict)', strict: true, value: 'title:("Python" OR "Django" OR "FastAPI" OR "Flask")' },
  { label: 'Golang / Rust (Strict)', strict: true, value: 'title:("Golang" OR "Go" OR "Rust")' },
  { label: 'C# / .NET (Broad)', value: '("C#" OR "CSharp" OR ".NET" OR "ASP.NET" OR "Dotnet") title:("Backend" OR "Developer" OR "Engineer" OR "Software")' },
  { label: 'Node.js / TS (Broad)', value: '("Node.js" OR "NestJS" OR "TypeScript") title:("Backend" OR "Developer" OR "Engineer" OR "Software")' },
  { label: 'React Native / Mobile', value: 'title:("React Native" OR "Mobile" OR "iOS" OR "Android" OR "Flutter")' },
  { label: 'Frontend (Strict)', strict: true, value: 'title:("Frontend" OR "Front-end" OR "React" OR "Vue" OR "Angular")' },
  { label: 'Fullstack (Strict)', strict: true, value: 'title:("Fullstack" OR "Full Stack" OR "Full-Stack")' },
]

interface Props {
  onBack: () => void
}

export function SettingsPage({ onBack }: Props) {
  const [settings, setSettings] = useState<BackendSettings>({
    keywords: '',
    location: '',
    workplaceType: 2,
    scrapeIntervalMinutes: 30,
  })
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [scraping, setScraping] = useState(false)
  const [toast, setToast] = useState<{ msg: string; ok: boolean } | null>(null)
  const [deleting, setDeleting] = useState(false)
  const [confirmDelete, setConfirmDelete] = useState(false)

  const showToast = (msg: string, ok = true) => {
    setToast({ msg, ok })
    setTimeout(() => setToast(null), 3500)
  }

  useEffect(() => {
    window.electron.fetchSettings().then((data) => {
      if (data) setSettings(data)
      setLoading(false)
    })
  }, [])

  const handleSave = async () => {
    setSaving(true)
    try {
      await window.electron.saveSettings(settings)
      showToast('✅ Settings saved!')
    } catch {
      showToast('❌ Failed to save settings', false)
    } finally {
      setSaving(false)
    }
  }

  const handleScrape = async () => {
    setScraping(true)
    await window.electron.triggerScrape()
    showToast('🚀 Scrape triggered!')
    setTimeout(() => setScraping(false), 3000)
  }

  const handleDeleteAll = async () => {
    if (!confirmDelete) { setConfirmDelete(true); return }
    setDeleting(true)
    try {
      await window.electron.deleteAllJobs()
      showToast('🗑️ All jobs deleted')
      setConfirmDelete(false)
    } catch {
      showToast('❌ Failed to delete jobs', false)
    } finally {
      setDeleting(false)
    }
  }

  if (loading) return (
    <div className="main" style={{ alignItems: 'center', justifyContent: 'center', display: 'flex' }}>
      <div className="spinner" style={{ width: 28, height: 28 }} />
    </div>
  )

  return (
    <div className="main">
      {/* Header */}
      <div className="c-header">
        <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
          <button className="btn btn-ghost btn-sm" onClick={onBack} style={{ padding: '5px 10px' }}>
            ← Back
          </button>
          <div>
            <div className="c-title">Settings</div>
            <div className="c-sub">Configure your LinkedIn job search</div>
          </div>
        </div>
        <div style={{ display: 'flex', gap: 8 }}>
          <button className="btn btn-ghost btn-sm" onClick={handleScrape} disabled={scraping}>
            {scraping ? <><span className="spinner" style={{ width: 12, height: 12 }} />Scraping…</> : '🚀 Scrape Now'}
          </button>
          <button className="btn btn-primary btn-sm" onClick={handleSave} disabled={saving}>
            {saving ? <><span className="spinner" style={{ width: 12, height: 12 }} />Saving…</> : '💾 Save Settings'}
          </button>
        </div>
      </div>

      <div style={{ flex: 1, overflowY: 'auto', padding: '20px 24px', display: 'flex', flexDirection: 'column', gap: 24 }}>

        {/* Keywords */}
        <div className="settings-card">
          <div className="settings-card-title">🔍 Keywords</div>
          <p className="settings-card-desc">
            LinkedIn search query. Use the presets below or write your own.
          </p>

          {/* Keyword presets */}
          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, marginBottom: 14 }}>
            {KEYWORD_PRESETS.map((p) => (
              <button
                key={p.label}
                className="chip"
                style={p.strict ? { borderColor: 'rgba(234,179,8,0.4)', color: '#fbbf24' } : {}}
                onClick={() => setSettings((s) => ({ ...s, keywords: p.value }))}
                title={p.value}
              >
                {p.strict && '★ '}{p.label}
              </button>
            ))}
          </div>

          <div className="ig">
            <label className="lbl">Custom query</label>
            <textarea
              className="inp"
              rows={3}
              style={{ resize: 'vertical', fontFamily: 'monospace', fontSize: 12, lineHeight: 1.5 }}
              value={settings.keywords}
              onChange={(e) => setSettings((s) => ({ ...s, keywords: e.target.value }))}
              placeholder='e.g. title:("C#" OR ".NET") OR "backend developer"'
            />
          </div>
        </div>

        {/* Location + Workplace */}
        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 16 }}>
          <div className="settings-card">
            <div className="settings-card-title">📍 Location</div>
            <p className="settings-card-desc">City, state or country to search in</p>
            <div className="ig" style={{ marginBottom: 0 }}>
              <input
                className="inp"
                type="text"
                placeholder="e.g. Brazil, São Paulo, Remote"
                value={settings.location}
                onChange={(e) => setSettings((s) => ({ ...s, location: e.target.value }))}
              />
            </div>
          </div>

          <div className="settings-card">
            <div className="settings-card-title">🏢 Workplace Type</div>
            <p className="settings-card-desc">Filter by work arrangement</p>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
              {WORKPLACE_OPTIONS.map((opt) => (
                <button
                  key={opt.value}
                  onClick={() => setSettings((s) => ({ ...s, workplaceType: opt.value }))}
                  className={`workplace-opt ${settings.workplaceType === opt.value ? 'workplace-opt-active' : ''}`}
                >
                  <span style={{ fontSize: 18 }}>{opt.icon}</span>
                  <div style={{ textAlign: 'left' }}>
                    <div style={{ fontSize: 13, fontWeight: 600 }}>{opt.label}</div>
                    <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>{opt.desc}</div>
                  </div>
                  {settings.workplaceType === opt.value && (
                    <span style={{ marginLeft: 'auto', color: '#4ade80', fontSize: 14 }}>✓</span>
                  )}
                </button>
              ))}
            </div>
          </div>
        </div>

        {/* Scrape interval */}
        <div className="settings-card">
          <div className="settings-card-title">⏱ Auto-Scrape Interval</div>
          <p className="settings-card-desc">How often the backend automatically scrapes LinkedIn</p>
          <div className="chips">
            {INTERVAL_OPTIONS.map((opt) => (
              <button
                key={opt.value}
                className={`chip ${settings.scrapeIntervalMinutes === opt.value ? 'on' : ''}`}
                onClick={() => setSettings((s) => ({ ...s, scrapeIntervalMinutes: opt.value }))}
              >
                {opt.label}
              </button>
            ))}
          </div>
        </div>

        {/* Danger zone */}
        <div className="settings-card" style={{ borderColor: 'rgba(248,113,113,0.15)' }}>
          <div className="settings-card-title" style={{ color: 'var(--danger)' }}>⚠️ Danger Zone</div>
          <p className="settings-card-desc">Permanently delete all scraped jobs from the database. Cannot be undone.</p>
          <button
            className={`btn btn-sm ${confirmDelete ? 'btn-danger' : 'btn-ghost'}`}
            onClick={handleDeleteAll}
            disabled={deleting}
          >
            {deleting
              ? <><span className="spinner" style={{ width: 12, height: 12 }} />Deleting…</>
              : confirmDelete
                ? '⚠️ Click again to confirm'
                : '🗑️ Delete All Jobs'}
          </button>
          {confirmDelete && (
            <button
              className="btn btn-ghost btn-sm"
              style={{ marginLeft: 8 }}
              onClick={() => setConfirmDelete(false)}
            >
              Cancel
            </button>
          )}
        </div>

      </div>

      {toast && <div className={`toast ${toast.ok ? 'ok' : 'err'}`}>{toast.msg}</div>}
    </div>
  )
}
