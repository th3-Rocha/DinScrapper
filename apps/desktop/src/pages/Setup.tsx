import { APP_LANGUAGES, parsePairingLink, pickLanguage } from '@jobnator/shared'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { bridge, unwrap } from '../bridge'
import { ChipGroup, errorText, Field } from '../components/ui'
import i18n from '../i18n'

export default function Setup({ onConnected }: { onConnected: () => void }) {
  const { t } = useTranslation()
  const [url, setUrl] = useState('')
  const [token, setToken] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  // Pasting the pairing link (jobnator://pair?url=…&token=…) fills both fields.
  function onUrl(v: string) {
    const pair = parsePairingLink(v)
    if (pair) { setUrl(pair.url); setToken(pair.token) } else setUrl(v)
  }

  async function connect() {
    setBusy(true)
    setError(null)
    try {
      unwrap(await bridge.connect(url, token))
      onConnected()
    } catch (e) {
      setError(errorText(e, t))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="center">
      <div className="card" style={{ width: 420 }}>
        <h1>{t('onboarding.title')}</h1>
        <p className="muted">{t('onboarding.subtitle')}</p>
        <Field label={t('onboarding.serverUrl')} value={url} onChange={(e) => onUrl(e.target.value)} placeholder="https://my-app.herokuapp.com" />
        <Field label={t('onboarding.token')} type="password" value={token} onChange={(e) => setToken(e.target.value)} />
        {error && <span className="danger">{error}</span>}
        <button className="btn" disabled={!url || !token || busy} onClick={connect}>{busy ? t('onboarding.connecting') : t('onboarding.connect')}</button>
        <ChipGroup options={APP_LANGUAGES} value={[pickLanguage(i18n.language)]} multiple={false}
          onChange={([l]) => { i18n.changeLanguage(l); bridge.setPrefs({ language: l }) }} label={(l) => t(`appLanguage.${l}`)} />
      </div>
    </div>
  )
}
