import { Tabs } from 'expo-router'
import { Activity, Briefcase, Filter, Settings } from 'lucide-react-native'
import { useTranslation } from 'react-i18next'
import { useTheme } from '@/lib/theme'

export default function TabsLayout() {
  const c = useTheme()
  const { t } = useTranslation()
  return (
    <Tabs
      screenOptions={{
        headerStyle: { backgroundColor: c.bg },
        headerTintColor: c.text,
        headerShadowVisible: false,
        tabBarStyle: { backgroundColor: c.card, borderTopColor: c.border },
        tabBarActiveTintColor: c.primary,
        tabBarInactiveTintColor: c.faint,
        sceneStyle: { backgroundColor: c.bg },
      }}
    >
      <Tabs.Screen name="index" options={{ title: t('nav.jobs'), tabBarIcon: ({ color, size }) => <Briefcase color={color} size={size} /> }} />
      <Tabs.Screen name="rules" options={{ title: t('nav.rules'), tabBarIcon: ({ color, size }) => <Filter color={color} size={size} /> }} />
      <Tabs.Screen name="activity" options={{ title: t('nav.activity'), tabBarIcon: ({ color, size }) => <Activity color={color} size={size} /> }} />
      <Tabs.Screen name="settings" options={{ title: t('nav.settings'), tabBarIcon: ({ color, size }) => <Settings color={color} size={size} /> }} />
    </Tabs>
  )
}
