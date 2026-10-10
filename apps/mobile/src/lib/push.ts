import type { Api, AppLanguage } from '@jobnator/shared'
import Constants, { ExecutionEnvironment } from 'expo-constants'
import * as Device from 'expo-device'
import { Platform } from 'react-native'
import i18n from './i18n'
import { KEYS, storage } from './storage'

type NotificationsModule = typeof import('expo-notifications')

/** Expo Go has no remote push on Android, and importing expo-notifications there throws. */
export const pushSupported = Constants.executionEnvironment !== ExecutionEnvironment.StoreClient

let cached: NotificationsModule | null | undefined

/** expo-notifications, loaded on first use; null where push isn't available (Expo Go). */
function notifications(): NotificationsModule | null {
  if (cached !== undefined) return cached
  if (!pushSupported) return (cached = null)
  try {
    // eslint-disable-next-line @typescript-eslint/no-require-imports
    const mod = require('expo-notifications') as NotificationsModule
    mod.setNotificationHandler({
      handleNotification: async () => ({
        shouldShowBanner: true,
        shouldShowList: true,
        shouldPlaySound: true,
        shouldSetBadge: false,
      }),
    })
    cached = mod
  } catch {
    cached = null
  }
  return cached
}

export const JOB_CATEGORY = 'job'
export const ACTION_SAVE = 'save'
export const ACTION_DISMISS = 'dismiss'

/** What the app needs to know when a notification (or one of its buttons) is tapped. */
export interface NotificationTap {
  action: 'open' | typeof ACTION_SAVE | typeof ACTION_DISMISS
  jobId?: number
  type?: string
}

/** Calls `onTap` for the notification that opened the app (if any) and for every later tap. */
export function listenToNotificationTaps(onTap: (tap: NotificationTap) => void): () => void {
  const N = notifications()
  if (!N) return () => undefined

  const handle = (response: import('expo-notifications').NotificationResponse) => {
    const data = (response.notification.request.content.data ?? {}) as { jobId?: number; type?: string }
    const id = response.actionIdentifier
    onTap({
      action: id === ACTION_SAVE || id === ACTION_DISMISS ? id : 'open',
      jobId: typeof data.jobId === 'number' ? data.jobId : undefined,
      type: data.type,
    })
  }

  try {
    const last = N.getLastNotificationResponse()
    if (last) handle(last)
  } catch {
    // Not fatal: only the "opened from a notification" case is lost.
  }
  const sub = N.addNotificationResponseReceivedListener(handle)
  return () => sub.remove()
}

/** Android channel + "Save / Dismiss" buttons on job notifications, labelled in the app language. */
async function configureNotifications(N: NotificationsModule) {
  if (Platform.OS === 'android') {
    await N.setNotificationChannelAsync('default', {
      name: 'Jobnator',
      importance: N.AndroidImportance.HIGH,
      vibrationPattern: [0, 200, 100, 200],
    })
  }
  await N.setNotificationCategoryAsync(JOB_CATEGORY, [
    { identifier: ACTION_SAVE, buttonTitle: i18n.t('job.save'), options: { opensAppToForeground: false } },
    { identifier: ACTION_DISMISS, buttonTitle: i18n.t('job.dismiss'), options: { opensAppToForeground: false, isDestructive: true } },
  ])
}

export type PushResult = { ok: true; deviceId: number } | { ok: false; reason: 'denied' | 'unsupported' | 'error' }

/** Asks permission, gets the Expo push token and registers this phone on the server. */
export async function registerForPush(api: Api, language: AppLanguage, enabled = true): Promise<PushResult> {
  const N = notifications()
  if (!N || !Device.isDevice) return { ok: false, reason: 'unsupported' }
  try {
    await configureNotifications(N)
    let { status } = await N.getPermissionsAsync()
    if (status !== 'granted') status = (await N.requestPermissionsAsync()).status
    if (status !== 'granted') return { ok: false, reason: 'denied' }

    const projectId = Constants.expoConfig?.extra?.eas?.projectId ?? Constants.easConfig?.projectId
    const { data: pushToken } = await N.getExpoPushTokenAsync({ projectId })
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
