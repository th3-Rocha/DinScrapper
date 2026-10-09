import {
  applicantsLabel, JOB_LANGUAGES, JOB_SOURCES, LANGUAGE_FLAGS, relativeTime, WORKPLACE_TYPES,
  type JobLanguage, type JobSort, type JobSource, type JobStatus, type JobSummary, type WorkplaceType,
} from '@jobnator/shared'
import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Ban, Bookmark, BookmarkCheck, CheckCircle2, ExternalLink, Play, RotateCcw, SlidersHorizontal, Trash2, X } from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api, bridge } from '../bridge'
import { ChipGroup, errorText, Highlighted, Section, TextArea, useToast } from '../components/ui'

const TABS: JobStatus[] = ['new', 'seen', 'saved', 'applied', 'dismissed', 'hidden']
const SORTS: JobSort[] = ['scraped', 'posted', 'applicants', 'score']
const WP_COLOR: Record<WorkplaceType, string> = { remote: 'var(--success)', hybrid: 'var(--warning)', onSite: 'var(--danger)', unknown: 'var(--faint)' }

export default function JobsPage({ openJobId, onOpened }: { openJobId: number | null; onOpened: () => void }) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const toast = useToast()
  const [status, setStatus] = useState<JobStatus>('new')
  const [languages, setLanguages] = useState<JobLanguage[]>([])
  const [workplaces, setWorkplaces] = useState<WorkplaceType[]>([])
  const [sources, setSources] = useState<JobSource[]>([])
  const [sort, setSort] = useState<JobSort>('scraped')
  const [search, setSearch] = useState('')
  const [q, setQ] = useState('')
  const [showFilters, setShowFilters] = useState(false)
  const [selected, setSelected] = useState<number | null>(null)

  useEffect(() => { const id = setTimeout(() => setQ(search.trim()), 300); return () => clearTimeout(id) }, [search])
  useEffect(() => { if (openJobId) { setSelected(openJobId); onOpened() } }, [openJobId, onOpened])

  const counts = useQuery({ queryKey: ['jobs', 'counts'], queryFn: () => api.jobs.counts() })
  const filters = { status: [status], language: languages, workplace: workplaces, source: sources, sort, q }
  const list = useInfiniteQuery({
    queryKey: ['jobs', 'list', filters],
    queryFn: ({ pageParam }) => api.jobs.list({ ...filters, cursor: pageParam, limit: 40 }),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor,
  })
  const jobs = useMemo(() => list.data?.pages.flatMap((p) => p.items) ?? [], [list.data])

  const setJobStatus = useMutation({
    mutationFn: ({ id, s }: { id: number; s: JobStatus }) => api.jobs.update(id, { status: s }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['jobs'] }),
  })

  async function scrapeNow() {
    try { await api.scraper.trigger(); toast(t('jobs.scrapeQueued')) } catch (e) { toast(errorText(e, t)) }
  }
  async function clear() {
    if (!confirm(t('jobs.clearConfirm'))) return
    const r = await api.jobs.clear()
    toast(t('jobs.cleared', { count: r.deleted }))
    qc.invalidateQueries({ queryKey: ['jobs'] })
  }

  return (
    <div className="split">
      <div className="list">
        <div className="row between">
          <h1>{t('nav.jobs')}</h1>
          <div className="row">
            <button className="icon-btn" title={t('jobs.clear')} onClick={clear}><Trash2 size={18} /></button>
            <button className="btn sm" onClick={scrapeNow}><Play size={14} />{t('jobs.scrapeNow')}</button>
          </div>
        </div>
        <div className="row wrap">
          {TABS.map((s) => (
            <button key={s} className={`chip${status === s ? ' active' : ''}`} onClick={() => { setStatus(s); setSelected(null) }}>
              {t(`status.${s}`)}{counts.data?.[s] ? ` · ${counts.data[s]}` : ''}
            </button>
          ))}
        </div>
        <div className="row">
          <input className="input grow" placeholder={t('jobs.search')} value={search} onChange={(e) => setSearch(e.target.value)} />
          <button className={`icon-btn`} style={showFilters ? { color: 'var(--primary)' } : undefined} onClick={() => setShowFilters((v) => !v)}><SlidersHorizontal size={18} /></button>
        </div>
        {showFilters && (
          <div className="card">
            <Section title={t('jobs.sortBy')}><ChipGroup options={SORTS} value={[sort]} multiple={false} onChange={([v]) => setSort(v)} label={(v) => t(`jobs.sort.${v}`)} /></Section>
            <Section title={t('onboarding.language')}><ChipGroup options={JOB_LANGUAGES} value={languages} onChange={setLanguages} label={(v) => t(`language.${v}`)} /></Section>
            <Section title={t('profiles.workplaceTypes')}><ChipGroup options={WORKPLACE_TYPES} value={workplaces} onChange={setWorkplaces} label={(v) => t(`workplace.${v}`)} /></Section>
            <Section title={t('jobs.filterSource')}><ChipGroup options={JOB_SOURCES} value={sources} onChange={setSources} label={(v) => t(`source.${v}`)} /></Section>
          </div>
        )}
        {list.isError && <div className="danger">{errorText(list.error, t)}</div>}
        {!list.isLoading && jobs.length === 0 && <div className="empty"><b>{t('jobs.empty')}</b><p>{t('jobs.emptyHint')}</p></div>}
        {jobs.map((job) => (
          <JobRow key={job.id} job={job} selected={selected === job.id} onSelect={() => setSelected(job.id)}
            onSave={() => setJobStatus.mutate({ id: job.id, s: job.status === 'saved' ? 'seen' : 'saved' })}
            onDismiss={() => setJobStatus.mutate({ id: job.id, s: 'dismissed' })} />
        ))}
        {list.hasNextPage && <button className="btn secondary" onClick={() => list.fetchNextPage()} disabled={list.isFetchingNextPage}>{t('common.loading').replace('…', '')} +</button>}
      </div>
      <div className="detail">
        {selected ? <JobDetail id={selected} /> : <div className="empty">{t('jobs.count', { count: jobs.length })}</div>}
      </div>
    </div>
  )
}

