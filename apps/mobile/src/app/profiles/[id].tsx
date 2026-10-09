import { JOB_LANGUAGES, JOB_SOURCES, WORKPLACE_TYPES, type ProfileInput } from '@jobnator/shared'
import { useQueryClient } from '@tanstack/react-query'
import { Stack, useLocalSearchParams, useRouter } from 'expo-router'
import { Play } from 'lucide-react-native'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Alert } from 'react-native'
import { Body, Button, ChipGroup, Field, Row, Screen, Section, ToggleRow } from '@/components/ui'
import { qk, useProfiles, useTriggerScrape } from '@/lib/queries'
import { errorMessage, useApi } from '@/lib/session'
import { useTheme } from '@/lib/theme'
import { toast } from '@/lib/toast'

const EMPTY: ProfileInput = {
  name: '', keywords: '', location: 'Brazil', workplaceTypes: ['remote'], sources: ['linkedIn'], titleMustContain: [],
  acceptedLanguages: [], maxApplicants: 200, maxPages: 2, intervalMinutes: 30, enabled: true,
}

export default function ProfileEditor() {
  const { id } = useLocalSearchParams<{ id: string }>()
  const isNew = id === 'new'
  const api = useApi()
  const qc = useQueryClient()
  const router = useRouter()
  const c = useTheme()
  const { t } = useTranslation()
  const profiles = useProfiles()
  const trigger = useTriggerScrape()

  const [form, setForm] = useState<ProfileInput>(EMPTY)
  const [titleTerms, setTitleTerms] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const p = profiles.data?.find((x) => x.id === Number(id))
    if (p) {
      setForm(p)
      setTitleTerms(p.titleMustContain.join(', '))
    }
  }, [profiles.data, id])

  const set = <K extends keyof ProfileInput>(key: K, value: ProfileInput[K]) => setForm((f) => ({ ...f, [key]: value }))
  const num = (v: string) => (v.trim() === '' ? null : Math.max(0, parseInt(v, 10) || 0))

  async function save() {
    setBusy(true)
    const body = { ...form, titleMustContain: titleTerms.split(',').map((s) => s.trim()).filter(Boolean) }
    try {
      if (isNew) await api.profiles.create(body)
      else await api.profiles.update(Number(id), body)
      qc.invalidateQueries({ queryKey: qk.profiles })
      router.back()
    } catch (e) {
      setError(errorMessage(e, t))
    } finally {
      setBusy(false)
    }
  }

  function remove() {
    Alert.alert(t('profiles.deleteConfirm'), form.name, [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: t('common.delete'), style: 'destructive',
        onPress: async () => {
          await api.profiles.remove(Number(id))
          qc.invalidateQueries({ queryKey: qk.profiles })
          qc.invalidateQueries({ queryKey: qk.rules })
          router.back()
        },
      },
    ])
  }

  return (
    <Screen>
      <Stack.Screen options={{ title: isNew ? t('profiles.add') : t('profiles.edit') }} />
      <Field label={t('profiles.name')} value={form.name} onChangeText={(v) => set('name', v)} />
      <Field label={t('profiles.keywords')} hint={t('profiles.keywordsHelp')} value={form.keywords} onChangeText={(v) => set('keywords', v)} autoCapitalize="none" />
      <Field label={t('profiles.location')} value={form.location} onChangeText={(v) => set('location', v)} />
      <Section title={t('profiles.sources')} hint={t('profiles.sourcesHelp')}>
        <ChipGroup options={JOB_SOURCES} value={form.sources} onChange={(v) => set('sources', v)} label={(v) => t(`source.${v}`)} />
      </Section>
      <Section title={t('profiles.workplaceTypes')}>
        <ChipGroup options={WORKPLACE_TYPES} value={form.workplaceTypes} onChange={(v) => set('workplaceTypes', v)} label={(v) => t(`workplace.${v}`)} />
      </Section>
      <Section title={t('profiles.acceptedLanguages')} hint={t('profiles.acceptedLanguagesHelp')}>
        <ChipGroup options={JOB_LANGUAGES} value={form.acceptedLanguages} onChange={(v) => set('acceptedLanguages', v)} label={(v) => t(`language.${v}`)} />
      </Section>
      <Field label={t('profiles.titleMustContain')} hint={t('profiles.titleMustContainHelp')} value={titleTerms} onChangeText={setTitleTerms} autoCapitalize="none" />
      <Field label={t('profiles.maxApplicants')} hint={t('profiles.maxApplicantsHelp')} value={form.maxApplicants?.toString() ?? ''} onChangeText={(v) => set('maxApplicants', num(v))} keyboardType="number-pad" />
      <Row>
        <Row style={{ flex: 1 }}><Field label={t('profiles.interval')} value={String(form.intervalMinutes)} onChangeText={(v) => set('intervalMinutes', num(v) ?? 30)} keyboardType="number-pad" /></Row>
        <Row style={{ flex: 1 }}><Field label={t('profiles.maxPages')} value={String(form.maxPages)} onChangeText={(v) => set('maxPages', num(v) ?? 1)} keyboardType="number-pad" /></Row>
      </Row>
      <ToggleRow label={t('profiles.enabled')} value={form.enabled} onChange={(v) => set('enabled', v)} />

      {error && <Body style={{ color: c.danger }}>{error}</Body>}
      <Button label={t('common.save')} onPress={save} loading={busy} disabled={!form.name.trim() || !form.keywords.trim()} />
      {!isNew && (
        <Row style={{ justifyContent: 'space-between' }}>
          <Button compact kind="secondary" label={t('profiles.runNow')} icon={<Play size={16} color={c.text} />}
            onPress={() => trigger.mutate(Number(id), { onSuccess: () => toast(t('jobs.scrapeQueued')) })} />
          <Button compact kind="danger" label={t('common.delete')} onPress={remove} />
        </Row>
      )}
    </Screen>
  )
}
