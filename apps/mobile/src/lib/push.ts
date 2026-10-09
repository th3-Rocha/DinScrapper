import type { Api, AppLanguage } from '@jobnator/shared'
import Constants from 'expo-constants'
import * as Device from 'expo-device'
import * as Notifications from 'expo-notifications'
import { Platform } from 'react-native'
import i18n from './i18n'
import { KEYS, storage } from './storage'

Notifications.setNotificationHandler({
  handleNotification: async () => ({
    shouldShowBanner: true,
    shouldShowList: true,
    shouldPlaySound: true,
    shouldSetBadge: false,
  }),
})

export const JOB_CATEGORY = 'job'
export const ACTION_SAVE = 'save'
export const ACTION_DISMISS = 'dismiss'

/** Android channel + "Save / Dismiss" buttons on job notifications, labelled in the app language. */
export async function configureNotifications() {
  if (Platform.OS === 'android') {
    await Notifications.setNotificationChannelAsync('default', {
      name: 'Jobnator',
      importance: Notifications.AndroidImportance.HIGH,
      vibrationPattern: [0, 200, 100, 200],
    })
  }
  await Notifications.setNotificationCategoryAsync(JOB_CATEGORY, [
    { identifier: ACTION_SAVE, buttonTitle: i18n.t('job.save'), options: { opensAppToForeground: false } },
    { identifier: ACTION_DISMISS, buttonTitle: i18n.t('job.dismiss'), options: { opensAppToForeground: false, isDestructive: true } },
  ])
}

export type PushResult = { ok: true; deviceId: number } | { ok: false; reason: 'denied' | 'unsupported' | 'error' }

/** Asks permission, gets the Expo push token and registers this phone on the server. */
export async function registerForPush(api: Api, language: AppLanguage, enabled = true): Promise<PushResult> {
  if (!Device.isDevice) return { ok: false, reason: 'unsupported' }
  try {
    await configureNotifications()
    let { status } = await Notifications.getPermissionsAsync()
    if (status !== 'granted') status = (await Notifications.requestPermissionsAsync()).status
    if (status !== 'granted') return { ok: false, reason: 'denied' }

    const projectId = Constants.expoConfig?.extra?.eas?.projectId ?? Constants.easConfig?.projectId
    const { data: pushToken } = await Notifications.getExpoPushTokenAsync({ projectId })
    const device = await api.devices.register({
      pushToken,
      name: Device.deviceName ?? Device.modelName ?? 'Phone',
      platform: Platform.OS,
      language,
      notificationsEnabled: enabled,
    })
    await storage.set(KEYS.deviceId, String(device.id))
    return { ok: true, deviceId: device.id }
  } catch {
    return { ok: false, reason: 'error' }
  }
}

export async function savedDeviceId(): Promise<number | null> {
  const id = await storage.get(KEYS.deviceId)
  return id ? Number(id) : null
}
