import { APP_LANGUAGES, parsePairingLink } from '@jobnator/shared'
import { CameraView, useCameraPermissions } from 'expo-camera'
import { QrCode } from 'lucide-react-native'
import { useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Image, KeyboardAvoidingView, Platform, ScrollView, Text, View } from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { Button, Card, ChipGroup, Field } from '@/components/ui'
import { currentLanguage, setAppLanguage } from '@/lib/i18n'
import { errorMessage, useSession } from '@/lib/session'
import { space, useTheme } from '@/lib/theme'

export default function Onboarding() {
  const c = useTheme()
  const { t } = useTranslation()
  const { connect } = useSession()
  const [permission, requestPermission] = useCameraPermissions()
  const [scanning, setScanning] = useState(false)
  const [manual, setManual] = useState(false)
  const [url, setUrl] = useState('')
  const [token, setToken] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const handled = useRef(false)

  async function submit(u: string, tk: string) {
    setBusy(true)
    setError(null)
    try {
      await connect(u, tk)
    } catch (e) {
      setError(errorMessage(e, t))
      handled.current = false
    } finally {
      setBusy(false)
    }
  }

  function onScanned(data: string) {
    if (handled.current) return
    const pair = parsePairingLink(data)
    if (!pair) {
      setError(t('onboarding.invalidQr'))
      return
    }
    handled.current = true
    setScanning(false)
    submit(pair.url, pair.token)
  }

  async function startScan() {
    setError(null)
    if (!permission?.granted && !(await requestPermission()).granted) {
      setError(t('onboarding.cameraPermission'))
      return
    }
    handled.current = false
    setScanning(true)
  }

  if (scanning) {
    return (
      <View style={{ flex: 1, backgroundColor: '#000' }}>
        <CameraView
          style={{ flex: 1 }}
          facing="back"
          barcodeScannerSettings={{ barcodeTypes: ['qr'] }}
          onBarcodeScanned={({ data }) => onScanned(data)}
        />
        <SafeAreaView edges={['bottom']} style={{ padding: space.lg, gap: space.md }}>
          {error ? <Text style={{ color: c.danger, textAlign: 'center' }}>{error}</Text> : null}
          <Button kind="secondary" label={t('common.cancel')} onPress={() => setScanning(false)} />
        </SafeAreaView>
      </View>
    )
  }

  return (
    <SafeAreaView style={{ flex: 1, backgroundColor: c.bg }}>
      <KeyboardAvoidingView style={{ flex: 1 }} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
        <ScrollView contentContainerStyle={{ padding: space.xl, gap: space.xl, flexGrow: 1, justifyContent: 'center' }} keyboardShouldPersistTaps="handled">
          <View style={{ alignItems: 'center', gap: space.md }}>
            <Image source={require('../../assets/images/Jobnator_round.png')} style={{ width: 96, height: 96, borderRadius: 48 }} />
            <Text style={{ color: c.text, fontSize: 30, fontWeight: '800' }}>{t('onboarding.title')}</Text>
            <Text style={{ color: c.muted, textAlign: 'center', fontSize: 15 }}>{t('onboarding.subtitle')}</Text>
          </View>

          <Button label={t('onboarding.scan')} onPress={startScan} icon={<QrCode size={20} color={c.primaryText} />} loading={busy && !manual} />
          <Text style={{ color: c.faint, textAlign: 'center', fontSize: 12 }}>{t('onboarding.scanHint', { url: 'https://<server>' })}</Text>

          {manual ? (
            <Card>
              <Field label={t('onboarding.serverUrl')} value={url} onChangeText={setUrl} autoCapitalize="none" autoCorrect={false} keyboardType="url" placeholder="https://my-app.herokuapp.com" />
              <Field label={t('onboarding.token')} value={token} onChangeText={setToken} autoCapitalize="none" autoCorrect={false} secureTextEntry />
              <Button label={busy ? t('onboarding.connecting') : t('onboarding.connect')} onPress={() => submit(url, token)} loading={busy} disabled={!url || !token} />
            </Card>
          ) : (
            <Button kind="ghost" label={t('onboarding.manual')} onPress={() => setManual(true)} />
          )}

          {error ? <Text style={{ color: c.danger, textAlign: 'center' }}>{error}</Text> : null}

          <View style={{ gap: space.sm, alignItems: 'center' }}>
            <Text style={{ color: c.muted, fontSize: 13 }}>{t('onboarding.language')}</Text>
            <ChipGroup options={APP_LANGUAGES} value={[currentLanguage()]} multiple={false} onChange={([l]) => setAppLanguage(l)} label={(l) => t(`appLanguage.${l}`)} />
          </View>
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  )
}
