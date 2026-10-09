import { RULE_ACTIONS, type Rule, type RuleAction } from '@jobnator/shared'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useRouter } from 'expo-router'
import { ChevronRight, Plus, Search } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { Pressable, RefreshControl, ScrollView, Switch, Text, View } from 'react-native'
import { Body, Button, Card, Empty, ErrorBox, Row, Section } from '@/components/ui'
import { qk, useProfiles, useRules } from '@/lib/queries'
import { errorMessage, useApi } from '@/lib/session'
import { space, useTheme } from '@/lib/theme'

export default function Rules() {
  const c = useTheme()
  const api = useApi()
  const qc = useQueryClient()
  const router = useRouter()
  const { t } = useTranslation()
  const rules = useRules()
  const profiles = useProfiles()

  const toggle = useMutation({
    mutationFn: (r: Rule) => api.rules.update(r.id, { ...r, enabled: !r.enabled }),
    onSuccess: () => qc.invalidateQueries({ queryKey: qk.rules }),
  })

  const byAction = (a: RuleAction) => (rules.data ?? []).filter((r) => r.action === a)
  const profileName = (id: number | null) => (id ? profiles.data?.find((p) => p.id === id)?.name : null)

  return (
    <ScrollView style={{ backgroundColor: c.bg }} contentContainerStyle={{ padding: space.lg, gap: space.lg, paddingBottom: 48 }}
      refreshControl={<RefreshControl refreshing={rules.isRefetching} onRefresh={() => { rules.refetch(); profiles.refetch() }} tintColor={c.muted} />}>

      <Card onPress={() => router.push('/profiles')}>
        <Row>
          <Search size={20} color={c.primary} />
          <View style={{ flex: 1 }}>
            <Text style={{ color: c.text, fontSize: 16, fontWeight: '600' }}>{t('profiles.title')}{profiles.data ? ` · ${profiles.data.length}` : ''}</Text>
            <Body muted small>{t('settings.profilesHelp')}</Body>
          </View>
          <ChevronRight size={20} color={c.faint} />
        </Row>
      </Card>

      <Row style={{ justifyContent: 'space-between' }}>
        <Body muted small style={{ flex: 1 }}>{t('rules.subtitle')}</Body>
        <Button compact label={t('rules.add')} icon={<Plus size={16} color={c.primaryText} />} onPress={() => router.push('/rule/new')} />
      </Row>

      {rules.isError && <ErrorBox message={errorMessage(rules.error, t)} onRetry={() => rules.refetch()} retryLabel={t('common.retry')} />}
      {rules.data?.length === 0 && <Empty title={t('rules.empty')} />}

      {RULE_ACTIONS.map((action) => {
        const items = byAction(action)
        if (items.length === 0) return null
        return (
          <Section key={action} title={t(`rules.sections.${action}`)}>
            <Card style={{ padding: 0, gap: 0 }}>
              {items.map((r, i) => (
                <Pressable key={r.id} onPress={() => router.push(`/rule/${r.id}`)}
                  style={({ pressed }) => ({ flexDirection: 'row', alignItems: 'center', gap: space.md, padding: space.md, paddingHorizontal: space.lg, borderTopWidth: i ? 1 : 0, borderTopColor: c.border, opacity: pressed ? 0.6 : 1 })}>
                  <View style={{ flex: 1, gap: 2 }}>
                    <Text style={{ color: r.enabled ? c.text : c.faint, fontSize: 15, fontWeight: '600' }}>{r.value}</Text>
                    <Text style={{ color: c.faint, fontSize: 12 }}>
                      {t(`rules.targets.${r.target}`)} · {t(`rules.matchTypes.${r.matchType}`)}
                      {profileName(r.profileId) ? ` · ${profileName(r.profileId)}` : ''} · {t('rules.hits', { count: r.hitCount })}
                    </Text>
                  </View>
                  <Switch value={r.enabled} onValueChange={() => toggle.mutate(r)} trackColor={{ true: c.primary, false: c.chip }} />
                </Pressable>
              ))}
            </Card>
          </Section>
        )
      })}
    </ScrollView>
  )
}
