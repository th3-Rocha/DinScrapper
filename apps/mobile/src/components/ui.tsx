import type { ReactNode } from 'react'
import {
  ActivityIndicator, Pressable, ScrollView, StyleSheet, Switch, Text, TextInput, View,
  type StyleProp, type TextInputProps, type ViewStyle,
} from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { radius, space, useTheme } from '@/lib/theme'

export function Screen({ children, scroll = true, padded = true }: { children: ReactNode; scroll?: boolean; padded?: boolean }) {
  const c = useTheme()
  const content = <View style={[padded && { padding: space.lg, gap: space.lg }]}>{children}</View>
  return (
    <SafeAreaView style={{ flex: 1, backgroundColor: c.bg }} edges={['left', 'right']}>
      {scroll ? <ScrollView keyboardShouldPersistTaps="handled" contentContainerStyle={{ paddingBottom: 48 }}>{content}</ScrollView> : content}
    </SafeAreaView>
  )
}

export function Card({ children, style, onPress }: { children: ReactNode; style?: StyleProp<ViewStyle>; onPress?: () => void }) {
  const c = useTheme()
  const base = [{ backgroundColor: c.card, borderColor: c.border, borderWidth: StyleSheet.hairlineWidth, borderRadius: radius.lg, padding: space.lg, gap: space.sm }, style]
  return onPress ? (
    <Pressable onPress={onPress} style={({ pressed }) => [...base, pressed && { opacity: 0.7 }]}>{children}</Pressable>
  ) : (
    <View style={base}>{children}</View>
  )
}

export function Title({ children }: { children: ReactNode }) {
  const c = useTheme()
  return <Text style={{ color: c.text, fontSize: 22, fontWeight: '700' }}>{children}</Text>
}

export function Section({ title, hint, children, right }: { title: string; hint?: string; children: ReactNode; right?: ReactNode }) {
  const c = useTheme()
  return (
    <View style={{ gap: space.sm }}>
      <View style={{ flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' }}>
        <Text style={{ color: c.muted, fontSize: 13, fontWeight: '600', textTransform: 'uppercase', letterSpacing: 0.6 }}>{title}</Text>
        {right}
      </View>
      {children}
      {hint ? <Text style={{ color: c.faint, fontSize: 12 }}>{hint}</Text> : null}
    </View>
  )
}

export function Body({ children, muted, small, style }: { children: ReactNode; muted?: boolean; small?: boolean; style?: object }) {
  const c = useTheme()
  return <Text style={[{ color: muted ? c.muted : c.text, fontSize: small ? 13 : 15, lineHeight: small ? 18 : 21 }, style]}>{children}</Text>
}

type ButtonKind = 'primary' | 'secondary' | 'danger' | 'ghost'

export function Button({ label, onPress, kind = 'primary', loading, disabled, icon, compact }: {
  label: string; onPress: () => void; kind?: ButtonKind; loading?: boolean; disabled?: boolean; icon?: ReactNode; compact?: boolean
}) {
  const c = useTheme()
  const bg = { primary: c.primary, secondary: c.chip, danger: 'transparent', ghost: 'transparent' }[kind]
  const fg = { primary: c.primaryText, secondary: c.text, danger: c.danger, ghost: c.primary }[kind]
  return (
    <Pressable
      onPress={onPress}
      disabled={disabled || loading}
      style={({ pressed }) => ({
        backgroundColor: bg,
        borderRadius: radius.md,
        paddingVertical: compact ? 8 : 13,
        paddingHorizontal: compact ? 12 : 16,
        flexDirection: 'row',
        alignItems: 'center',
        justifyContent: 'center',
        gap: space.sm,
        opacity: disabled ? 0.4 : pressed ? 0.75 : 1,
        borderWidth: kind === 'danger' ? 1 : 0,
        borderColor: c.danger,
      })}
    >
      {loading ? <ActivityIndicator color={fg} size="small" /> : icon}
      <Text style={{ color: fg, fontWeight: '600', fontSize: compact ? 13 : 15 }}>{label}</Text>
    </Pressable>
  )
}

export function Chip({ label, active, onPress, icon }: { label: string; active?: boolean; onPress?: () => void; icon?: ReactNode }) {
  const c = useTheme()
  return (
    <Pressable
      onPress={onPress}
      style={({ pressed }) => ({
        flexDirection: 'row', alignItems: 'center', gap: 4,
        backgroundColor: active ? c.chipActive : c.chip,
        borderColor: active ? c.primary : 'transparent',
        borderWidth: 1,
        borderRadius: radius.pill,
        paddingHorizontal: 12,
        paddingVertical: 6,
        opacity: pressed ? 0.7 : 1,
      })}
    >
      {icon}
      <Text style={{ color: active ? c.primary : c.text, fontSize: 13, fontWeight: active ? '600' : '400' }}>{label}</Text>
    </Pressable>
  )
}

/** Multi- or single-select row of chips. */
export function ChipGroup<T extends string>({ options, value, onChange, label, multiple = true }: {
  options: T[]; value: T[]; onChange: (v: T[]) => void; label: (v: T) => string; multiple?: boolean
}) {
  return (
    <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: space.sm }}>
      {options.map((o) => {
        const active = value.includes(o)
        return (
          <Chip
            key={o}
            label={label(o)}
            active={active}
            onPress={() => onChange(multiple ? (active ? value.filter((v) => v !== o) : [...value, o]) : [o])}
          />
        )
      })}
    </View>
  )
}

