import { applicantsLabel, LANGUAGE_FLAGS, relativeTime, type JobSummary } from '@jobnator/shared'
import { Bookmark, BookmarkCheck, X, Zap } from 'lucide-react-native'
import { memo } from 'react'
import { useTranslation } from 'react-i18next'
import { Pressable, Text, View } from 'react-native'
import { radius, space, useTheme } from '@/lib/theme'
import { Badge } from './ui'

export const JobCard = memo(function JobCard({ job, onPress, onToggleSave, onDismiss, fresh }: {
  job: JobSummary
  onPress: () => void
  onToggleSave: () => void
  onDismiss: () => void
  fresh?: boolean
}) {
  const c = useTheme()
  const { t } = useTranslation()
  const saved = job.status === 'saved' || job.status === 'applied'
  const workplaceColor = { remote: c.success, hybrid: c.warning, onSite: c.danger, unknown: c.faint }[job.workplaceType]

  return (
    <Pressable
      onPress={onPress}
      style={({ pressed }) => ({
        backgroundColor: c.card,
        borderRadius: radius.lg,
        borderWidth: 1,
        borderColor: job.status === 'new' ? c.primary + '55' : c.border,
        padding: space.lg,
        gap: space.sm,
        opacity: pressed ? 0.8 : job.status === 'dismissed' ? 0.55 : 1,
      })}
    >
      <View style={{ flexDirection: 'row', gap: space.md }}>
        <View style={{ flex: 1, gap: 2 }}>
          <Text style={{ color: c.text, fontSize: 16, fontWeight: '700' }} numberOfLines={2}>
            {job.status === 'new' ? '● ' : ''}{job.title}
          </Text>
          <Text style={{ color: c.muted, fontSize: 14 }} numberOfLines={1}>{job.company}</Text>
          <Text style={{ color: c.faint, fontSize: 13 }} numberOfLines={1}>{job.location}</Text>
        </View>
        <View style={{ gap: space.sm }}>
          <Pressable hitSlop={10} onPress={onToggleSave}>
            {saved ? <BookmarkCheck size={22} color={c.primary} /> : <Bookmark size={22} color={c.muted} />}
          </Pressable>
          {job.status !== 'dismissed' && (
            <Pressable hitSlop={10} onPress={onDismiss}>
              <X size={22} color={c.faint} />
            </Pressable>
          )}
        </View>
      </View>

      {job.snippet ? <Text style={{ color: c.muted, fontSize: 13, lineHeight: 18 }} numberOfLines={2}>{job.snippet}</Text> : null}

      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6, alignItems: 'center' }}>
        <Badge label={t(`workplace.${job.workplaceType}`)} color={workplaceColor} />
        <Badge label={`${LANGUAGE_FLAGS[job.language]} ${t(`language.${job.language}`)}`} />
        <Badge label={t(`source.${job.source}`)} />
        {job.isEasyApply && (
          <View style={{ flexDirection: 'row', alignItems: 'center', gap: 2 }}>
            <Zap size={12} color={c.warning} />
            <Text style={{ color: c.warning, fontSize: 11, fontWeight: '600' }}>{t('job.easyApply')}</Text>
          </View>
        )}
        {job.applicantCount !== null && <Badge label={applicantsLabel(job.applicantCount, t)} />}
        {job.matchScore > 0 && <Badge label={t('job.match', { score: job.matchScore })} color={job.matchScore >= 60 ? c.success : undefined} />}
        <Text style={{ color: c.faint, fontSize: 11, marginLeft: 'auto' }}>
          {relativeTime(job.postedAt ?? job.scrapedAt, t)}{fresh ? ' ✨' : ''}
        </Text>
      </View>
    </Pressable>
  )
})