function JobRow({ job, selected, onSelect, onSave, onDismiss }: { job: JobSummary; selected: boolean; onSelect: () => void; onSave: () => void; onDismiss: () => void }) {
  const { t } = useTranslation()
  return (
    <div className={`card clickable${selected ? ' selected' : ''}${job.status === 'new' ? ' new' : ''}${job.status === 'dismissed' ? ' dim' : ''}`} onClick={onSelect}>
      <div className="row" style={{ alignItems: 'flex-start' }}>
        <div className="grow col" style={{ gap: 2 }}>
          <b>{job.title}</b>
          <span className="muted">{job.company}</span>
          <span className="faint small">{job.location}</span>
        </div>
        <button className="icon-btn" onClick={(e) => { e.stopPropagation(); onSave() }}>{job.status === 'saved' ? <BookmarkCheck size={18} color="var(--primary)" /> : <Bookmark size={18} />}</button>
        {job.status !== 'dismissed' && <button className="icon-btn" onClick={(e) => { e.stopPropagation(); onDismiss() }}><X size={18} /></button>}
      </div>
      <div className="row wrap">
        <span className="badge" style={{ borderColor: WP_COLOR[job.workplaceType], color: WP_COLOR[job.workplaceType] }}>{t(`workplace.${job.workplaceType}`)}</span>
        <span className="badge">{LANGUAGE_FLAGS[job.language]} {t(`language.${job.language}`)}</span>
        <span className="badge">{t(`source.${job.source}`)}</span>
        {job.isEasyApply && <span className="badge" style={{ color: 'var(--warning)' }}>⚡ {t('job.easyApply')}</span>}
        {job.applicantCount !== null && <span className="badge">{applicantsLabel(job.applicantCount, t)}</span>}
        {job.matchScore > 0 && <span className="badge">{t('job.match', { score: job.matchScore })}</span>}
        <span className="faint small" style={{ marginLeft: 'auto' }}>{relativeTime(job.postedAt ?? job.scrapedAt, t)}</span>
      </div>
    </div>
  )
}

