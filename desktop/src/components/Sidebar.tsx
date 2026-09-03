import { useState, useEffect } from 'react'
import { useStore } from '../hooks/useStore'
import { Button } from "@/components/ui/button"
import { Switch } from "@/components/ui/switch"
import { Badge } from "@/components/ui/badge"
import { useToast } from "@/hooks/use-toast"
import { Plug, RotateCcw, MonitorPlay, Globe } from "lucide-react"

interface Props { onDisconnect: () => void }
const INTERVALS = [2, 5, 15, 30, 60] as const

export function Sidebar({ onDisconnect }: Props) {
  const { apiUrl, pollInterval, setPollInterval } = useStore()
  const [autostart, setAutostartState] = useState(false)
  const [autoOpenChrome, setAutoOpenChromeState] = useState(false)
  const { toast } = useToast()

  useEffect(() => {
    window.electron.getAutostart().then(setAutostartState)
    window.electron.getAutoOpenChrome().then(setAutoOpenChromeState)
  }, [])

  const handleInterval = async (min: number) => {
    await setPollInterval(min)
    toast({ title: `Polling every ${min} minute${min > 1 ? 's' : ''}` })
  }

  const handleClear = async () => {
    await window.electron.clearSeenJobs()
    toast({ title: 'Seen jobs cleared', description: 'Will re-notify on next poll.' })
  }

  const handleAutostart = async (checked: boolean) => {
    await window.electron.setAutostart(checked)
    setAutostartState(checked)
    toast({ title: checked ? 'Autostart Enabled' : 'Autostart Disabled' })
  }

  const handleAutoOpenChrome = async (checked: boolean) => {
    await window.electron.setAutoOpenChrome(checked)
    setAutoOpenChromeState(checked)
    toast({ title: checked ? 'Chrome Auto-Open Enabled' : 'Chrome Auto-Open Disabled' })
  }

  const handleDisconnect = async () => {
    await window.electron.setApiUrl('')
    onDisconnect()
  }

  return (
    <aside className="w-72 bg-card border-r border-border flex flex-col h-full overflow-y-auto">
      {/* Connection */}
      <div className="p-4 border-b border-border space-y-3">
        <div className="flex items-center justify-between">
          <div className="text-xs font-semibold uppercase text-muted-foreground tracking-wider">Connection</div>
          <Badge variant="default" className="bg-green-500/10 text-green-500 hover:bg-green-500/20 border-green-500/20">Connected</Badge>
        </div>
        <div className="text-xs font-mono text-muted-foreground bg-muted p-2 rounded-md break-all">
          {apiUrl}
        </div>
        <Button variant="outline" size="sm" className="w-full" onClick={handleDisconnect}>
          <Plug className="mr-2 h-4 w-4" /> Disconnect
        </Button>
      </div>

      {/* Polling interval */}
      <div className="p-4 border-b border-border space-y-3">
        <div className="text-xs font-semibold uppercase text-muted-foreground tracking-wider">Poll Interval</div>
        <p className="text-xs text-muted-foreground">How often to check for new jobs in background</p>
        <div className="flex flex-wrap gap-2">
          {INTERVALS.map((m) => (
            <Badge 
              key={m} 
              variant={pollInterval === m ? 'default' : 'secondary'}
              className="cursor-pointer hover:bg-primary/80"
              onClick={() => handleInterval(m)}
            >
              {m < 60 ? `${m}m` : '1h'}
            </Badge>
          ))}
        </div>
      </div>

      {/* Startup */}
      <div className="p-4 border-b border-border space-y-4">
        <div className="text-xs font-semibold uppercase text-muted-foreground tracking-wider">Startup</div>
        
        <div className="flex items-center justify-between">
          <div className="space-y-0.5">
            <div className="text-sm font-medium flex items-center"><MonitorPlay className="mr-2 h-4 w-4 text-muted-foreground"/> Open at login</div>
            <div className="text-xs text-muted-foreground">Launch silently in tray</div>
          </div>
          <Switch checked={autostart} onCheckedChange={handleAutostart} />
        </div>

        <div className="flex items-center justify-between">
          <div className="space-y-0.5">
            <div className="text-sm font-medium flex items-center"><Globe className="mr-2 h-4 w-4 text-muted-foreground"/> Auto Chrome</div>
            <div className="text-xs text-muted-foreground">Instantly open new jobs</div>
          </div>
          <Switch checked={autoOpenChrome} onCheckedChange={handleAutoOpenChrome} />
        </div>
      </div>

      {/* Notifications */}
      <div className="p-4 space-y-3">
        <div className="text-xs font-semibold uppercase text-muted-foreground tracking-wider">Notifications</div>
        <p className="text-xs text-muted-foreground">Reset to get notified again for all jobs.</p>
        <Button variant="secondary" size="sm" className="w-full" onClick={handleClear}>
          <RotateCcw className="mr-2 h-4 w-4" /> Reset Seen Jobs
        </Button>
      </div>

      <div className="mt-auto p-4 border-t border-border text-center">
        <div className="text-xs text-muted-foreground font-medium">Jobnator Desktop</div>
        <div className="text-[10px] text-muted-foreground/50">Stays in tray when closed</div>
      </div>
    </aside>
  )
}
