import type { JobStatus, JobSummary } from '@jobnator/shared'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useApi } from './session'

export const qk = {
  jobs: ['jobs'] as const,
  counts: ['jobs', 'counts'] as const,
  job: (id: number) => ['jobs', 'detail', id] as const,
  settings: ['settings'] as const,
  profiles: ['profiles'] as const,
  rules: ['rules'] as const,
  runs: ['runs'] as const,
  status: ['scraper', 'status'] as const,
  stats: ['stats'] as const,
}

export function useSettings() {
  const api = useApi()
  return useQuery({ queryKey: qk.settings, queryFn: api.settings.get })
}

export function useProfiles() {
  const api = useApi()
  return useQuery({ queryKey: qk.profiles, queryFn: api.profiles.list })
}

export function useRules() {
  const api = useApi()
  return useQuery({ queryKey: qk.rules, queryFn: api.rules.list })
}

export function useJobCounts() {
  const api = useApi()
  return useQuery({ queryKey: qk.counts, queryFn: api.jobs.counts, refetchInterval: 60_000 })
}

/** Changes a job's status everywhere (list, detail, counts). */
export function useSetJobStatus() {
  const api = useApi()
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ id, status }: { id: number; status: JobStatus }) => api.jobs.update(id, { status }),
    onSuccess: (job: JobSummary) => {
      qc.invalidateQueries({ queryKey: qk.jobs })
      qc.setQueryData(qk.job(job.id), (old: { job: JobSummary; description: string } | undefined) => (old ? { ...old, job } : old))
    },
  })
}

export function useTriggerScrape() {
  const api = useApi()
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (profileId?: number) => api.scraper.trigger(profileId),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: qk.status })
      qc.invalidateQueries({ queryKey: qk.runs })
    },
  })
}
