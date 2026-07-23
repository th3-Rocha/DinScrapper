import { useState, useEffect, useCallback, useRef } from 'react'

export interface Job {
  id: number
  title: string
  company: string
  location: string
  workplaceType: string
  link: string
  timePosted: string
  applicantCount: string
  isEasyApply: boolean
  description: string
  isEnglish: boolean
  isUndefined: boolean
  postedAt?: string
  dateScraped?: string
}

export type FilterMode = 'ALL' | 'FEWEST_APPLICANTS' | 'RECENT_POSTED'
export type ActiveTab = 'LOCAL' | 'ENGLISH' | 'UNDEFINED'

function parseApplicantCount(s: string): number {
  if (!s) return 9999
  const lower = s.toLowerCase()
  if (lower.includes('first 25')) return 10
  if (lower.includes('over 200')) return 201
  const m = lower.match(/(\d+)/)
  if (m) return parseInt(m[1], 10)
  if (lower.includes('25-199')) return 100
  return 9999
}

function parseTimePosted(s: string): number {
  if (!s) return 999999
  const lower = s.toLowerCase()
  const m = lower.match(/(\d+)/)
  const val = m ? parseInt(m[1], 10) : 1
  if (lower.includes('second')) return val / 60
  if (lower.includes('minute')) return val
  if (lower.includes('hour')) return val * 60
  if (lower.includes('day')) return val * 60 * 24
  if (lower.includes('week')) return val * 60 * 24 * 7
  return 999999
}

export function useJobs() {
  const [jobs, setJobs] = useState<Job[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [filter, setFilter] = useState<FilterMode>('ALL')
  const [activeTab, setActiveTab] = useState<ActiveTab>('LOCAL')
  const [newJobIds, setNewJobIds] = useState<Set<number>>(new Set())
  const [lastPoll, setLastPoll] = useState<{ ok: boolean; newCount: number; total: number } | null>(null)
  const [isScraping, setIsScraping] = useState(false)
  const prevIdsRef = useRef<Set<number>>(new Set())

  const loadJobs = useCallback(async () => {
    try {
      const data = await window.electron.fetchJobs()
      setJobs(data)
      const prevIds = prevIdsRef.current
      if (prevIds.size > 0) {
        const fresh = new Set(data.filter((j) => !prevIds.has(j.id)).map((j) => j.id))
        if (fresh.size > 0) {
          setNewJobIds(fresh)
          setTimeout(() => setNewJobIds(new Set()), 8000)
        }
      }
      prevIdsRef.current = new Set(data.map((j) => j.id))
      setError(null)
    } catch {
      setError('Failed to load jobs from backend.')
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => { loadJobs() }, [loadJobs])

  useEffect(() => {
    const unsub = window.electron.onJobsUpdated(() => loadJobs())
    return unsub
  }, [loadJobs])

  useEffect(() => {
    const unsub = window.electron.onPollResult((r) => setLastPoll(r))
    return unsub
  }, [])

  useEffect(() => {
    const unsub = window.electron.onScrapeStatus((d) => {
      setIsScraping(d.isScraping)
      if (!d.isScraping) loadJobs()
    })
    return unsub
  }, [loadJobs])

  // Tab filter first, then sort
  const processedJobs = (() => {
    let filtered = jobs.filter((j) => {
      if (activeTab === 'UNDEFINED') return j.isUndefined
      if (activeTab === 'ENGLISH') return j.isEnglish && !j.isUndefined
      return !j.isEnglish && !j.isUndefined // LOCAL
    })

    return [...filtered].sort((a, b) => {
      if (filter === 'FEWEST_APPLICANTS') {
        const diff = parseApplicantCount(a.applicantCount) - parseApplicantCount(b.applicantCount)
        return diff !== 0 ? diff : b.id - a.id
      }
      if (filter === 'RECENT_POSTED') {
        const diff = parseTimePosted(a.timePosted) - parseTimePosted(b.timePosted)
        return diff !== 0 ? diff : b.id - a.id
      }
      return b.id - a.id // RECENT_SCRAPED (default)
    })
  })()

  // Counts per tab for the badge numbers
  const tabCounts = {
    LOCAL: jobs.filter((j) => !j.isEnglish && !j.isUndefined).length,
    ENGLISH: jobs.filter((j) => j.isEnglish && !j.isUndefined).length,
    UNDEFINED: jobs.filter((j) => j.isUndefined).length,
  }

  return {
    jobs: processedJobs,
    allJobs: jobs,
    loading,
    error,
    reload: loadJobs,
    filter,
    setFilter,
    activeTab,
    setActiveTab,
    tabCounts,
    newJobIds,
    lastPoll,
    isScraping,
  }
}