export function Badge({ label, color }: { label: string; color?: string }) {
  const c = useTheme()
  return (
    <View style={{ backgroundColor: c.cardAlt, borderColor: color ?? c.border, borderWidth: 1, borderRadius: radius.pill, paddingHorizontal: 8, paddingVertical: 2 }}>
      <Text style={{ color: color ?? c.muted, fontSize: 11, fontWeight: '600' }}>{label}</Text>
    </View>
  )
}

export function Field({ label, hint, ...props }: TextInputProps & { label: string; hint?: string }) {
  const c = useTheme()
  return (
    <View style={{ gap: 6 }}>
      <Text style={{ color: c.muted, fontSize: 13, fontWeight: '500' }}>{label}</Text>
      <TextInput
        placeholderTextColor={c.faint}
        {...props}
        style={[{
          backgroundColor: c.cardAlt, color: c.text, borderColor: c.border, borderWidth: 1, borderRadius: radius.md,
          paddingHorizontal: space.md, paddingVertical: 10, fontSize: 15,
        }, props.multiline && { minHeight: 90, textAlignVertical: 'top' }]}
      />
      {hint ? <Text style={{ color: c.faint, fontSize: 12 }}>{hint}</Text> : null}
    </View>
  )
}

export function ToggleRow({ label, value, onChange, hint }: { label: string; value: boolean; onChange: (v: boolean) => void; hint?: string }) {
  const c = useTheme()
  return (
    <View style={{ flexDirection: 'row', alignItems: 'center', gap: space.md }}>
      <View style={{ flex: 1, gap: 2 }}>
        <Text style={{ color: c.text, fontSize: 15 }}>{label}</Text>
        {hint ? <Text style={{ color: c.faint, fontSize: 12 }}>{hint}</Text> : null}
      </View>
      <Switch value={value} onValueChange={onChange} trackColor={{ true: c.primary, false: c.chip }} />
    </View>
  )
}

export function Row({ children, gap = space.sm, wrap, style }: { children: ReactNode; gap?: number; wrap?: boolean; style?: StyleProp<ViewStyle> }) {
  return <View style={[{ flexDirection: 'row', alignItems: 'center', gap, flexWrap: wrap ? 'wrap' : 'nowrap' }, style]}>{children}</View>
}

export function Loading() {
  const c = useTheme()
  return (
    <View style={{ flex: 1, alignItems: 'center', justifyContent: 'center', padding: 48, backgroundColor: c.bg }}>
      <ActivityIndicator color={c.muted} />
    </View>
  )
}

export function Empty({ title, hint, action }: { title: string; hint?: string; action?: ReactNode }) {
  const c = useTheme()
  return (
    <View style={{ alignItems: 'center', padding: 40, gap: space.md }}>
      <Text style={{ color: c.text, fontSize: 17, fontWeight: '600' }}>{title}</Text>
      {hint ? <Text style={{ color: c.muted, textAlign: 'center' }}>{hint}</Text> : null}
      {action}
    </View>
  )
}

export function ErrorBox({ message, onRetry, retryLabel }: { message: string; onRetry?: () => void; retryLabel?: string }) {
  const c = useTheme()
  return (
    <Card style={{ borderColor: c.danger }}>
      <Text style={{ color: c.danger }}>{message}</Text>
      {onRetry ? <Button kind="secondary" compact label={retryLabel ?? 'Retry'} onPress={onRetry} /> : null}
    </Card>
  )
}
