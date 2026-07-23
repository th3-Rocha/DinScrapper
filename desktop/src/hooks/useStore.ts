import { useState, useEffect, useCallback } from 'react'

export function useStore() {
  const [apiUrl, setApiUrlState] = useState<string>('')
  const [pollInterval, setPollIntervalState] = useState<number>(5)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    ;(async () => {
      const [url, interval] = await Promise.all([
        window.electron.getApiUrl(),
        window.electron.getPollInterval(),
      ])
      setApiUrlState(url)
      setPollIntervalState(interval)
      setLoading(false)
    })()
  }, [])

  const setApiUrl = useCallback(async (url: string) => {
    await window.electron.setApiUrl(url)
    setApiUrlState(url)
  }, [])

  const setPollInterval = useCallback(async (minutes: number) => {
    await window.electron.setPollInterval(minutes)
    setPollIntervalState(minutes)
  }, [])

  return {
    apiUrl,
    pollInterval,
    loading,
    setApiUrl,
    setPollInterval,
  }
}
