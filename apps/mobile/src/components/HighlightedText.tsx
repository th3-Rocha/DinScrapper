import { Text } from 'react-native'
import { useTheme } from '@/lib/theme'

function escape(s: string) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
}

/** Renders text with the user's skills highlighted (case-insensitive). */
export function HighlightedText({ text, keywords }: { text: string; keywords: string[] }) {
  const c = useTheme()
  const terms = keywords.map((k) => k.trim()).filter((k) => k.length > 0)
  if (terms.length === 0) return <Text style={{ color: c.text, fontSize: 15, lineHeight: 22 }}>{text}</Text>

  const regex = new RegExp(`(${terms.map(escape).join('|')})`, 'gi')
  const parts = text.split(regex)
  const lower = terms.map((t) => t.toLowerCase())
  return (
    <Text style={{ color: c.text, fontSize: 15, lineHeight: 22 }}>
      {parts.map((part, i) =>
        lower.includes(part.toLowerCase()) ? (
          <Text key={i} style={{ color: c.highlight, backgroundColor: c.highlightBg, fontWeight: '700' }}>{part}</Text>
        ) : (
          part
        ),
      )}
    </Text>
  )
}
