import { useColorScheme } from 'react-native'

const dark = {
  bg: '#09090b',
  card: '#18181b',
  cardAlt: '#1f1f23',
  border: '#27272a',
  text: '#fafafa',
  muted: '#a1a1aa',
  faint: '#71717a',
  primary: '#60a5fa',
  primaryText: '#0b1220',
  success: '#4ade80',
  warning: '#fbbf24',
  danger: '#f87171',
  chip: '#27272a',
  chipActive: '#1e3a5f',
  highlight: '#fde68a',
  highlightBg: 'rgba(251, 191, 36, 0.18)',
}

const light: typeof dark = {
  bg: '#f4f4f5',
  card: '#ffffff',
  cardAlt: '#fafafa',
  border: '#e4e4e7',
  text: '#09090b',
  muted: '#52525b',
  faint: '#a1a1aa',
  primary: '#2563eb',
  primaryText: '#ffffff',
  success: '#16a34a',
  warning: '#d97706',
  danger: '#dc2626',
  chip: '#e4e4e7',
  chipActive: '#dbeafe',
  highlight: '#92400e',
  highlightBg: 'rgba(217, 119, 6, 0.15)',
}

export type Palette = typeof dark

export function useTheme(): Palette {
  return useColorScheme() === 'light' ? light : dark
}

export const space = { xs: 4, sm: 8, md: 12, lg: 16, xl: 24 }
export const radius = { sm: 8, md: 12, lg: 16, pill: 999 }
