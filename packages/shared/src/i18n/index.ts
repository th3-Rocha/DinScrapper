import type { AppLanguage } from '../types'
import en from './en.json'
import it from './it.json'
import ptBR from './pt-BR.json'

/** i18next resources, shared by the mobile and desktop apps. */
export const resources = {
  en: { translation: en },
  'pt-BR': { translation: ptBR },
  it: { translation: it },
} as const

/** Maps a device/browser locale ("pt-PT", "it-IT", "en-GB") to one of the supported languages. */
export function pickLanguage(locale: string | null | undefined): AppLanguage {
  const l = (locale ?? '').toLowerCase()
  if (l.startsWith('pt')) return 'pt-BR'
  if (l.startsWith('it')) return 'it'
  return 'en'
}
