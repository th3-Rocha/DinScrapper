import { useState } from 'react'
import { JobCard } from './JobCard'
import { useJobs, type FilterMode, type ActiveTab } from '../hooks/useJobs'

export function JobList() {
  const {
    jobs, loading, error, reload,
    filter, setFilter,
    activeTab, setActiveTab,
    tabCounts, newJobIds, lastPoll, isScraping,
  } = useJobs()

  const [scraping, setScraping] = useState(false)

  const handleScrape = async () => {
    setScraping(true)
    await window.electron.triggerScrape()
    setTimeout(() => setScraping(false), 3000)
  }

  const FILTERS: { key: FilterMode; label: string }[] = [
    { key: 'ALL', label: 'Scraped' },
    { key: 'FEWEST_APPLICANTS', label: 'Applicants' },
    { key: 'RECENT_POSTED', label: 'Recent' },
  ]

  const TABS: { key: ActiveTab; label: string }[] = [
    { key: 'LOCAL', label: 'Local' },
    { key: 'ENGLISH', label: 'EN' },
    { key: 'UNDEFINED', label: 'Indefinido' },
  ]

  const pollText = lastPoll
    ? lastPoll.ok
      ? lastPoll.newCount > 0
        ? `${lastPoll.newCount} new jobs found · ${lastPoll.total} total`
        : `No new jobs · ${lastPoll.total} total`
      : 'Last poll failed — check connection'
    : 'Waiting for first poll…'

  return (
    <div className="main">
      {(scraping || isScraping) && <div className="scraping-bar" />}

      {/* Header */}
      <div className="c-header">
        <div>
          <div className="c-title">
            Jobs
            {jobs.length > 0 && <span className="counter">{jobs.length}</span>}
            {newJobIds.size > 0 && (
              <span className="badge b-new" style={{ fontSize: 10 }}>+{newJobIds.size} new</span>
            )}
          </div>
          <div className="c-sub">{pollText}</div>
        </div>
        <div style={{ display: 'flex', gap: 8 }}>
          {/* Filter cycle button — same as mobile */}
          <div className="chips" style={{ gap: 5 }}>
            {FILTERS.map((f) => (
              <button key={f.key} className={`chip ${filter === f.key ? 'on' : ''}`} onClick={() => setFilter(f.key)}>
                {f.label}
              </button>
            ))}
          </div>
          <button className="btn btn-ghost btn-sm" onClick={reload} disabled={loading}>
            {loading ? <span className="spinner" style={{ width: 12, height: 12 }} /> : '↻'}
          </button>
          <button className="btn btn-primary btn-sm" onClick={handleScrape} disabled={scraping || isScraping}>
            {scraping || isScraping
              ? <><span className="spinner" style={{ width: 12, height: 12 }} />Scraping…</>
              : '🚀 Scrape Now'}
          </button>
        </div>
      </div>

      {/* Tabs — LOCAL / EN / Indefinido */}
      <div className="tab-bar">
        {TABS.map((t) => (
          <button
            key={t.key}
            className={`tab-btn ${activeTab === t.key ? 'tab-active' : ''}`}
            onClick={() => setActiveTab(t.key)}
          >
            {t.label}
            {tabCounts[t.key] > 0 && (
              <span className={`tab-count ${activeTab === t.key ? 'tab-count-active' : ''}`}>
                {tabCounts[t.key]}
              </span>
            )}
          </button>
        ))}
      </div>

      {/* Content */}
      {loading ? (
        <div className="empty">
          <div className="spinner" style={{ width: 32, height: 32 }} />
          <span style={{ color: 'var(--text-muted)', marginTop: 12 }}>Loading jobs…</span>
        </div>
      ) : error ? (
        <div className="empty">
          <div className="empty-icon">⚠️</div>
          <div className="empty-title">Connection Error</div>
          <div className="empty-text">{error}</div>
          <button className="btn btn-ghost" style={{ marginTop: 14 }} onClick={reload}>Retry</button>
        </div>
      ) : jobs.length === 0 ? (
        <div className="empty">
          <div className="empty-icon">🔍</div>
          <div className="empty-title">No Jobs in this tab</div>
          <div className="empty-text">
            {activeTab === 'LOCAL' && 'No local-language jobs found yet.'}
            {activeTab === 'ENGLISH' && 'No English jobs found yet.'}
            {activeTab === 'UNDEFINED' && 'No unclassified jobs.'}
          </div>
          <button className="btn btn-primary" style={{ marginTop: 18 }} onClick={handleScrape}>
            🚀 Scrape Now
          </button>
        </div>
      ) : (
        <div className="job-list">
          {jobs.map((job, i) => (
            <JobCard key={job.id} job={job} isNew={newJobIds.has(job.id)} index={i} />
          ))}
        </div>
      )}
    </div>
  )
}
