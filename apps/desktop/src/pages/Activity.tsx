import { relativeTime, timeUntil, type ScrapeRun } from '@jobnator/shared'
import { useQuery } from '@tanstack/react-query'
import { Play } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { api } from '../bridge'
import { errorText, Section, useToast } from '../components/ui'

const color = (r: ScrapeRun) =>
  r.status === 'ok' ? (r.parseErrors ? 'var(--warning)' : 'var(--success)') : r.status === 'running' ? 'var(--primary)' : r.status === 'empty' ? 'var(--faint)' : 'var(--danger)'

export default function ActivityPage() {
  const { t } = useTranslation()
  const toast = useToast()
  const status = useQuery({ queryKey: ['scraper', 'status'], queryFn: () => api.scraper.status(), refetchInterval: (q) => (q.state.data?.isRunning ? 5000 : 30000) })
  const stats = useQuery({ queryKey: ['stats'], queryFn: () => api.stats() })
  const runs = useQuery({ queryKey: ['runs'], queryFn: () => api.scraper.runs(40), refetchInterval: status.data?.isRunning ? 5000 : false })
  const rules = useQuery({ queryKey: ['rules'], queryFn: () => api.rules.list() })

  const reason = (k: string) => {
    const m = /^rule:(\d+)(:hidden)?$/.exec(k)
    if (m) return t(m[2] ? 'activity.reasons.ruleHidden' : 'activity.reasons.rule', { name: rules.data?.find((r) => r.id === Number(m[1]))?.value ?? `#${m[1]}` })
    return t(`activity.reasons.${k}`, { defaultValue: k })
  }
  const s = stats.data
  const maxDay = Math.max(1, ...(s?.jobsPerDay.map((d) => d.count) ?? [1]))
  const reasons = Object.entries(s?.filterReasons ?? {}).sort((a, b) => b[1] - a[1])
  const maxReason = Math.max(1, ...reasons.map(([, n]) => n))

  return (
    <div className="page">
      <div className="card row between">
        <div className="col" style={{ gap: 2 }}>
          <span className="muted small">{t('activity.scraper')}</span>
          <b style={{ fontSize: 17 }}><span className="dot" style={{ background: status.data?.isRunning ? 'var(--primary)' : status.data?.isPaused ? 'var(--warning)' : 'var(--success)' }} /> {status.data?.isRunning ? t('activity.running') : status.data?.isPaused ? t('activity.paused') : t('activity.idle')}</b>
          <span className="muted small">
            {status.data?.lastRun ? t('activity.lastRun', { time: relativeTime(status.data.lastRun.startedAt, t) }) : t('activity.never')}
            {status.data?.nextRunAt && !status.data.isRunning ? ` · ${t('activity.nextRun', { time: timeUntil(status.data.nextRunAt, t) })}` : ''}
          </span>
        </div>
        <button className="btn" onClick={() => api.scraper.trigger().then(() => toast(t('jobs.scrapeQueued')), (e) => toast(errorText(e, t)))}><Play size={15} />{t('jobs.scrapeNow')}</button>
      </div>

      {s && (
        <div className="row" style={{ gap: 12 }}>
          {[[t('activity.newLast24h'), s.newLast24h], [t('activity.runsLast24h'), s.runsLast24h], [t('status.saved'), s.statusCounts.saved], [t('status.applied'), s.statusCounts.applied]].map(([l, v]) => (
            <div key={String(l)} className="card grow" style={{ alignItems: 'center', gap: 2 }}><b style={{ fontSize: 24 }}>{v}</b><span className="faint small">{l}</span></div>
          ))}
        </div>
      )}

      <div className="grid2">
        {s && s.jobsPerDay.length > 0 && (
          <Section title={t('activity.jobsPerDay')}>
            <div className="card"><div className="bars">{s.jobsPerDay.map((d) => (
              <div key={d.date} title={d.date}>{d.count}<span className="bar" style={{ height: `${Math.max(4, (d.count / maxDay) * 80)}%` }} /></div>
            ))}</div></div>
          </Section>
        )}
        {reasons.length > 0 && (
          <Section title={t('activity.filterReasons')}>
            <div className="card">{reasons.map(([k, n]) => (
              <div key={k} className="col" style={{ gap: 3 }}>
                <div className="row between"><span className="small">{reason(k)}</span><span className="muted small">{n}</span></div>
                <div className="meter"><span style={{ width: `${(n / maxReason) * 100}%` }} /></div>
              </div>
            ))}</div>
          </Section>
        )}
      </div>

      {s && s.topCompanies.length > 0 && (
        <Section title={t('activity.topCompanies')}>
          <div className="card row wrap">{s.topCompanies.map((c) => <span key={c.company} className="badge">{c.company} · {c.count}</span>)}</div>
        </Section>
      )}

      <Section title={t('activity.runs')}>
        {runs.data?.length === 0 && <div className="empty">{t('activity.noRuns')}</div>}
        {runs.data?.map((r) => (
          <div key={r.id} className="card" style={{ gap: 6 }}>
            <div className="row between">
              <b><span className="dot" style={{ background: color(r) }} /> {t(`source.${r.source}`)} · {r.profileName ?? '—'}</b>
              <span className="faint small">{relativeTime(r.startedAt, t)}</span>
            </div>
            <div className="row wrap">
              <span className="badge" style={{ color: color(r), borderColor: color(r) }}>{t(`activity.runStatus.${r.status}`)}</span>
              <span className="badge">{t('activity.cards', { count: r.cardsFound })}</span>
              <span className="badge">{t('activity.newCount', { count: r.new })}</span>
              {r.skipped > 0 && <span className="badge">{t('activity.skipped', { count: r.skipped })}</span>}
              {r.parseErrors > 0 && <span className="badge" style={{ color: 'var(--warning)' }}>{t('activity.parseErrors', { count: r.parseErrors })}</span>}
            </div>
            {Object.keys(r.filteredByReason).length > 0 && <span className="muted small">{Object.entries(r.filteredByReason).map(([k, n]) => `${reason(k)}: ${n}`).join(' · ')}</span>}
            {r.errorMessage && <span className="danger small">{r.errorMessage}</span>}
          </div>
        ))}
      </Section>
    </div>
  )
}
