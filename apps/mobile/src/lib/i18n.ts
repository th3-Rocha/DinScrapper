import { pickLanguage, resources, type AppLanguage } from '@jobnator/shared'
import { getLocales } from 'expo-localization'
import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import { KEYS, storage } from './storage'

export const deviceLanguage = (): AppLanguage => pickLanguage(getLocales()[0]?.languageTag)

i18n.use(initReactI18next).init({
  resources,
  lng: deviceLanguage(),
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
  returnNull: false,
})

/** Applies the language saved by the user, if any (called once at startup). */
export async function loadSavedLanguage() {
  const saved = await storage.get(KEYS.language)
  if (saved) await i18n.changeLanguage(saved)
}

export async function setAppLanguage(language: AppLanguage) {
  await storage.set(KEYS.language, language)
  await i18n.changeLanguage(language)
}

export const currentLanguage = () => pickLanguage(i18n.language)

export default i18n
