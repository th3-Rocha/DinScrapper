import { normalizeServerUrl } from '@jobnator/shared'
import { useLocalSearchParams, useRouter } from 'expo-router'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Button, Empty, Loading, Screen } from '@/components/ui'
import { errorMessage, useSession } from '@/lib/session'

/** Deep link from the pairing QR: jobnator://pair?url=…&token=… (also opened by the phone's camera app). */
export default function Pair() {
  const { url, token } = useLocalSearchParams<{ url?: string; token?: string }>()
  const { connect } = useSession()
  const router = useRouter()
  const { t } = useTranslation()
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!url || !token) {
      setError(t('onboarding.invalidQr'))
      return
    }
    connect(normalizeServerUrl(url), token)
      .then(() => router.replace('/'))
      .catch((e) => setError(errorMessage(e, t)))
  }, [url, token, connect, router, t])

  if (!error) return <Loading />
  return (
    <Screen>
      <Empty title={error} action={<Button label={t('common.back')} onPress={() => router.replace('/onboarding')} />} />
    </Screen>
  )
}
