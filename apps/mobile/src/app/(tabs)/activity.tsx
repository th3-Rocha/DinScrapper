import { relativeTime, timeUntil, type ScrapeRun } from '@jobnator/shared'
import { useQuery } from '@tanstack/react-query'
import { Play } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { ActivityIndicator, RefreshControl, ScrollView, Text, View } from 'react-native'
import { Badge, Body, Button, Card, Empty, ErrorBox, Row, Section } from '@/components/ui'
import { qk, useRules, useTriggerScrape } from '@/lib/queries'
import { errorMessage, useApi } from '@/lib/session'
import { radius, space, useTheme, type Palette } from '@/lib/theme'
import { toast } from '@/lib/toast'

function statusColor(run: ScrapeRun, c: Palette) {
  if (run.status === 'ok') return run.parseErrors > 0 ? c.warning : c.success
  if (run.status === 'running') return c.primary
  if (run.status === 'empty') return c.faint
  return c.danger
}

export default function ActivityScreen() {
  const c = useTheme()
  const api = useApi()
  const { t } = useTranslation()
  const trigger = useTriggerScrape()
  const rules = useRules()

  const status = useQuery({ queryKey: qk.status, queryFn: api.scraper.status, refetchInterval: (q) => (q.state.data?.isRunning ? 5000 : 30000) })
  const stats = useQuery({ queryKey: qk.stats, queryFn: api.stats })
  const runs = useQuery({ queryKey: qk.runs, queryFn: () => api.scraper.runs(30), refetchInterval: status.data?.isRunning ? 5000 : false })

  const reasonLabel = (key: string) => {
    const m = /^rule:(\d+)(:hidden)?$/.exec(key)
    if (m) {
      const name = rules.data?.find((r) => r.id === Number(m[1]))?.value ?? `#${m[1]}`
      return t(m[2] ? 'activity.reasons.ruleHidden' : 'activity.reasons.rule', { name })
    }
    return t(`activity.reasons.${key}`, { defaultValue: key })
  }

  const refresh = () => { status.refetch(); stats.refetch(); runs.refetch() }
  const s = stats.data
  const maxDay = Math.max(1, ...(s?.jobsPerDay.map((d) => d.count) ?? [1]))
  const reasons = Object.entries(s?.filterReasons ?? {}).sort((a, b) => b[1] - a[1])
  const maxReason = Math.max(1, ...reasons.map(([, n]) => n))

  return (
    <ScrollView style={{ backgroundColor: c.bg }} contentContainerStyle={{ padding: space.lg, gap: space.lg, paddingBottom: 48 }}
      refreshControl={<RefreshControl refreshing={status.isRefetching} onRefresh={refresh} tintColor={c.muted} />}>

      <Card>
        <Row style={{ justifyContent: 'space-between' }}>
          <View style={{ gap: 4, flex: 1 }}>
            <Text style={{ color: c.muted, fontSize: 13 }}>{t('activity.scraper')}</Text>
            <Row>
              {status.data?.isRunning ? <ActivityIndicator color={c.primary} size="small" /> : <View style={{ width: 8, height: 8, borderRadius: 4, backgroundColor: status.data?.isPaused ? c.warning : c.success }} />}
              <Text style={{ color: c.text, fontSize: 17, fontWeight: '700' }}>
                {status.data?.isRunning ? t('activity.running') : status.data?.isPaused ? t('activity.paused') : t('activity.idle')}
              </Text>
            </Row>
            <Body muted small>
              {status.data?.lastRun ? t('activity.lastRun', { time: relativeTime(status.data.lastRun.startedAt, t) }) : t('activity.never')}
              {status.data?.nextRunAt && !status.data.isRunning ? ` · ${t('activity.nextRun', { time: timeUntil(status.data.nextRunAt, t) })}` : ''}
            </Body>
          </View>
          <Button compact label={t('jobs.scrapeNow')} icon={<Play size={16} color={c.primaryText} />} loading={trigger.isPending}
            onPress={() => trigger.mutate(undefined, { onSuccess: () => toast(t('jobs.scrapeQueued')), onError: (e) => toast(errorMessage(e, t)) })} />
        </Row>
      </Card>

      {stats.isError && <ErrorBox message={errorMessage(stats.error, t)} onRetry={refresh} retryLabel={t('common.retry')} />}

      {s && (
        <Row gap={space.md}>
          {[
            [t('activity.newLast24h'), s.newLast24h],
            [t('activity.runsLast24h'), s.runsLast24h],
            [t('status.saved'), s.statusCounts.saved],
            [t('status.applied'), s.statusCounts.applied],
          ].map(([label, value]) => (
            <Card key={String(label)} style={{ flex: 1, padding: space.md, gap: 2, alignItems: 'center' }}>
              <Text style={{ color: c.text, fontSize: 22, fontWeight: '800' }}>{value}</Text>
              <Text style={{ color: c.faint, fontSize: 11, textAlign: 'center' }} numberOfLines={2}>{label}</Text>
            </Card>
          ))}
        </Row>
      )}

      {s && s.jobsPerDay.length > 0 && (
        <Section title={t('activity.jobsPerDay')}>
          <Card>
            <View style={{ flexDirection: 'row', alignItems: 'flex-end', gap: 4, height: 100 }}>
              {s.jobsPerDay.map((d) => (
                <View key={d.date} style={{ flex: 1, alignItems: 'center', gap: 4 }}>
                  <Text style={{ color: c.faint, fontSize: 10 }}>{d.count}</Text>
                  <View style={{ width: '100%', height: Math.max(4, (d.count / maxDay) * 70), backgroundColor: c.primary, borderRadius: 4 }} />
                </View>
              ))}
            </View>
            <Row style={{ justifyContent: 'space-between' }}>
              <Text style={{ color: c.faint, fontSize: 10 }}>{s.jobsPerDay[0].date.slice(5)}</Text>
              <Text style={{ color: c.faint, fontSize: 10 }}>{s.jobsPerDay[s.jobsPerDay.length - 1].date.slice(5)}</Text>
            </Row>
          </Card>
        </Section>
      )}

      {reasons.length > 0 && (
        <Section title={t('activity.filterReasons')}>
          <Card>
            {reasons.map(([key, n]) => (
              <View key={key} style={{ gap: 4 }}>
                <Row style={{ justifyContent: 'space-between' }}>
                  <Text style={{ color: c.text, fontSize: 13, flex: 1 }} numberOfLines={1}>{reasonLabel(key)}</Text>
                  <Text style={{ color: c.muted, fontSize: 13 }}>{n}</Text>
                </Row>
                <View style={{ height: 6, backgroundColor: c.chip, borderRadius: radius.pill }}>
                  <View style={{ height: 6, width: `${(n / maxReason) * 100}%`, backgroundColor: c.warning, borderRadius: radius.pill }} />
                </View>
              </View>
            ))}
          </Card>
        </Section>
      )}

      {s && s.topCompanies.length > 0 && (
        <Section title={t('activity.topCompanies')}>
          <Card>
            {s.topCompanies.map((co) => (
              <Row key={co.company} style={{ justifyContent: 'space-between' }}>
                <Text style={{ color: c.text, flex: 1 }} numberOfLines={1}>{co.company}</Text>
                <Badge label={String(co.count)} />
              </Row>
            ))}
          </Card>
        </Section>
      )}

      <Section title={t('activity.runs')}>
        {runs.data?.length === 0 && <Empty title={t('activity.noRuns')} />}
        {runs.data?.map((run) => (
          <Card key={run.id} style={{ gap: 6 }}>
            <Row style={{ justifyContent: 'space-between' }}>
              <Row style={{ flex: 1 }}>
                <View style={{ width: 8, height: 8, borderRadius: 4, backgroundColor: statusColor(run, c) }} />
                <Text style={{ color: c.text, fontWeight: '600', flex: 1 }} numberOfLines={1}>
                  {t(`source.${run.source}`)} · {run.profileName ?? '—'}
                </Text>
              </Row>
              <Text style={{ color: c.faint, fontSize: 12 }}>{relativeTime(run.startedAt, t)}</Text>
            </Row>
            <Row wrap gap={6}>
              <Badge label={t(`activity.runStatus.${run.status}`)} color={statusColor(run, c)} />
              <Badge label={t('activity.cards', { count: run.cardsFound })} />
              <Badge label={t('activity.newCount', { count: run.new })} color={run.new ? c.success : undefined} />
              {run.skipped > 0 && <Badge label={t('activity.skipped', { count: run.skipped })} />}
              {run.parseErrors > 0 && <Badge label={t('activity.parseErrors', { count: run.parseErrors })} color={c.warning} />}
            </Row>
            {Object.keys(run.filteredByReason).length > 0 && (
              <Body muted small>{Object.entries(run.filteredByReason).map(([k, n]) => `${reasonLabel(k)}: ${n}`).join(' · ')}</Body>
            )}
            {run.errorMessage && <Body small style={{ color: c.danger }}>{run.errorMessage}</Body>}
          </Card>
        ))}
      </Section>
    </ScrollView>
  )
}
