import { ApiError } from '@jobnator/shared'
import { createContext, useCallback, useContext, useState, type InputHTMLAttributes, type ReactNode, type TextareaHTMLAttributes } from 'react'

export function ChipGroup<T extends string>({ options, value, onChange, label, multiple = true }: {
  options: T[]; value: T[]; onChange: (v: T[]) => void; label: (v: T) => string; multiple?: boolean
}) {
  return (
    <div className="row wrap">
      {options.map((o) => {
        const active = value.includes(o)
        return (
          <button key={o} className={`chip${active ? ' active' : ''}`}
            onClick={() => onChange(multiple ? (active ? value.filter((v) => v !== o) : [...value, o]) : [o])}>
            {label(o)}
          </button>
        )
      })}
    </div>
  )
}

export function Field({ label, hint, ...props }: InputHTMLAttributes<HTMLInputElement> & { label: string; hint?: string }) {
  return (
    <div className="field">
      {label && <label>{label}</label>}
      <input className="input" {...props} />
      {hint && <span className="hint">{hint}</span>}
    </div>
  )
}

export function TextArea({ label, ...props }: TextareaHTMLAttributes<HTMLTextAreaElement> & { label: string }) {
  return (
    <div className="field">
      {label && <label>{label}</label>}
      <textarea className="input" {...props} />
    </div>
  )
}

export function Toggle({ label, checked, onChange, hint }: { label: string; checked: boolean; onChange: (v: boolean) => void; hint?: string }) {
  return (
    <label className="toggle">
      <span className="col" style={{ gap: 2 }}>
        <span>{label}</span>
        {hint && <span className="faint small">{hint}</span>}
      </span>
      <input type="checkbox" checked={checked} onChange={(e) => onChange(e.target.checked)} />
    </label>
  )
}

export function Section({ title, hint, children }: { title: string; hint?: string; children: ReactNode }) {
  return (
    <div className="col">
      <h2>{title}</h2>
      {children}
      {hint && <span className="faint small">{hint}</span>}
    </div>
  )
}

function escape(s: string) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
}

export function Highlighted({ text, keywords }: { text: string; keywords: string[] }) {
  const terms = keywords.map((k) => k.trim()).filter(Boolean)
  if (!terms.length) return <>{text}</>
  const lower = terms.map((t) => t.toLowerCase())
  return (
    <>
      {text.split(new RegExp(`(${terms.map(escape).join('|')})`, 'gi')).map((p, i) =>
        lower.includes(p.toLowerCase()) ? <mark key={i}>{p}</mark> : p,
      )}
    </>
  )
}

export function errorText(e: unknown, t: (k: string) => string): string {
  if (e instanceof ApiError) {
    if (e.status === 0) return t('errors.network')
    if (e.isUnauthorized) return t('errors.unauthorized')
    return Object.values(e.errors)[0]?.[0] ?? e.message
  }
  return e instanceof Error ? e.message : t('errors.generic')
}

const ToastContext = createContext<(msg: string) => void>(() => undefined)

export function ToastProvider({ children }: { children: ReactNode }) {
  const [msg, setMsg] = useState<string | null>(null)
  const show = useCallback((m: string) => {
    setMsg(m)
    setTimeout(() => setMsg((cur) => (cur === m ? null : cur)), 3000)
  }, [])
  return (
    <ToastContext.Provider value={show}>
      {children}
      {msg && <div className="toast">{msg}</div>}
    </ToastContext.Provider>
  )
}

export const useToast = () => useContext(ToastContext)
