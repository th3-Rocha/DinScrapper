import { useRouter } from 'expo-router'
import { ChevronRight, Plus } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { Text, View } from 'react-native'
import { Badge, Body, Button, Card, Empty, ErrorBox, Loading, Row, Screen } from '@/components/ui'
import { useProfiles } from '@/lib/queries'
import { errorMessage } from '@/lib/session'
import { useTheme } from '@/lib/theme'

export default function Profiles() {
  const c = useTheme()
  const router = useRouter()
  const { t } = useTranslation()
  const profiles = useProfiles()

  if (profiles.isLoading) return <Loading />
  return (
    <Screen>
      <Row style={{ justifyContent: 'space-between' }}>
        <Body muted small style={{ flex: 1 }}>{t('profiles.subtitle')}</Body>
        <Button compact label={t('profiles.add')} icon={<Plus size={16} color={c.primaryText} />} onPress={() => router.push('/profiles/new')} />
      </Row>
      {profiles.isError && <ErrorBox message={errorMessage(profiles.error, t)} onRetry={() => profiles.refetch()} />}
      {profiles.data?.length === 0 && <Empty title={t('profiles.empty')} />}
      {profiles.data?.map((p) => (
        <Card key={p.id} onPress={() => router.push(`/profiles/${p.id}`)} style={!p.enabled && { opacity: 0.5 }}>
          <Row>
            <View style={{ flex: 1, gap: 4 }}>
              <Text style={{ color: c.text, fontSize: 16, fontWeight: '700' }}>{p.name}</Text>
              <Body muted small>{p.keywords} · {p.location}</Body>
              <Row wrap gap={6}>
                {p.sources.map((s) => <Badge key={s} label={t(`source.${s}`)} color={c.primary} />)}
                {p.workplaceTypes.map((w) => <Badge key={w} label={t(`workplace.${w}`)} />)}
                <Badge label={t('profiles.every', { count: p.intervalMinutes })} />
              </Row>
            </View>
            <ChevronRight size={20} color={c.faint} />
          </Row>
        </Card>
      ))}
    </Screen>
  )
}
