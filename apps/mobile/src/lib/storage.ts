import * as SecureStore from 'expo-secure-store'

// Small key/value persistence. SecureStore keeps the API token encrypted on the device.
export const storage = {
  get: (key: string) => SecureStore.getItemAsync(key).catch(() => null),
  set: (key: string, value: string) => SecureStore.setItemAsync(key, value),
  remove: (key: string) => SecureStore.deleteItemAsync(key).catch(() => undefined),
}

export const KEYS = {
  serverUrl: 'jobnator.serverUrl',
  token: 'jobnator.token',
  language: 'jobnator.language',
  deviceId: 'jobnator.deviceId',
} as const