function JobDetail({ id }: { id: number }) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const toast = useToast()
  const detail = useQuery({ queryKey: ['jobs', 'detail', id], queryFn: () => api.jobs.get(id) })
  const settings = useQuery({ queryKey: ['settings'], queryFn: () => api.settings.get() })
  const [note, setNote] = useState<string | null>(null)
  const [word, setWord] = useState<string | null>(null)
  const job = detail.data?.job

  useEffect(() => { setNote(null); setWord(null) }, [id])
  useEffect(() => {
    if (job?.status === 'new') api.jobs.update(job.id, { status: 'seen' }).then(() => qc.invalidateQueries({ queryKey: ['jobs'] }))
  }, [job?.id, job?.status, qc])

  if (detail.isLoading) return <div className="faint">{t('common.loading')}</div>
  if (!job) return <div className="danger">{detail.isError ? errorText(detail.error, t) : t('job.notFound')}</div>

  const change = async (status: JobStatus) => {
    await api.jobs.update(job.id, { status })
    qc.invalidateQueries({ queryKey: ['jobs'] })
  }
  const block = async (target: 'company' | 'title', value?: string) => {
    try {
      const r = await api.jobs.block(job.id, { target, value, action: 'hide' })
      toast(t('job.blocked', { count: r.hiddenCount }))
      qc.invalidateQueries({ queryKey: ['jobs'] })
      qc.invalidateQueries({ queryKey: ['rules'] })
    } catch (e) { toast(errorText(e, t)) }
  }
  const saveNote = async () => {
    if (note === null || note === (job.note ?? '')) return
    await api.jobs.update(job.id, { note })
    qc.invalidateQueries({ queryKey: ['jobs', 'detail', id] })
    toast(t('common.saved'))
  }

  return (
    <div className="col" style={{ gap: 16, maxWidth: 820 }}>
      <div className="col" style={{ gap: 4 }}>
        <h1>{job.title}</h1>
        <span className="muted" style={{ fontSize: 16 }}>{job.company}</span>
        <span className="faint">{job.location}</span>
      </div>
      <div className="row wrap">
        <span className="badge" style={{ borderColor: WP_COLOR[job.workplaceType], color: WP_COLOR[job.workplaceType] }}>{t(`workplace.${job.workplaceType}`)}</span>
        <span className="badge">{LANGUAGE_FLAGS[job.language]} {t(`language.${job.language}`)}</span>
        <span className="badge">{t(`status.${job.status}`)}</span>
        {job.applicantCount !== null && <span className="badge">{applicantsLabel(job.applicantCount, t)}</span>}
        {job.matchScore > 0 && <span className="badge">{t('job.match', { score: job.matchScore })}</span>}
        {job.employmentType && <span className="badge">{job.employmentType}</span>}
        {job.postedAt && <span className="faint small">{t('job.posted', { time: relativeTime(job.postedAt, t) })}</span>}
      </div>
      {job.duplicateOfJobId && <span className="faint small">↺ {t('job.duplicate')}</span>}
      <div className="row wrap">
        <button className="btn" onClick={() => bridge.openUrl(job.url)}><ExternalLink size={15} />{t(`source.${job.source}`)}</button>
        <button className="btn secondary" onClick={() => change(job.status === 'saved' ? 'seen' : 'saved')}>{job.status === 'saved' ? <BookmarkCheck size={15} /> : <Bookmark size={15} />}{job.status === 'saved' ? t('job.unsave') : t('job.save')}</button>
        <button className="btn secondary" disabled={job.status === 'applied'} onClick={() => change('applied')}><CheckCircle2 size={15} />{t('job.markApplied')}</button>
        {job.status === 'dismissed' || job.status === 'hidden'
          ? <button className="btn secondary" onClick={() => change('new')}><RotateCcw size={15} />{t('job.restore')}</button>
          : <button className="btn secondary" onClick={() => change('dismissed')}><X size={15} />{t('job.dismiss')}</button>}
      </div>
      <TextArea label={t('job.note')} placeholder={t('job.notePlaceholder')} value={note ?? job.note ?? ''} onChange={(e) => setNote(e.target.value)} onBlur={saveNote} />
      <Section title={t('job.description')}>
        <div className="card description"><Highlighted text={detail.data!.description} keywords={settings.data?.highlightKeywords ?? []} /></div>
      </Section>
      <div className="row wrap">
        <button className="btn danger sm" onClick={() => confirm(t('job.blockCompanyConfirm', { company: job.company })) && block('company')}><Ban size={14} />{t('job.blockCompany')}</button>
        {word === null
          ? <button className="btn danger sm" onClick={() => setWord('')}>{t('job.blockWord')}</button>
          : (
            <div className="row">
              <input className="input" autoFocus placeholder={t('job.blockWordPrompt')} value={word} onChange={(e) => setWord(e.target.value)}
                onKeyDown={(e) => { if (e.key === 'Enter' && word.trim()) { block('title', word.trim()); setWord(null) } if (e.key === 'Escape') setWord(null) }} />
              <button className="btn sm" disabled={!word.trim()} onClick={() => { block('title', word.trim()); setWord(null) }}>{t('common.confirm')}</button>
              <button className="btn ghost sm" onClick={() => setWord(null)}>{t('common.cancel')}</button>
            </div>
          )}
      </div>
    </div>
  )
}
