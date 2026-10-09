import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import * as Notifications from 'expo-notifications'
import { Stack, useRouter, useSegments } from 'expo-router'
import * as SplashScreen from 'expo-splash-screen'
import { StatusBar } from 'expo-status-bar'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useColorScheme } from 'react-native'
import { SafeAreaProvider } from 'react-native-safe-area-context'
import { Loading } from '@/components/ui'
import { currentLanguage, loadSavedLanguage } from '@/lib/i18n'
import { ACTION_DISMISS, ACTION_SAVE, registerForPush } from '@/lib/push'
import { SessionProvider, useSession } from '@/lib/session'
import { useTheme } from '@/lib/theme'

SplashScreen.preventAutoHideAsync().catch(() => undefined)

const queryClient = new QueryClient({
  defaultOptions: {
    queries: { retry: 1, staleTime: 30_000, refetchOnWindowFocus: true },
  },
})

export default function RootLayout() {
  const [ready, setReady] = useState(false)
  useEffect(() => {
    loadSavedLanguage().finally(() => {
      setReady(true)
      SplashScreen.hideAsync().catch(() => undefined)
    })
  }, [])
  if (!ready) return null

  return (
    <SafeAreaProvider>
      <QueryClientProvider client={queryClient}>
        <SessionProvider>
          <Navigator />
        </SessionProvider>
      </QueryClientProvider>
    </SafeAreaProvider>
  )
}

function Navigator() {
  const { session, loading, api } = useSession()
  const segments = useSegments()
  const router = useRouter()
  const c = useTheme()
  const scheme = useColorScheme()
  const { t } = useTranslation()

  // Without a session only the onboarding and pairing deep link are reachable.
  useEffect(() => {
    if (loading) return
    const open = segments[0] === 'onboarding' || segments[0] === 'pair'
    if (!session && !open) router.replace('/onboarding')
    if (session && segments[0] === 'onboarding') router.replace('/')
  }, [session, loading, segments, router])

  // Register this phone for pushes once connected (refreshes token/language on every start).
  useEffect(() => {
    if (api) registerForPush(api, currentLanguage()).catch(() => undefined)
  }, [api])

  // Tapping a notification opens the job; the action buttons update it without opening the app.
  useEffect(() => {
    if (!api) return
    const handle = (response: Notifications.NotificationResponse) => {
      const data = response.notification.request.content.data as { jobId?: number; type?: string }
      if (!data?.jobId) {
        if (data?.type === 'health') router.push('/activity')
        return
      }
      if (response.actionIdentifier === ACTION_SAVE) api.jobs.update(data.jobId, { status: 'saved' }).catch(() => undefined)
      else if (response.actionIdentifier === ACTION_DISMISS) api.jobs.update(data.jobId, { status: 'dismissed' }).catch(() => undefined)
      else router.push(`/job/${data.jobId}`)
      queryClient.invalidateQueries({ queryKey: ['jobs'] })
    }
    const last = Notifications.getLastNotificationResponse()
    if (last) handle(last)
    const sub = Notifications.addNotificationResponseReceivedListener(handle)
    return () => sub.remove()
  }, [api, router])

  if (loading) return <Loading />

  const header = {
    headerStyle: { backgroundColor: c.bg },
    headerTintColor: c.text,
    headerShadowVisible: false,
    contentStyle: { backgroundColor: c.bg },
  }

  return (
    <>
      <StatusBar style={scheme === 'light' ? 'dark' : 'light'} />
      <Stack screenOptions={header}>
        <Stack.Screen name="(tabs)" options={{ headerShown: false }} />
        <Stack.Screen name="onboarding" options={{ headerShown: false }} />
        <Stack.Screen name="pair" options={{ headerShown: false }} />
        <Stack.Screen name="job/[id]" options={{ title: '' }} />
        <Stack.Screen name="profiles/index" options={{ title: t('profiles.title') }} />
        <Stack.Screen name="profiles/[id]" options={{ title: t('profiles.edit') }} />
        <Stack.Screen name="rule/[id]" options={{ title: t('rules.edit'), presentation: 'modal' }} />
      </Stack>
    </>
  )
}
