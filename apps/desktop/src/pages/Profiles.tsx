import { JOB_LANGUAGES, JOB_SOURCES, WORKPLACE_TYPES, type Profile, type ProfileInput } from '@jobnator/shared'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Play, Plus } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../bridge'
import { ChipGroup, errorText, Field, Section, Toggle, useToast } from '../components/ui'

const EMPTY: ProfileInput = {
  name: '', keywords: '', location: 'Brazil', workplaceTypes: ['remote'], sources: ['linkedIn'], titleMustContain: [],
  acceptedLanguages: [], maxApplicants: 200, maxPages: 2, intervalMinutes: 30, enabled: true,
}

export default function ProfilesPage() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const toast = useToast()
  const profiles = useQuery({ queryKey: ['profiles'], queryFn: () => api.profiles.list() })
  const [editing, setEditing] = useState<{ id: number | null; form: ProfileInput; titles: string } | null>(null)

  const edit = (p: Profile | null) => setEditing(p ? { id: p.id, form: p, titles: p.titleMustContain.join(', ') } : { id: null, form: EMPTY, titles: '' })
  const set = <K extends keyof ProfileInput>(k: K, v: ProfileInput[K]) => setEditing((e) => e && { ...e, form: { ...e.form, [k]: v } })
  const num = (v: string) => (v.trim() === '' ? null : Math.max(0, parseInt(v, 10) || 0))

  async function save() {
    if (!editing) return
    const body = { ...editing.form, titleMustContain: editing.titles.split(',').map((s) => s.trim()).filter(Boolean) }
    try {
      if (editing.id) await api.profiles.update(editing.id, body)
      else await api.profiles.create(body)
      setEditing(null)
      qc.invalidateQueries({ queryKey: ['profiles'] })
    } catch (e) { toast(errorText(e, t)) }
  }
  async function remove(id: number) {
    if (!confirm(t('profiles.deleteConfirm'))) return
    await api.profiles.remove(id)
    setEditing(null)
    qc.invalidateQueries({ queryKey: ['profiles'] })
  }

  return (
    <div className="page">
      <div className="row between">
        <div><h1>{t('profiles.title')}</h1><span className="muted">{t('profiles.subtitle')}</span></div>
        <button className="btn" onClick={() => edit(null)}><Plus size={16} />{t('profiles.add')}</button>
      </div>

      {editing && (
        <div className="card">
          <b>{editing.id ? t('profiles.edit') : t('profiles.add')}</b>
          <div className="grid2">
            <Field label={t('profiles.name')} value={editing.form.name} onChange={(e) => set('name', e.target.value)} />
            <Field label={t('profiles.location')} value={editing.form.location} onChange={(e) => set('location', e.target.value)} />
          </div>
          <Field label={t('profiles.keywords')} hint={t('profiles.keywordsHelp')} value={editing.form.keywords} onChange={(e) => set('keywords', e.target.value)} />
          <Section title={t('profiles.sources')} hint={t('profiles.sourcesHelp')}><ChipGroup options={JOB_SOURCES} value={editing.form.sources} onChange={(v) => set('sources', v)} label={(v) => t(`source.${v}`)} /></Section>
          <Section title={t('profiles.workplaceTypes')}><ChipGroup options={WORKPLACE_TYPES} value={editing.form.workplaceTypes} onChange={(v) => set('workplaceTypes', v)} label={(v) => t(`workplace.${v}`)} /></Section>
          <Section title={t('profiles.acceptedLanguages')} hint={t('profiles.acceptedLanguagesHelp')}><ChipGroup options={JOB_LANGUAGES} value={editing.form.acceptedLanguages} onChange={(v) => set('acceptedLanguages', v)} label={(v) => t(`language.${v}`)} /></Section>
          <Field label={t('profiles.titleMustContain')} hint={t('profiles.titleMustContainHelp')} value={editing.titles} onChange={(e) => setEditing({ ...editing, titles: e.target.value })} />
          <div className="grid2">
            <Field label={t('profiles.maxApplicants')} hint={t('profiles.maxApplicantsHelp')} value={editing.form.maxApplicants ?? ''} onChange={(e) => set('maxApplicants', num(e.target.value))} />
            <Field label={t('profiles.interval')} value={editing.form.intervalMinutes} onChange={(e) => set('intervalMinutes', num(e.target.value) ?? 30)} />
            <Field label={t('profiles.maxPages')} value={editing.form.maxPages} onChange={(e) => set('maxPages', num(e.target.value) ?? 1)} />
          </div>
          <Toggle label={t('profiles.enabled')} checked={editing.form.enabled} onChange={(v) => set('enabled', v)} />
          <div className="row">
            <button className="btn" disabled={!editing.form.name.trim() || !editing.form.keywords.trim()} onClick={save}>{t('common.save')}</button>
            <button className="btn ghost" onClick={() => setEditing(null)}>{t('common.cancel')}</button>
            {editing.id && <button className="btn danger sm" style={{ marginLeft: 'auto' }} onClick={() => remove(editing.id!)}>{t('common.delete')}</button>}
          </div>
        </div>
      )}

      {profiles.data?.length === 0 && <div className="empty">{t('profiles.empty')}</div>}
      {profiles.data?.map((p) => (
        <div key={p.id} className={`card clickable${p.enabled ? '' : ' dim'}`} onClick={() => edit(p)}>
          <div className="row between">
            <b>{p.name}</b>
            <button className="btn secondary sm" onClick={(e) => { e.stopPropagation(); api.scraper.trigger(p.id).then(() => toast(t('jobs.scrapeQueued'))) }}><Play size={14} />{t('profiles.runNow')}</button>
          </div>
          <span className="muted small">{p.keywords} · {p.location}</span>
          <div className="row wrap">
            {p.sources.map((s) => <span key={s} className="badge" style={{ color: 'var(--primary)', borderColor: 'var(--primary)' }}>{t(`source.${s}`)}</span>)}
            {p.workplaceTypes.map((w) => <span key={w} className="badge">{t(`workplace.${w}`)}</span>)}
            <span className="badge">{t('profiles.every', { count: p.intervalMinutes })}</span>
          </div>
        </div>
      ))}
    </div>
  )
}
