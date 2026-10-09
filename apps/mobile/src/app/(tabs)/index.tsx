import {
  JOB_LANGUAGES, JOB_SOURCES, WORKPLACE_TYPES,
  type JobLanguage, type JobSort, type JobSource, type JobStatus, type JobSummary, type WorkplaceType,
} from '@jobnator/shared'
import { useInfiniteQuery } from '@tanstack/react-query'
import { useNavigation, useRouter } from 'expo-router'
import { Play, Search, SlidersHorizontal, Trash2 } from 'lucide-react-native'
import { useEffect, useLayoutEffect, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ActivityIndicator, Alert, FlatList, Pressable, RefreshControl, ScrollView, TextInput, View } from 'react-native'
import { JobCard } from '@/components/JobCard'
import { Body, Card, Chip, ChipGroup, Empty, ErrorBox, Row, Section } from '@/components/ui'
import { qk, useJobCounts, useSetJobStatus, useTriggerScrape } from '@/lib/queries'
import { errorMessage, useApi } from '@/lib/session'
import { radius, space, useTheme } from '@/lib/theme'
import { toast } from '@/lib/toast'

const TABS: JobStatus[] = ['new', 'seen', 'saved', 'applied', 'dismissed', 'hidden']
const SORTS: JobSort[] = ['scraped', 'posted', 'applicants', 'score']

