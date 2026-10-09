import { RULE_ACTIONS, RULE_MATCH_TYPES, RULE_TARGETS, type RuleInput, type RuleTestResult } from '@jobnator/shared'
import { useQueryClient } from '@tanstack/react-query'
import { Stack, useLocalSearchParams, useRouter } from 'expo-router'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Alert } from 'react-native'
import { Body, Button, Card, ChipGroup, Field, Row, Screen, Section, ToggleRow } from '@/components/ui'
import { qk, useProfiles, useRules } from '@/lib/queries'
import { errorMessage, useApi } from '@/lib/session'
import { useTheme } from '@/lib/theme'

const EMPTY: RuleInput = { target: 'company', matchType: 'contains', value: '', action: 'hide', profileId: null, enabled: true }

export default function RuleEditor() {
  const { id } = useLocalSearchParams<{ id: string }>()
  const isNew = id === 'new'
  const api = useApi()
  const qc = useQueryClient()
  const router = useRouter()
  const c = useTheme()
  const { t } = useTranslation()
  const rules = useRules()
  const profiles = useProfiles()

  const [form, setForm] = useState<RuleInput>(EMPTY)
  const [test, setTest] = useState<RuleTestResult | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const existing = rules.data?.find((r) => r.id === Number(id))
    if (existing) setForm(existing)
  }, [rules.data, id])

  const set = <K extends keyof RuleInput>(key: K, value: RuleInput[K]) => {
    setForm((f) => ({ ...f, [key]: value }))
    setTest(null)
  }

  async function runTest() {
    try {
      setTest(await api.rules.test({ target: form.target, matchType: form.matchType, value: form.value }))
      setError(null)
    } catch (e) {
      setError(errorMessage(e, t))
    }
  }

  async function save() {
    setBusy(true)
    try {
      if (isNew) await api.rules.create(form)
      else await api.rules.update(Number(id), form)
      qc.invalidateQueries({ queryKey: qk.rules })
      qc.invalidateQueries({ queryKey: qk.jobs })
      router.back()
    } catch (e) {
      setError(errorMessage(e, t))
    } finally {
      setBusy(false)
    }
  }

  function remove() {
    Alert.alert(t('rules.deleteConfirm'), form.value, [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: t('common.delete'), style: 'destructive',
        onPress: async () => {
          await api.rules.remove(Number(id))
          qc.invalidateQueries({ queryKey: qk.rules })
          router.back()
        },
      },
    ])
  }

  const profileOptions = ['all', ...(profiles.data ?? []).map((p) => String(p.id))]

  return (
    <Screen>
      <Stack.Screen options={{ title: isNew ? t('rules.add') : t('rules.edit') }} />
      <Section title={t('rules.target')}>
        <ChipGroup options={RULE_TARGETS} value={[form.target]} multiple={false} onChange={([v]) => set('target', v)} label={(v) => t(`rules.targets.${v}`)} />
      </Section>
      <Section title={t('rules.matchType')}>
        <ChipGroup options={RULE_MATCH_TYPES} value={[form.matchType]} multiple={false} onChange={([v]) => set('matchType', v)} label={(v) => t(`rules.matchTypes.${v}`)} />
      </Section>
      <Field label={t('rules.value')} value={form.value} onChangeText={(v) => set('value', v)} placeholder={t('rules.valuePlaceholder')} autoCapitalize="none" autoCorrect={false} />
      <Section title={t('rules.action')} hint={t(`rules.actionHelp.${form.action}`)}>
        <ChipGroup options={RULE_ACTIONS} value={[form.action]} multiple={false} onChange={([v]) => set('action', v)} label={(v) => t(`rules.actions.${v}`)} />
      </Section>
      <Section title={t('rules.scope')}>
        <ChipGroup options={profileOptions} value={[form.profileId ? String(form.profileId) : 'all']} multiple={false}
          onChange={([v]) => set('profileId', v === 'all' ? null : Number(v))}
          label={(v) => (v === 'all' ? t('rules.global') : profiles.data?.find((p) => String(p.id) === v)?.name ?? v)} />
      </Section>
      <ToggleRow label={t('common.enabled')} value={form.enabled} onChange={(v) => set('enabled', v)} />

      <Card>
        <Button kind="secondary" compact label={t('rules.test')} onPress={runTest} disabled={!form.value.trim()} />
        {test && <Body>{t('rules.testResult', { matches: test.matches, checked: test.checked })}</Body>}
        {test?.examples.map((e) => <Body key={e} muted small>• {e}</Body>)}
      </Card>

      {error && <Body style={{ color: c.danger }}>{error}</Body>}
      <Button label={t('common.save')} onPress={save} loading={busy} disabled={!form.value.trim()} />
      {!isNew && <Row style={{ justifyContent: 'center' }}><Button kind="danger" compact label={t('common.delete')} onPress={remove} /></Row>}
    </Screen>
  )
}
