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
