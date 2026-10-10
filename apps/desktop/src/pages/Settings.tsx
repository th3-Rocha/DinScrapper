import { APP_LANGUAGES, JOB_LANGUAGES, JOB_SOURCES, pickLanguage, WORKPLACE_TYPES, type Backup, type NotificationMode, type Settings } from '@jobnator/shared'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api, bridge, type Prefs } from '../bridge'
import { ChipGroup, errorText, Field, Section, TextArea, Toggle, useToast } from '../components/ui'
import i18n from '../i18n'

const MODES: NotificationMode[] = ['perJob', 'digest']
const num = (v: string) => (v.trim() === '' ? null : Math.max(0, parseInt(v, 10) || 0))

export default function SettingsPage({ prefs, onChanged }: { prefs: Prefs; onChanged: () => void }) {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const toast = useToast()
  const settings = useQuery({ queryKey: ['settings'], queryFn: () => api.settings.get() })
  const ping = useQuery({ queryKey: ['ping'], queryFn: () => api.ping() })
  const [form, setForm] = useState<Settings | null>(null)
  const [keywords, setKeywords] = useState('')
  const [dirty, setDirty] = useState(false)
  const [importText, setImportText] = useState<string | null>(null)

  useEffect(() => {
    if (settings.data && !dirty) { setForm(settings.data); setKeywords(settings.data.highlightKeywords.join(', ')) }
  }, [settings.data, dirty])

  const setPref = async (patch: Partial<Prefs>) => { await bridge.setPrefs(patch); onChanged() }
  const set = <K extends keyof Settings>(k: K, v: Settings[K]) => { setForm((f) => f && { ...f, [k]: v }); setDirty(true) }

  async function save() {
    if (!form) return
    try {
      const saved = await api.settings.update({ ...form, highlightKeywords: keywords.split(',').map((s) => s.trim()).filter(Boolean) })
      qc.setQueryData(['settings'], saved)
      setDirty(false)
      toast(t('common.saved'))
    } catch (e) { toast(errorText(e, t)) }
  }

  // Applies immediately, independent of the Save button below.
  async function togglePause(paused: boolean) {
    try {
      const saved = await api.settings.update({ ...(settings.data ?? form!), scraperPaused: paused })
      qc.setQueryData(['settings'], saved)
      setForm((f) => f && { ...f, scraperPaused: saved.scraperPaused })
      qc.invalidateQueries({ queryKey: ['scraper', 'status'] })
    } catch (e) { toast(errorText(e, t)) }
  }

  async function deleteJobs(everything: boolean) {
    if (!confirm(t(everything ? 'settings.deleteEverythingConfirm' : 'settings.deleteConfirm'))) return
    try {
      const r = everything ? await api.jobs.clearAll() : await api.jobs.clear()
      toast(t('settings.deleted', { count: r.deleted }))
      qc.invalidateQueries({ queryKey: ['jobs'] })
      qc.invalidateQueries({ queryKey: ['stats'] })
    } catch (e) { toast(errorText(e, t)) }
  }

  async function exportBackup() {
    const json = JSON.stringify(await api.exportBackup(), null, 2)
    await navigator.clipboard.writeText(json)
    const a = document.createElement('a')
    a.href = URL.createObjectURL(new Blob([json], { type: 'application/json' }))
    a.download = 'jobnator-backup.json'
    a.click()
  }

  async function importBackup() {
    try {
      const r = await api.importBackup(JSON.parse(importText ?? '') as Backup)
      toast(t('settings.imported', { profiles: r.profiles, rules: r.rulesAdded }))
      setImportText(null)
      qc.invalidateQueries()
    } catch (e) { toast(e instanceof SyntaxError ? 'JSON?' : errorText(e, t)) }
  }

  return (
    <div className="page" style={{ maxWidth: 760 }}>
      <h1>{t('settings.title')}</h1>

      <Section title={t('settings.appLanguage')}>
        <ChipGroup options={APP_LANGUAGES} value={[pickLanguage(i18n.language)]} multiple={false}
          onChange={([l]) => { i18n.changeLanguage(l); setPref({ language: l }) }} label={(l) => t(`appLanguage.${l}`)} />
      </Section>

      {form && (
        <Section title={t('settings.searching')}>
          <div className="card">
            <Toggle label={t('settings.pause')} hint={t('settings.pauseHint')} checked={form.scraperPaused} onChange={togglePause} />
          </div>
        </Section>
      )}

      <Section title="Desktop">
        <div className="card">
          <Toggle label={t('settings.pushEnabled')} checked={prefs.notify} onChange={(v) => setPref({ notify: v })} />
          <Toggle label={t('settings.autoOpen')} checked={prefs.autoOpen} onChange={(v) => setPref({ autoOpen: v })} />
          <Toggle label={t('settings.autostart')} checked={prefs.autostart} onChange={(v) => setPref({ autostart: v })} />
          <Field label={t('settings.pollInterval')} type="number" min={1} value={prefs.pollIntervalMinutes} onChange={(e) => setPref({ pollIntervalMinutes: Math.max(1, num(e.target.value) ?? 5) })} />
        </div>
      </Section>

      {form && (
        <>
          <Section title={t('settings.notifyFilters')} hint={t('settings.notifyFiltersHelp')}>
            <div className="card">
              <span className="muted small">{t('settings.notifyLanguages')}</span>
              <ChipGroup options={JOB_LANGUAGES} value={form.notifyLanguages} onChange={(v) => set('notifyLanguages', v)} label={(v) => t(`language.${v}`)} />
              <span className="muted small">{t('settings.notifyWorkplace')}</span>
              <ChipGroup options={WORKPLACE_TYPES} value={form.notifyWorkplaceTypes} onChange={(v) => set('notifyWorkplaceTypes', v)} label={(v) => t(`workplace.${v}`)} />
              <span className="muted small">{t('settings.notifySources')}</span>
              <ChipGroup options={JOB_SOURCES} value={form.notifySources} onChange={(v) => set('notifySources', v)} label={(v) => t(`source.${v}`)} />
              <div className="grid2">
                <Field label={t('settings.notifyMinScore')} type="number" min={0} max={100} value={form.notifyMinMatchScore} onChange={(e) => set('notifyMinMatchScore', Math.min(100, num(e.target.value) ?? 0))} />
                <Field label={t('settings.notifyMaxApplicants')} type="number" min={1} value={form.notifyMaxApplicants ?? ''} onChange={(e) => set('notifyMaxApplicants', num(e.target.value))} />
              </div>
              <Toggle label={t('settings.notifyEasyApplyOnly')} checked={form.notifyEasyApplyOnly} onChange={(v) => set('notifyEasyApplyOnly', v)} />
              <span className="muted small">{t('settings.mode')}</span>
              <ChipGroup options={MODES} value={[form.notificationMode]} multiple={false} onChange={([v]) => set('notificationMode', v)} label={(v) => t(`settings.modes.${v}`)} />
            </div>
          </Section>

          <Section title={t('settings.quietHours')} hint={t('settings.quietHoursHelp')}>
            <div className="card grid2">
              <Field label={t('settings.quietStart')} placeholder="23:00" value={form.quietHoursStart ?? ''} onChange={(e) => set('quietHoursStart', e.target.value || null)} />
              <Field label={t('settings.quietEnd')} placeholder="08:00" value={form.quietHoursEnd ?? ''} onChange={(e) => set('quietHoursEnd', e.target.value || null)} />
              <Field label={t('settings.timeZone')} value={form.timeZone} placeholder={Intl.DateTimeFormat().resolvedOptions().timeZone} onChange={(e) => set('timeZone', e.target.value)} />
            </div>
          </Section>

          <Section title={t('settings.filtering')}>
            <div className="card">
              <Field label={t('settings.highlightKeywords')} hint={t('settings.highlightHelp')} value={keywords} onChange={(e) => { setKeywords(e.target.value); setDirty(true) }} />
              <div className="grid2">
                <Field label={t('settings.retentionDays')} hint={t('settings.retentionHelp')} type="number" min={1} value={form.retentionDays} onChange={(e) => set('retentionDays', num(e.target.value) ?? 1)} />
                <Field label={t('settings.healthThreshold')} type="number" min={1} value={form.healthAlertThreshold} onChange={(e) => set('healthAlertThreshold', num(e.target.value) ?? 3)} />
              </div>
            </div>
          </Section>
          {dirty && <button className="btn" onClick={save}>{t('common.save')}</button>}
        </>
      )}

      <Section title={t('settings.backup')} hint={t('settings.backupHelp')}>
        <div className="row">
          <button className="btn secondary" onClick={exportBackup}>{t('settings.export')}</button>
          <button className="btn secondary" onClick={() => setImportText('')}>{t('settings.import')}</button>
        </div>
        {importText !== null && (
          <div className="card">
            <TextArea label="JSON" placeholder={t('settings.importPlaceholder')} value={importText} onChange={(e) => setImportText(e.target.value)} />
            <div className="row"><button className="btn" disabled={!importText.trim()} onClick={importBackup}>{t('settings.import')}</button><button className="btn ghost" onClick={() => setImportText(null)}>{t('common.cancel')}</button></div>
          </div>
        )}
      </Section>

      <Section title={t('settings.dangerZone')} hint={t('settings.deleteJobsHint')}>
        <div className="row wrap">
          <button className="btn danger sm" onClick={() => deleteJobs(false)}>{t('settings.deleteKeepSaved')}</button>
          <button className="btn danger sm" onClick={() => deleteJobs(true)}>{t('settings.deleteEverything')}</button>
        </div>
      </Section>

      <Section title={t('settings.server')}>
        <div className="card">
          <span className="muted small">{t('settings.connectedTo')}</span>
          <span>{prefs.serverUrl}</span>
          {ping.data && <span className="muted small">{t('settings.version', { version: ping.data.version })}</span>}
          <button className="btn danger sm" style={{ alignSelf: 'flex-start' }} onClick={async () => { if (confirm(t('settings.disconnectConfirm'))) { await bridge.disconnect(); qc.clear(); onChanged() } }}>{t('settings.disconnect')}</button>
        </div>
      </Section>
    </div>
  )
}
