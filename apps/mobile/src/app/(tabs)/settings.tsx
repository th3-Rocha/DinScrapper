import {
  APP_LANGUAGES, JOB_LANGUAGES, JOB_SOURCES, WORKPLACE_TYPES, type Backup, type NotificationMode, type Settings,
} from '@jobnator/shared'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import * as Clipboard from 'expo-clipboard'
import { getCalendars } from 'expo-localization'
import { useRouter } from 'expo-router'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Alert, Modal, Share, Text, View } from 'react-native'
import { Body, Button, Card, ChipGroup, Field, Loading, Row, Screen, Section, ToggleRow } from '@/components/ui'
import { currentLanguage, setAppLanguage } from '@/lib/i18n'
import { registerForPush, savedDeviceId } from '@/lib/push'
import { qk, useSettings } from '@/lib/queries'
import { errorMessage, useApi, useSession } from '@/lib/session'
import { radius, space, useTheme } from '@/lib/theme'
import { toast } from '@/lib/toast'

const MODES: NotificationMode[] = ['perJob', 'digest']
const csv = (list: string[]) => list.join(', ')
const parseCsv = (s: string) => s.split(',').map((x) => x.trim()).filter(Boolean)

export default function SettingsScreen() {
  const c = useTheme()
  const api = useApi()
  const qc = useQueryClient()
  const router = useRouter()
  const { t } = useTranslation()
  const { session, disconnect } = useSession()
  const settings = useSettings()
  const ping = useQuery({ queryKey: ['ping'], queryFn: api.ping })

  const [form, setForm] = useState<Settings | null>(null)
  const [keywords, setKeywords] = useState('')
  const [dirty, setDirty] = useState(false)
  const [saving, setSaving] = useState(false)
  const [deviceId, setDeviceId] = useState<number | null>(null)
  const [pushOn, setPushOn] = useState(true)
  const [importOpen, setImportOpen] = useState(false)
  const [importText, setImportText] = useState('')

  useEffect(() => {
    if (settings.data && !dirty) {
      setForm(settings.data)
      setKeywords(csv(settings.data.highlightKeywords))
    }
  }, [settings.data, dirty])

  useEffect(() => {
    savedDeviceId().then(async (id) => {
      setDeviceId(id)
      if (id) {
        const device = (await api.devices.list()).find((d) => d.id === id)
        if (device) setPushOn(device.notificationsEnabled)
      }
    })
  }, [api])

  if (!form) return <Loading />

  const set = <K extends keyof Settings>(key: K, value: Settings[K]) => {
    setForm({ ...form, [key]: value })
    setDirty(true)
  }
  const num = (v: string) => (v.trim() === '' ? null : Math.max(0, parseInt(v, 10) || 0))

  async function save() {
    setSaving(true)
    try {
      const saved = await api.settings.update({ ...form!, highlightKeywords: parseCsv(keywords) })
      qc.setQueryData(qk.settings, saved)
      setDirty(false)
      toast(t('common.saved'))
    } catch (e) {
      toast(errorMessage(e, t))
    } finally {
      setSaving(false)
    }
  }

  // Applies immediately (no Save button): pausing is an on/off switch, not a form field.
  async function togglePause(paused: boolean) {
    try {
      const saved = await api.settings.update({ ...(settings.data ?? form!), scraperPaused: paused })
      qc.setQueryData(qk.settings, saved)
      setForm((f) => (f ? { ...f, scraperPaused: saved.scraperPaused } : f))
      qc.invalidateQueries({ queryKey: qk.status })
    } catch (e) {
      toast(errorMessage(e, t))
    }
  }

  async function changeLanguage(language: (typeof APP_LANGUAGES)[number]) {
    await setAppLanguage(language)
    if (deviceId) api.devices.update(deviceId, { language }).catch(() => undefined)
    set('language', language)
  }

  async function togglePush(enabled: boolean) {
    setPushOn(enabled)
    const r = await registerForPush(api, currentLanguage(), enabled)
    if (r.ok) setDeviceId(r.deviceId)
    else if (r.reason === 'denied') toast(t('settings.pushPermissionDenied'))
  }

  async function testPush() {
    let id = deviceId
    if (!id) {
      const r = await registerForPush(api, currentLanguage())
      if (!r.ok) return toast(r.reason === 'denied' ? t('settings.pushPermissionDenied') : t('errors.generic'))
      id = r.deviceId
      setDeviceId(id)
    }
    try {
      await api.devices.test(id)
      toast(t('settings.testSent'))
    } catch (e) {
      toast(errorMessage(e, t))
    }
  }

  function deleteJobs() {
    const run = async (everything: boolean) => {
      try {
        const r = everything ? await api.jobs.clearAll() : await api.jobs.clear()
        toast(t('settings.deleted', { count: r.deleted }))
        qc.invalidateQueries({ queryKey: qk.jobs })
        qc.invalidateQueries({ queryKey: qk.stats })
      } catch (e) {
        toast(errorMessage(e, t))
      }
    }
    Alert.alert(t('settings.deleteJobs'), t('settings.deleteConfirm'), [
      { text: t('common.cancel'), style: 'cancel' },
      { text: t('settings.deleteKeepSaved'), onPress: () => run(false) },
      {
        text: t('settings.deleteEverything'), style: 'destructive',
        onPress: () => Alert.alert(t('settings.deleteEverything'), t('settings.deleteEverythingConfirm'), [
          { text: t('common.cancel'), style: 'cancel' },
          { text: t('settings.deleteEverything'), style: 'destructive', onPress: () => run(true) },
        ]),
      },
    ])
  }

  async function exportBackup() {
    const backup = await api.exportBackup()
    const json = JSON.stringify(backup, null, 2)
    await Clipboard.setStringAsync(json)
    await Share.share({ message: json, title: 'jobnator-backup.json' })
  }

  async function importBackup() {
    try {
      const r = await api.importBackup(JSON.parse(importText) as Backup)
      toast(t('settings.imported', { profiles: r.profiles, rules: r.rulesAdded }))
      setImportOpen(false)
      setImportText('')
      qc.invalidateQueries()
    } catch (e) {
      toast(e instanceof SyntaxError ? 'JSON?' : errorMessage(e, t))
    }
  }

  return (
    <Screen>
      <Section title={t('settings.appLanguage')}>
        <ChipGroup options={APP_LANGUAGES} value={[currentLanguage()]} multiple={false} onChange={([l]) => changeLanguage(l)} label={(l) => t(`appLanguage.${l}`)} />
      </Section>

      <Section title={t('settings.searching')}>
        <Card>
          <ToggleRow label={t('settings.pause')} hint={t('settings.pauseHint')} value={form.scraperPaused} onChange={togglePause} />
        </Card>
      </Section>

      <Section title={t('settings.notifications')}>
        <Card>
          <ToggleRow label={t('settings.pushEnabled')} value={pushOn} onChange={togglePush} />
          <Button compact kind="secondary" label={t('settings.testPush')} onPress={testPush} />
        </Card>
      </Section>

      <Section title={t('settings.notifyFilters')} hint={t('settings.notifyFiltersHelp')}>
        <Card style={{ gap: space.md }}>
          <Body muted small>{t('settings.notifyLanguages')}</Body>
          <ChipGroup options={JOB_LANGUAGES} value={form.notifyLanguages} onChange={(v) => set('notifyLanguages', v)} label={(v) => t(`language.${v}`)} />
          <Body muted small>{t('settings.notifyWorkplace')}</Body>
          <ChipGroup options={WORKPLACE_TYPES} value={form.notifyWorkplaceTypes} onChange={(v) => set('notifyWorkplaceTypes', v)} label={(v) => t(`workplace.${v}`)} />
          <Body muted small>{t('settings.notifySources')}</Body>
          <ChipGroup options={JOB_SOURCES} value={form.notifySources} onChange={(v) => set('notifySources', v)} label={(v) => t(`source.${v}`)} />
          <Row>
            <View style={{ flex: 1 }}><Field label={t('settings.notifyMinScore')} value={String(form.notifyMinMatchScore)} onChangeText={(v) => set('notifyMinMatchScore', Math.min(100, num(v) ?? 0))} keyboardType="number-pad" /></View>
            <View style={{ flex: 1 }}><Field label={t('settings.notifyMaxApplicants')} value={form.notifyMaxApplicants?.toString() ?? ''} onChangeText={(v) => set('notifyMaxApplicants', num(v))} keyboardType="number-pad" /></View>
          </Row>
          <ToggleRow label={t('settings.notifyEasyApplyOnly')} value={form.notifyEasyApplyOnly} onChange={(v) => set('notifyEasyApplyOnly', v)} />
          <Body muted small>{t('settings.mode')}</Body>
          <ChipGroup options={MODES} value={[form.notificationMode]} multiple={false} onChange={([v]) => set('notificationMode', v)} label={(v) => t(`settings.modes.${v}`)} />
        </Card>
      </Section>

      <Section title={t('settings.quietHours')} hint={t('settings.quietHoursHelp')}>
        <Card>
          <Row>
            <View style={{ flex: 1 }}><Field label={t('settings.quietStart')} value={form.quietHoursStart ?? ''} onChangeText={(v) => set('quietHoursStart', v || null)} placeholder="23:00" /></View>
            <View style={{ flex: 1 }}><Field label={t('settings.quietEnd')} value={form.quietHoursEnd ?? ''} onChangeText={(v) => set('quietHoursEnd', v || null)} placeholder="08:00" /></View>
          </Row>
          <Field label={t('settings.timeZone')} value={form.timeZone} onChangeText={(v) => set('timeZone', v)} autoCapitalize="none"
            placeholder={getCalendars()[0]?.timeZone ?? 'America/Sao_Paulo'} />
        </Card>
      </Section>

      <Section title={t('settings.filtering')}>
        <Card>
          <Field label={t('settings.highlightKeywords')} hint={t('settings.highlightHelp')} value={keywords} onChangeText={(v) => { setKeywords(v); setDirty(true) }} autoCapitalize="none" />
          <Row>
            <View style={{ flex: 1 }}><Field label={t('settings.retentionDays')} hint={t('settings.retentionHelp')} value={String(form.retentionDays)} onChangeText={(v) => set('retentionDays', num(v) ?? 1)} keyboardType="number-pad" /></View>
            <View style={{ flex: 1 }}><Field label={t('settings.healthThreshold')} value={String(form.healthAlertThreshold)} onChangeText={(v) => set('healthAlertThreshold', num(v) ?? 3)} keyboardType="number-pad" /></View>
          </Row>
          <Button compact kind="secondary" label={t('nav.profiles')} onPress={() => router.push('/profiles')} />
        </Card>
      </Section>

      {dirty && <Button label={t('common.save')} onPress={save} loading={saving} />}

      <Section title={t('settings.backup')} hint={t('settings.backupHelp')}>
        <Row>
          <View style={{ flex: 1 }}><Button kind="secondary" compact label={t('settings.export')} onPress={exportBackup} /></View>
          <View style={{ flex: 1 }}><Button kind="secondary" compact label={t('settings.import')} onPress={() => setImportOpen(true)} /></View>
        </Row>
      </Section>

      <Section title={t('settings.dangerZone')} hint={t('settings.deleteJobsHint')}>
        <Button kind="danger" compact label={t('settings.deleteJobs')} onPress={deleteJobs} />
      </Section>

      <Section title={t('settings.server')}>
        <Card>
          <Body muted small>{t('settings.connectedTo')}</Body>
          <Text style={{ color: c.text }} selectable>{session?.url}</Text>
          {ping.data && <Body muted small>{t('settings.version', { version: ping.data.version })}</Body>}
          <Button kind="danger" compact label={t('settings.disconnect')}
            onPress={() => Alert.alert(t('settings.disconnect'), t('settings.disconnectConfirm'), [
              { text: t('common.cancel'), style: 'cancel' },
              { text: t('settings.disconnect'), style: 'destructive', onPress: () => { qc.clear(); disconnect() } },
            ])} />
        </Card>
      </Section>

      <Modal visible={importOpen} transparent animationType="slide" onRequestClose={() => setImportOpen(false)}>
        <View style={{ flex: 1, backgroundColor: '#000a', justifyContent: 'flex-end' }}>
          <View style={{ backgroundColor: c.card, borderTopLeftRadius: radius.lg, borderTopRightRadius: radius.lg, padding: space.lg, gap: space.md }}>
            <Text style={{ color: c.text, fontSize: 17, fontWeight: '700' }}>{t('settings.import')}</Text>
            <Field label="JSON" value={importText} onChangeText={setImportText} multiline placeholder={t('settings.importPlaceholder')} autoCapitalize="none" autoCorrect={false} />
            <Row style={{ justifyContent: 'flex-end' }}>
              <Button compact kind="ghost" label={t('common.cancel')} onPress={() => setImportOpen(false)} />
              <Button compact label={t('settings.import')} onPress={importBackup} disabled={!importText.trim()} />
            </Row>
          </View>
        </View>
      </Modal>
    </Screen>
  )
}
