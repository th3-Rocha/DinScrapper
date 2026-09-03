import { useState } from 'react'
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card"
import { Loader2 } from "lucide-react"

interface Props { onConnected: (url: string) => void }

export function SetupScreen({ onConnected }: Props) {
  const [url, setUrl] = useState('')
  const [testing, setTesting] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const connect = async () => {
    const trimmed = url.trim().replace(/\/$/, '')
    if (!trimmed) return
    setTesting(true); setError(null)
    try {
      const res = await fetch(`${trimmed}/api/settings`, { signal: AbortSignal.timeout(8000) })
      if (!res.ok) throw new Error(`HTTP ${res.status}`)
      await window.electron.setApiUrl(trimmed)
      onConnected(trimmed)
    } catch (e) {
      setError(`Could not connect. Make sure the backend is running. (${e instanceof Error ? e.message : String(e)})`)
    } finally {
      setTesting(false)
    }
  }

  return (
    <div className="flex flex-1 items-center justify-center bg-background p-4">
      <Card className="w-[450px] shadow-2xl">
        <CardHeader className="text-center">
          <div className="mx-auto mb-4 h-16 w-16 overflow-hidden rounded-2xl shadow-lg border border-white/10">
            <img src="../../assets/icon.png" alt="Jobnator" className="h-full w-full object-cover" />
          </div>
          <CardTitle className="text-2xl font-bold tracking-tight">Connect Backend</CardTitle>
          <CardDescription>
            Enter the API URL for your Jobnator backend instance.
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="space-y-2">
            <Input
              type="url"
              placeholder="https://jobnator-backend..."
              value={url}
              onChange={(e) => setUrl(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && connect()}
              disabled={testing}
              autoFocus
            />
          </div>
          {error && (
            <div className="rounded-md bg-destructive/15 p-3 text-sm text-destructive font-medium border border-destructive/20">
              {error}
            </div>
          )}
        </CardContent>
        <CardFooter className="flex flex-col gap-4">
          <Button 
            className="w-full" 
            size="lg" 
            onClick={connect} 
            disabled={testing || !url.trim()}
          >
            {testing ? (
              <><Loader2 className="mr-2 h-4 w-4 animate-spin" /> Connecting...</>
            ) : 'Connect'}
          </Button>
          <p className="text-xs text-center text-muted-foreground">
            Local: <span className="font-semibold text-foreground/80">http://192.168.1.X:5056</span><br/>
            Remote: <span className="font-semibold text-foreground/80">https://yourapp.herokuapp.com</span>
          </p>
        </CardFooter>
      </Card>
    </div>
  )
}
