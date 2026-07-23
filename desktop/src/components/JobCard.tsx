import { useState } from 'react'
import type { Job } from '../hooks/useJobs'

interface Props {
  job: Job
  isNew: boolean
  index: number
}

const ACCENTS = ['#6366f1', '#06b6d4', '#10b981', '#f59e0b', '#ec4899']
const WORKPLACE: Record<string, string> = { '1': 'On-site', '2': 'Remote', '3': 'Hybrid', Remote: 'Remote', 'On-site': 'On-site', Hybrid: 'Hybrid' }

export function JobCard({ job, isNew, index }: Props) {
  const [applied, setApplied] = useState(false)

  const accent = applied ? '#22c55e' : ACCENTS[job.id % ACCENTS.length]
  const initial = job.company ? job.company.charAt(0).toUpperCase() : '💼'
  const workplace = WORKPLACE[job.workplaceType] ?? job.workplaceType
  const cleanDesc = job.description ? job.description.replace(/\s+/g, ' ').trim() : ''

  const handleCardClick = (e: React.MouseEvent) => {
    // Don't open link if clicking the apply checkbox
    if ((e.target as HTMLElement).closest('.apply-row')) return
    window.electron.openUrl(job.link)
  }

  const handleApply = (e: React.MouseEvent) => {
    e.stopPropagation()
    setApplied((v) => !v)
  }

  return (
    <div
      className={`jcard ${isNew ? 'new' : ''} ${applied ? 'applied' : ''}`}
      onClick={handleCardClick}
      style={{ animationDelay: `${Math.min(index * 40, 400)}ms` }}
    >
      {/* Colored top stripe — same as mobile */}
      <div className="jcard-stripe" style={{ background: accent, opacity: applied ? 1 : 0.7 }} />

      <div className="jcard-body">
        {/* Header row: avatar + title + sent badge */}
        <div style={{ display: 'flex', alignItems: 'flex-start' }}>
          {/* Company avatar */}
          <div
            className="avatar"
            style={{
              background: accent + '18',
              border: `1px solid ${accent}30`,
              color: accent,
            }}
          >
            {initial}
          </div>

          {/* Title + company */}
          <div style={{ flex: 1, minWidth: 0 }}>
            <div style={{ display: 'flex', alignItems: 'flex-start', gap: 8 }}>
              <span className={`job-title ${applied ? 'applied-title' : ''}`}>
                {job.title}
              </span>
              {isNew && <span className="badge b-new" style={{ flexShrink: 0 }}>New</span>}
            </div>
            <div className="job-company">{job.company}</div>
          </div>

          {applied && <span className="sent-badge">✓ Sent</span>}
        </div>

        {/* Location */}
        {job.location && (
          <div className="job-location">📍 {job.location}</div>
        )}

        {/* Description preview */}
        {cleanDesc && (
          <div className="job-desc" style={{ opacity: applied ? 0.6 : 1 }}>{cleanDesc}</div>
        )}

        {/* Divider */}
        <div className="divider" />

        {/* Badges + apply row */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
          <div className="badges">
            {workplace && (
              <span className="badge b-loc">📍 {workplace}</span>
            )}
            <span className="badge b-time">🕒 {job.timePosted || 'Recent'}</span>
            {job.applicantCount && (
              <span className="badge b-app">👥 {job.applicantCount}</span>
            )}
            {job.isEasyApply && (
              <span className="badge b-easy">⚡ Easy Apply</span>
            )}
          </div>

          {/* Apply toggle — same as mobile */}
          <div className="apply-row" onClick={handleApply}>
            <span style={{ fontSize: 18, color: applied ? '#22c55e' : '#555' }}>
              {applied ? '✅' : '⭕'}
            </span>
            <span className={`apply-label ${applied ? 'checked' : ''}`}>
              {applied ? 'Applied' : 'Mark as applied'}
            </span>
          </div>
        </div>
      </div>
    </div>
  )
}