export default function Jobs() {
  const c = useTheme()
  const api = useApi()
  const router = useRouter()
  const navigation = useNavigation()
  const { t } = useTranslation()

  const [status, setStatus] = useState<JobStatus>('new')
  const [languages, setLanguages] = useState<JobLanguage[]>([])
  const [workplaces, setWorkplaces] = useState<WorkplaceType[]>([])
  const [sources, setSources] = useState<JobSource[]>([])
  const [sort, setSort] = useState<JobSort>('scraped')
  const [search, setSearch] = useState('')
  const [q, setQ] = useState('')
  const [showFilters, setShowFilters] = useState(false)

  useEffect(() => {
    const id = setTimeout(() => setQ(search.trim()), 350)
    return () => clearTimeout(id)
  }, [search])

  const counts = useJobCounts()
  const setJobStatus = useSetJobStatus()
  const trigger = useTriggerScrape()

  const filters = { status: [status], language: languages, workplace: workplaces, source: sources, sort, q }
  const list = useInfiniteQuery({
    queryKey: [...qk.jobs, 'list', filters],
    queryFn: ({ pageParam }) => api.jobs.list({ ...filters, cursor: pageParam, limit: 30 }),
    initialPageParam: null as string | null,
    getNextPageParam: (last) => last.nextCursor,
  })
  const jobs = useMemo(() => list.data?.pages.flatMap((p) => p.items) ?? [], [list.data])
  const activeFilters = languages.length + workplaces.length + sources.length

  async function scrapeNow() {
    try {
      await trigger.mutateAsync(undefined)
      toast(t('jobs.scrapeQueued'))
    } catch (e) {
      toast(errorMessage(e, t))
    }
  }

  function clearList() {
    Alert.alert(t('jobs.clear'), t('jobs.clearConfirm'), [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: t('common.delete'), style: 'destructive',
        onPress: async () => {
          const r = await api.jobs.clear()
          toast(t('jobs.cleared', { count: r.deleted }))
          list.refetch()
          counts.refetch()
        },
      },
    ])
  }

  useLayoutEffect(() => {
    navigation.setOptions({
      headerRight: () => (
        <Row gap={space.lg} style={{ paddingRight: space.lg }}>
          <Pressable hitSlop={8} onPress={clearList}><Trash2 size={20} color={c.muted} /></Pressable>
          <Pressable hitSlop={8} onPress={scrapeNow} disabled={trigger.isPending}>
            {trigger.isPending ? <ActivityIndicator color={c.primary} /> : <Play size={22} color={c.primary} />}
          </Pressable>
        </Row>
      ),
    })
  })

  const toggleSave = (job: JobSummary) =>
    setJobStatus.mutate({ id: job.id, status: job.status === 'saved' ? 'seen' : 'saved' })

  const header = (
    <View style={{ gap: space.md, paddingBottom: space.md }}>
      <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={{ gap: space.sm }}>
        {TABS.map((s) => {
          const n = counts.data?.[s]
          return <Chip key={s} label={`${t(`status.${s}`)}${n ? ` · ${n}` : ''}`} active={status === s} onPress={() => setStatus(s)} />
        })}
      </ScrollView>

      <Row>
        <View style={{ flex: 1, flexDirection: 'row', alignItems: 'center', gap: space.sm, backgroundColor: c.card, borderRadius: radius.md, borderWidth: 1, borderColor: c.border, paddingHorizontal: space.md }}>
          <Search size={16} color={c.faint} />
          <TextInput value={search} onChangeText={setSearch} placeholder={t('jobs.search')} placeholderTextColor={c.faint} style={{ flex: 1, color: c.text, paddingVertical: 10, fontSize: 15 }} />
        </View>
        <Pressable onPress={() => setShowFilters((v) => !v)} style={{ padding: 10, borderRadius: radius.md, backgroundColor: showFilters || activeFilters ? c.chipActive : c.card, borderWidth: 1, borderColor: c.border }}>
          <SlidersHorizontal size={20} color={activeFilters ? c.primary : c.muted} />
        </Pressable>
      </Row>

      {showFilters && (
        <Card>
          <Section title={t('jobs.sortBy')}>
            <ChipGroup options={SORTS} value={[sort]} multiple={false} onChange={([v]) => setSort(v)} label={(v) => t(`jobs.sort.${v}`)} />
          </Section>
          <Section title={t('onboarding.language')}>
            <ChipGroup options={JOB_LANGUAGES} value={languages} onChange={setLanguages} label={(v) => t(`language.${v}`)} />
          </Section>
          <Section title={t('profiles.workplaceTypes')}>
            <ChipGroup options={WORKPLACE_TYPES} value={workplaces} onChange={setWorkplaces} label={(v) => t(`workplace.${v}`)} />
          </Section>
          <Section title={t('jobs.filterSource')}>
            <ChipGroup options={JOB_SOURCES} value={sources} onChange={setSources} label={(v) => t(`source.${v}`)} />
          </Section>
        </Card>
      )}

      {list.isError && <ErrorBox message={errorMessage(list.error, t)} onRetry={() => list.refetch()} retryLabel={t('common.retry')} />}
      {jobs.length > 0 && <Body muted small>{t('jobs.count', { count: jobs.length })}{list.hasNextPage ? '+' : ''}</Body>}
    </View>
  )

  return (
    <FlatList
      style={{ backgroundColor: c.bg }}
      contentContainerStyle={{ padding: space.lg, gap: space.md }}
      data={jobs}
      keyExtractor={(j) => String(j.id)}
      ListHeaderComponent={header}
      renderItem={({ item }) => (
        <JobCard
          job={item}
          onPress={() => router.push(`/job/${item.id}`)}
          onToggleSave={() => toggleSave(item)}
          onDismiss={() => setJobStatus.mutate({ id: item.id, status: 'dismissed' })}
        />
      )}
      onEndReached={() => list.hasNextPage && !list.isFetchingNextPage && list.fetchNextPage()}
      onEndReachedThreshold={0.4}
      refreshControl={<RefreshControl refreshing={list.isRefetching} onRefresh={() => { list.refetch(); counts.refetch() }} tintColor={c.muted} />}
      ListEmptyComponent={list.isLoading ? <ActivityIndicator color={c.muted} style={{ marginTop: 40 }} /> : <Empty title={t('jobs.empty')} hint={t('jobs.emptyHint')} />}
      ListFooterComponent={list.isFetchingNextPage ? <ActivityIndicator color={c.muted} /> : null}
    />
  )
}
