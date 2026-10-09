import { applicantsLabel, LANGUAGE_FLAGS, relativeTime, type JobStatus } from '@jobnator/shared'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Stack, useLocalSearchParams } from 'expo-router'
import { Ban, Bookmark, BookmarkCheck, CheckCircle2, ExternalLink, RotateCcw, Type, X } from 'lucide-react-native'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Alert, Linking, Modal, Text, View } from 'react-native'
import { HighlightedText } from '@/components/HighlightedText'
import { Badge, Body, Button, Card, Empty, Field, Loading, Row, Screen, Section } from '@/components/ui'
import { qk, useSetJobStatus, useSettings } from '@/lib/queries'
import { errorMessage, useApi } from '@/lib/session'
import { radius, space, useTheme } from '@/lib/theme'
import { toast } from '@/lib/toast'

export default function JobDetail() {
  const { id } = useLocalSearchParams<{ id: string }>()
  const jobId = Number(id)
  const api = useApi()
  const c = useTheme()
  const qc = useQueryClient()
  const { t } = useTranslation()
  const settings = useSettings()
  const setStatus = useSetJobStatus()
  const detail = useQuery({ queryKey: qk.job(jobId), queryFn: () => api.jobs.get(jobId) })

  const [note, setNote] = useState<string | null>(null)
  const [wordPrompt, setWordPrompt] = useState(false)
  const [word, setWord] = useState('')
  const markedSeen = useRef(false)

  const job = detail.data?.job

  // Opening a new job marks it as seen.
  useEffect(() => {
    if (job?.status === 'new' && !markedSeen.current) {
      markedSeen.current = true
      setStatus.mutate({ id: job.id, status: 'seen' })
    }
  }, [job, setStatus])

  if (detail.isLoading) return <Loading />
  if (!job) return <Screen><Empty title={detail.isError ? errorMessage(detail.error, t) : t('job.notFound')} /></Screen>

  const change = (status: JobStatus) => setStatus.mutate({ id: job.id, status })

  async function saveNote() {
    if (note === null || note === (job!.note ?? '')) return
    await api.jobs.update(job!.id, { note })
    qc.invalidateQueries({ queryKey: qk.job(job!.id) })
    toast(t('common.saved'))
  }

  async function block(target: 'company' | 'title', value?: string) {
    try {
      const r = await api.jobs.block(job!.id, { target, value, action: 'hide' })
      toast(t('job.blocked', { count: r.hiddenCount }))
      qc.invalidateQueries({ queryKey: qk.jobs })
      qc.invalidateQueries({ queryKey: qk.rules })
    } catch (e) {
      toast(errorMessage(e, t))
    }
  }

  const workplaceColor = { remote: c.success, hybrid: c.warning, onSite: c.danger, unknown: c.faint }[job.workplaceType]
  const saved = job.status === 'saved'

  return (
    <Screen>
      <Stack.Screen options={{ title: t(`source.${job.source}`) }} />

      <View style={{ gap: space.sm }}>
        <Text style={{ color: c.text, fontSize: 22, fontWeight: '800' }}>{job.title}</Text>
        <Text style={{ color: c.muted, fontSize: 16 }}>{job.company}</Text>
        <Text style={{ color: c.faint, fontSize: 14 }}>{job.location}</Text>
        <Row wrap>
          <Badge label={t(`workplace.${job.workplaceType}`)} color={workplaceColor} />
          <Badge label={`${LANGUAGE_FLAGS[job.language]} ${t(`language.${job.language}`)}`} />
          <Badge label={t(`status.${job.status}`)} color={c.primary} />
          {job.isEasyApply && <Badge label={`⚡ ${t('job.easyApply')}`} color={c.warning} />}
          {job.applicantCount !== null && <Badge label={applicantsLabel(job.applicantCount, t)} />}
          {job.matchScore > 0 && <Badge label={t('job.match', { score: job.matchScore })} color={job.matchScore >= 60 ? c.success : undefined} />}
          {job.employmentType ? <Badge label={job.employmentType} /> : null}
        </Row>
        {job.postedAt && <Body muted small>{t('job.posted', { time: relativeTime(job.postedAt, t) })}</Body>}
        {job.duplicateOfJobId && <Body muted small>↺ {t('job.duplicate')}</Body>}
        {job.hiddenByRuleId && <Body muted small>🚫 {t('job.hiddenByRule')}</Body>}
      </View>

      <Button label={t('job.openLinkedIn').replace('LinkedIn', t(`source.${job.source}`))} onPress={() => Linking.openURL(job.url)} icon={<ExternalLink size={18} color={c.primaryText} />} />

      <Row wrap>
        <Button compact kind="secondary" label={saved ? t('job.unsave') : t('job.save')} onPress={() => change(saved ? 'seen' : 'saved')}
          icon={saved ? <BookmarkCheck size={16} color={c.primary} /> : <Bookmark size={16} color={c.text} />} />
        <Button compact kind="secondary" label={t('job.markApplied')} onPress={() => change('applied')} disabled={job.status === 'applied'}
          icon={<CheckCircle2 size={16} color={c.success} />} />
        {job.status === 'dismissed' || job.status === 'hidden' ? (
          <Button compact kind="secondary" label={t('job.restore')} onPress={() => change('new')} icon={<RotateCcw size={16} color={c.text} />} />
        ) : (
          <Button compact kind="secondary" label={t('job.dismiss')} onPress={() => change('dismissed')} icon={<X size={16} color={c.danger} />} />
        )}
      </Row>

      <Section title={t('job.note')}>
        <Field label="" value={note ?? job.note ?? ''} onChangeText={setNote} onBlur={saveNote} placeholder={t('job.notePlaceholder')} multiline />
      </Section>

      <Section title={t('job.description')}>
        <Card>
          <HighlightedText text={detail.data!.description} keywords={settings.data?.highlightKeywords ?? []} />
        </Card>
      </Section>

      <Row wrap>
        <Button compact kind="danger" label={t('job.blockCompany')} icon={<Ban size={16} color={c.danger} />}
          onPress={() => Alert.alert(t('job.blockCompany'), t('job.blockCompanyConfirm', { company: job.company }), [
            { text: t('common.cancel'), style: 'cancel' },
            { text: t('common.confirm'), style: 'destructive', onPress: () => block('company') },
          ])} />
        <Button compact kind="danger" label={t('job.blockWord')} icon={<Type size={16} color={c.danger} />} onPress={() => setWordPrompt(true)} />
      </Row>

      <Modal visible={wordPrompt} transparent animationType="fade" onRequestClose={() => setWordPrompt(false)}>
        <View style={{ flex: 1, backgroundColor: '#000a', justifyContent: 'center', padding: space.xl }}>
          <View style={{ backgroundColor: c.card, borderRadius: radius.lg, padding: space.lg, gap: space.md }}>
            <Text style={{ color: c.text, fontSize: 17, fontWeight: '700' }}>{t('job.blockWord')}</Text>
            <Body muted small>{t('job.blockWordPrompt')}</Body>
            <Field label={t('rules.value')} value={word} onChangeText={setWord} autoFocus autoCapitalize="none" placeholder={job.title.split(' ')[0]} />
            <Row style={{ justifyContent: 'flex-end' }}>
              <Button compact kind="ghost" label={t('common.cancel')} onPress={() => setWordPrompt(false)} />
              <Button compact label={t('common.confirm')} disabled={!word.trim()} onPress={() => { setWordPrompt(false); block('title', word.trim()); setWord('') }} />
            </Row>
          </View>
        </View>
      </Modal>
    </Screen>
  )
}
