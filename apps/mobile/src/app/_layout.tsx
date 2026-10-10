import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { Stack, useRouter } from 'expo-router'
import * as SplashScreen from 'expo-splash-screen'
import { StatusBar } from 'expo-status-bar'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useColorScheme } from 'react-native'
import { SafeAreaProvider } from 'react-native-safe-area-context'
import { currentLanguage, loadSavedLanguage } from '@/lib/i18n'
import { ACTION_DISMISS, ACTION_SAVE, listenToNotificationTaps, registerForPush } from '@/lib/push'
import { SessionProvider, useSession } from '@/lib/session'
import { useTheme } from '@/lib/theme'

// A render error in any screen shows expo-router's error screen (with retry) instead of closing the app.
export { ErrorBoundary } from 'expo-router'

SplashScreen.preventAutoHideAsync().catch(() => undefined)

const queryClient = new QueryClient({
  defaultOptions: {
    queries: { retry: 1, staleTime: 30_000, refetchOnWindowFocus: true },
  },
})

export default function RootLayout() {
  const [ready, setReady] = useState(false)
  useEffect(() => {
    loadSavedLanguage().finally(() => setReady(true))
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
  const router = useRouter()
  const c = useTheme()
  const scheme = useColorScheme()
  const { t } = useTranslation()

  // The splash screen stays up until we know whether there is a saved session.
  useEffect(() => {
    if (!loading) SplashScreen.hideAsync().catch(() => undefined)
  }, [loading])

  // Register this phone for pushes once connected (refreshes token/language on every start).
  useEffect(() => {
    if (api) registerForPush(api, currentLanguage()).catch(() => undefined)
  }, [api])

  // Tapping a notification opens the job; the action buttons update it without opening the app.
  useEffect(() => {
    if (!api) return
    return listenToNotificationTaps((tap) => {
      if (!tap.jobId) {
        if (tap.type === 'health') router.push('/activity')
        return
      }
      if (tap.action === ACTION_SAVE) api.jobs.update(tap.jobId, { status: 'saved' }).catch(() => undefined)
      else if (tap.action === ACTION_DISMISS) api.jobs.update(tap.jobId, { status: 'dismissed' }).catch(() => undefined)
      else router.push(`/job/${tap.jobId}`)
      queryClient.invalidateQueries({ queryKey: ['jobs'] })
    })
  }, [api, router])

  // Same pattern as waiting for fonts: nothing is rendered (the splash screen is still up) until the
  // saved session is read, so the navigator mounts once with the right screens.
  if (loading) return null

  const header = {
    headerStyle: { backgroundColor: c.bg },
    headerTintColor: c.text,
    headerShadowVisible: false,
    contentStyle: { backgroundColor: c.bg },
  }

  return (
    <>
      <StatusBar style={scheme === 'light' ? 'dark' : 'light'} />
      {/* The navigator is always mounted; guards decide which screens exist, so there is no manual
          redirect racing the first render. Without a session only onboarding and the pairing link are reachable. */}
      <Stack screenOptions={header}>
        <Stack.Protected guard={!!session}>
          <Stack.Screen name="(tabs)" options={{ headerShown: false }} />
          <Stack.Screen name="job/[id]" options={{ title: '' }} />
          <Stack.Screen name="profiles/index" options={{ title: t('profiles.title') }} />
          <Stack.Screen name="profiles/[id]" options={{ title: t('profiles.edit') }} />
          <Stack.Screen name="rule/[id]" options={{ title: t('rules.edit'), presentation: 'modal' }} />
        </Stack.Protected>
        <Stack.Protected guard={!session}>
          <Stack.Screen name="onboarding" options={{ headerShown: false }} />
        </Stack.Protected>
        <Stack.Screen name="pair" options={{ headerShown: false }} />
      </Stack>
    </>
  )
}
