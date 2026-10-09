import { RULE_ACTIONS, RULE_MATCH_TYPES, RULE_TARGETS, type Rule, type RuleInput, type RuleTestResult } from '@jobnator/shared'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Plus, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../bridge'
import { ChipGroup, errorText, Field, Section, Toggle, useToast } from '../components/ui'

const EMPTY: RuleInput = { target: 'company', matchType: 'contains', value: '', action: 'hide', profileId: null, enabled: true }

export default function RulesPage() {
  const { t } = useTranslation()
  const qc = useQueryClient()
  const toast = useToast()
  const rules = useQuery({ queryKey: ['rules'], queryFn: () => api.rules.list() })
  const profiles = useQuery({ queryKey: ['profiles'], queryFn: () => api.profiles.list() })
  const [editing, setEditing] = useState<{ id: number | null; form: RuleInput } | null>(null)
  const [test, setTest] = useState<RuleTestResult | null>(null)

  const refresh = () => { qc.invalidateQueries({ queryKey: ['rules'] }); qc.invalidateQueries({ queryKey: ['jobs'] }) }
  const set = <K extends keyof RuleInput>(k: K, v: RuleInput[K]) => { setEditing((e) => e && { ...e, form: { ...e.form, [k]: v } }); setTest(null) }

  async function save() {
    if (!editing) return
    try {
      if (editing.id) await api.rules.update(editing.id, editing.form)
      else await api.rules.create(editing.form)
      setEditing(null)
      refresh()
    } catch (e) { toast(errorText(e, t)) }
  }
  async function toggle(r: Rule) { await api.rules.update(r.id, { ...r, enabled: !r.enabled }); refresh() }
  async function remove(r: Rule) { if (confirm(`${t('rules.deleteConfirm')}\n${r.value}`)) { await api.rules.remove(r.id); refresh() } }
  const profileName = (id: number | null) => (id ? profiles.data?.find((p) => p.id === id)?.name : null)

  return (
    <div className="page">
      <div className="row between">
        <div><h1>{t('rules.title')}</h1><span className="muted">{t('rules.subtitle')}</span></div>
        <button className="btn" onClick={() => { setEditing({ id: null, form: EMPTY }); setTest(null) }}><Plus size={16} />{t('rules.add')}</button>
      </div>

      {editing && (
        <div className="card">
          <b>{editing.id ? t('rules.edit') : t('rules.add')}</b>
          <div className="grid2">
            <Section title={t('rules.target')}><ChipGroup options={RULE_TARGETS} value={[editing.form.target]} multiple={false} onChange={([v]) => set('target', v)} label={(v) => t(`rules.targets.${v}`)} /></Section>
            <Section title={t('rules.matchType')}><ChipGroup options={RULE_MATCH_TYPES} value={[editing.form.matchType]} multiple={false} onChange={([v]) => set('matchType', v)} label={(v) => t(`rules.matchTypes.${v}`)} /></Section>
          </div>
          <Field label={t('rules.value')} value={editing.form.value} onChange={(e) => set('value', e.target.value)} placeholder={t('rules.valuePlaceholder')} />
          <Section title={t('rules.action')} hint={t(`rules.actionHelp.${editing.form.action}`)}>
            <ChipGroup options={RULE_ACTIONS} value={[editing.form.action]} multiple={false} onChange={([v]) => set('action', v)} label={(v) => t(`rules.actions.${v}`)} />
          </Section>
          <Section title={t('rules.scope')}>
            <ChipGroup options={['all', ...(profiles.data ?? []).map((p) => String(p.id))]} value={[editing.form.profileId ? String(editing.form.profileId) : 'all']} multiple={false}
              onChange={([v]) => set('profileId', v === 'all' ? null : Number(v))} label={(v) => (v === 'all' ? t('rules.global') : profileName(Number(v)) ?? v)} />
          </Section>
          <Toggle label={t('common.enabled')} checked={editing.form.enabled} onChange={(v) => set('enabled', v)} />
          <div className="row">
            <button className="btn secondary sm" disabled={!editing.form.value.trim()}
              onClick={async () => { try { setTest(await api.rules.test(editing.form)) } catch (e) { toast(errorText(e, t)) } }}>{t('rules.test')}</button>
            {test && <span>{t('rules.testResult', { matches: test.matches, checked: test.checked })}</span>}
          </div>
          {test?.examples.map((e) => <span key={e} className="muted small">• {e}</span>)}
          <div className="row">
            <button className="btn" disabled={!editing.form.value.trim()} onClick={save}>{t('common.save')}</button>
            <button className="btn ghost" onClick={() => setEditing(null)}>{t('common.cancel')}</button>
          </div>
        </div>
      )}

      {rules.data?.length === 0 && <div className="empty">{t('rules.empty')}</div>}
      {RULE_ACTIONS.map((action) => {
        const items = (rules.data ?? []).filter((r) => r.action === action)
        if (!items.length) return null
        return (
          <Section key={action} title={t(`rules.sections.${action}`)}>
            <div className="card" style={{ gap: 0, padding: 0 }}>
              {items.map((r, i) => (
                <div key={r.id} className="row" style={{ padding: '10px 16px', borderTop: i ? '1px solid var(--border)' : undefined, opacity: r.enabled ? 1 : 0.5 }}>
                  <div className="grow col" style={{ gap: 0, cursor: 'pointer' }} onClick={() => { setEditing({ id: r.id, form: r }); setTest(null) }}>
                    <b>{r.value}</b>
                    <span className="faint small">{t(`rules.targets.${r.target}`)} · {t(`rules.matchTypes.${r.matchType}`)}{profileName(r.profileId) ? ` · ${profileName(r.profileId)}` : ''} · {t('rules.hits', { count: r.hitCount })}</span>
                  </div>
                  <input type="checkbox" checked={r.enabled} onChange={() => toggle(r)} />
                  <button className="icon-btn" onClick={() => remove(r)}><Trash2 size={16} /></button>
                </div>
              ))}
            </div>
          </Section>
        )
      })}
    </div>
  )
}
