/** "5 min" / "3 h" / "2 d" style relative time; label words come from i18n. */
export function relativeTime(iso: string | null | undefined, t: (key: string, opts?: Record<string, unknown>) => string, now = Date.now()): string {
  if (!iso) return ''
  const diff = Math.max(0, now - new Date(iso).getTime())
  const minutes = Math.floor(diff / 60000)
  if (minutes < 1) return t('time.justNow')
  if (minutes < 60) return t('time.minutes', { count: minutes })
  const hours = Math.floor(minutes / 60)
  if (hours < 24) return t('time.hours', { count: hours })
  return t('time.days', { count: Math.floor(hours / 24) })
}

export function applicantsLabel(count: number | null, t: (key: string, opts?: Record<string, unknown>) => string): string {
  if (count === null) return ''
  return count > 200 ? t('job.applicantsOver', { count: 200 }) : t('job.applicants', { count })
}

export const LANGUAGE_FLAGS: Record<string, string> = { en: '🇬🇧', pt: '🇧🇷', it: '🇮🇹', unknown: '🌐' }

/** Same rules as the server's NotificationService.ShouldNotify, used by the desktop app for local notifications. */
export function shouldNotify(job: import('./types').JobSummary, s: import('./types').Settings): boolean {
  return (
    job.status === 'new' &&
    (s.notifyLanguages.length === 0 || s.notifyLanguages.includes(job.language)) &&
    (s.notifyWorkplaceTypes.length === 0 || s.notifyWorkplaceTypes.includes(job.workplaceType)) &&
    (s.notifySources.length === 0 || s.notifySources.includes(job.source)) &&
    job.matchScore >= s.notifyMinMatchScore &&
    (s.notifyMaxApplicants === null || job.applicantCount === null || job.applicantCount <= s.notifyMaxApplicants) &&
    (!s.notifyEasyApplyOnly || job.isEasyApply)
  )
}

/** "in 12 min" / "in 3 h" for a future time. */
export function timeUntil(iso: string | null | undefined, t: (key: string, opts?: Record<string, unknown>) => string, now = Date.now()): string {
  if (!iso) return ''
  const minutes = Math.max(1, Math.round((new Date(iso).getTime() - now) / 60000))
  return minutes < 60 ? t('time.inMinutes', { count: minutes }) : t('time.inHours', { count: Math.round(minutes / 60) })
}
