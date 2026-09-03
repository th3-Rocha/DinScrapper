import { useState, useEffect } from 'react'
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { useToast } from "@/hooks/use-toast"
import { ArrowLeft, Save, Rocket, AlertTriangle, Trash2, Loader2, MapPin, Search } from "lucide-react"

interface BackendSettings {
  keywords: string;
  location: string;
  workplaceType: number;
  scrapeIntervalMinutes: number;
}

const KEYWORD_PRESETS = [
  { label: 'C# / .NET', value: 'title:(C# OR .NET)', strict: false },
  { label: 'Strict C#', value: 'title:("C#" OR ".NET")', strict: true },
  { label: 'Backend', value: 'title:(Backend)', strict: false },
  { label: 'Frontend', value: 'title:(Frontend OR React OR Angular OR Vue)', strict: false },
]

const WORKPLACE_OPTIONS = [
  { value: 1, label: 'Presencial', desc: 'On-site', icon: '🏢' },
  { value: 2, label: 'Remoto', desc: 'Remote', icon: '🏠' },
  { value: 3, label: 'Híbrido', desc: 'Hybrid', icon: '🚗' },
]

const INTERVAL_OPTIONS = [
  { value: 15, label: '15m' },
  { value: 30, label: '30m' },
  { value: 60, label: '1h' },
  { value: 180, label: '3h' },
]

export function SettingsPage({ onBack }: { onBack: () => void }) {
  const [settings, setSettings] = useState<BackendSettings>({
    keywords: '', location: '', workplaceType: 2, scrapeIntervalMinutes: 30
  })
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [scraping, setScraping] = useState(false)
  const [deleting, setDeleting] = useState(false)
  const [confirmDelete, setConfirmDelete] = useState(false)
  const { toast } = useToast()

  useEffect(() => {
    window.electron.fetchSettings().then((data) => {
      if (data) setSettings(data)
      setLoading(false)
    })
  }, [])

  const handleSave = async () => {
    setSaving(true)
    try {
      await window.electron.saveSettings(settings)
      toast({ title: '✅ Settings saved!' })
    } catch {
      toast({ title: '❌ Failed to save settings', variant: 'destructive' })
    } finally {
      setSaving(false)
    }
  }

  const handleScrape = async () => {
    setScraping(true)
    await window.electron.triggerScrape()
    toast({ title: '🚀 Scrape triggered!' })
    setTimeout(() => setScraping(false), 3000)
  }

  const handleDeleteAll = async () => {
    if (!confirmDelete) { setConfirmDelete(true); return }
    setDeleting(true)
    try {
      await window.electron.deleteAllJobs()
      toast({ title: '🗑️ All jobs deleted' })
      setConfirmDelete(false)
    } catch {
      toast({ title: '❌ Failed to delete jobs', variant: 'destructive' })
    } finally {
      setDeleting(false)
    }
  }

  if (loading) return (
    <div className="flex flex-1 items-center justify-center">
      <Loader2 className="h-8 w-8 animate-spin text-primary" />
    </div>
  )

  return (
    <div className="flex flex-1 flex-col overflow-hidden bg-background">
      {/* Header */}
      <div className="flex items-center justify-between border-b border-border p-4 bg-card">
        <div className="flex items-center gap-4">
          <Button variant="ghost" size="sm" onClick={onBack}>
            <ArrowLeft className="mr-2 h-4 w-4" /> Back
          </Button>
          <div>
            <h2 className="text-lg font-bold">Settings</h2>
            <p className="text-xs text-muted-foreground">Configure your LinkedIn job search</p>
          </div>
        </div>
        <div className="flex gap-2">
          <Button variant="secondary" size="sm" onClick={handleScrape} disabled={scraping}>
            {scraping ? <Loader2 className="mr-2 h-4 w-4 animate-spin" /> : <Rocket className="mr-2 h-4 w-4" />}
            {scraping ? 'Scraping...' : 'Scrape Now'}
          </Button>
          <Button size="sm" onClick={handleSave} disabled={saving}>
            {saving ? <Loader2 className="mr-2 h-4 w-4 animate-spin" /> : <Save className="mr-2 h-4 w-4" />}
            {saving ? 'Saving...' : 'Save Settings'}
          </Button>
        </div>
      </div>

      <div className="flex-1 overflow-y-auto p-6 space-y-6">
        {/* Keywords */}
        <Card>
          <CardHeader>
            <CardTitle className="flex items-center text-base"><Search className="mr-2 h-4 w-4"/> Keywords</CardTitle>
            <CardDescription>LinkedIn search query. Use presets or write your own.</CardDescription>
          </CardHeader>
          <CardContent className="space-y-4">
            <div className="flex flex-wrap gap-2">
              {KEYWORD_PRESETS.map((p) => (
                <Badge 
                  key={p.label}
                  variant="secondary"
                  className={`cursor-pointer hover:bg-primary/80 ${p.strict ? 'border-yellow-500/50 text-yellow-500' : ''}`}
                  onClick={() => setSettings((s) => ({ ...s, keywords: p.value }))}
                >
                  {p.strict && '★ '}{p.label}
                </Badge>
              ))}
            </div>
            <div className="space-y-2">
              <label className="text-sm font-medium">Custom query</label>
              <textarea
                className="flex w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-50 min-h-[80px] font-mono"
                value={settings.keywords}
                onChange={(e) => setSettings((s) => ({ ...s, keywords: e.target.value }))}
                placeholder='e.g. title:("C#" OR ".NET") OR "backend developer"'
              />
            </div>
          </CardContent>
        </Card>

        <div className="grid grid-cols-2 gap-6">
          {/* Location */}
          <Card>
            <CardHeader>
              <CardTitle className="flex items-center text-base"><MapPin className="mr-2 h-4 w-4"/> Location</CardTitle>
              <CardDescription>City, state or country</CardDescription>
            </CardHeader>
            <CardContent>
              <Input
                type="text"
                placeholder="e.g. Brazil, São Paulo, Remote"
                value={settings.location}
                onChange={(e) => setSettings((s) => ({ ...s, location: e.target.value }))}
              />
            </CardContent>
          </Card>

          {/* Workplace Type */}
          <Card>
            <CardHeader>
              <CardTitle className="flex items-center text-base">🏢 Workplace Type</CardTitle>
              <CardDescription>Filter by work arrangement</CardDescription>
            </CardHeader>
            <CardContent>
              <div className="flex flex-col gap-2">
                {WORKPLACE_OPTIONS.map((opt) => (
                  <div
                    key={opt.value}
                    onClick={() => setSettings((s) => ({ ...s, workplaceType: opt.value }))}
                    className={`flex items-center p-3 rounded-lg border cursor-pointer transition-colors ${
                      settings.workplaceType === opt.value 
                        ? 'border-primary bg-primary/10' 
                        : 'border-border hover:bg-muted'
                    }`}
                  >
                    <span className="text-xl mr-3">{opt.icon}</span>
                    <div className="flex-1">
                      <div className="text-sm font-semibold">{opt.label}</div>
                      <div className="text-xs text-muted-foreground">{opt.desc}</div>
                    </div>
                    {settings.workplaceType === opt.value && (
                      <div className="text-primary text-sm font-bold">✓</div>
                    )}
                  </div>
                ))}
              </div>
            </CardContent>
          </Card>
        </div>

        {/* Scrape interval */}
        <Card>
          <CardHeader>
            <CardTitle className="text-base">⏱ Auto-Scrape Interval</CardTitle>
            <CardDescription>How often the backend automatically scrapes LinkedIn</CardDescription>
          </CardHeader>
          <CardContent>
            <div className="flex flex-wrap gap-2">
              {INTERVAL_OPTIONS.map((opt) => (
                <Badge
                  key={opt.value}
                  variant={settings.scrapeIntervalMinutes === opt.value ? 'default' : 'secondary'}
                  className="cursor-pointer hover:bg-primary/80"
                  onClick={() => setSettings((s) => ({ ...s, scrapeIntervalMinutes: opt.value }))}
                >
                  {opt.label}
                </Badge>
              ))}
            </div>
          </CardContent>
        </Card>

        {/* Danger zone */}
        <Card className="border-destructive/30 bg-destructive/5">
          <CardHeader>
            <CardTitle className="flex items-center text-base text-destructive"><AlertTriangle className="mr-2 h-4 w-4"/> Danger Zone</CardTitle>
            <CardDescription>Permanently delete all scraped jobs. Cannot be undone.</CardDescription>
          </CardHeader>
          <CardContent className="flex gap-2">
            <Button
              variant={confirmDelete ? "destructive" : "outline"}
              className={confirmDelete ? "" : "text-destructive hover:bg-destructive/10"}
              onClick={handleDeleteAll}
              disabled={deleting}
            >
              {deleting ? (
                <><Loader2 className="mr-2 h-4 w-4 animate-spin" /> Deleting...</>
              ) : confirmDelete ? (
                '⚠️ Click again to confirm'
              ) : (
                <><Trash2 className="mr-2 h-4 w-4"/> Delete All Jobs</>
              )}
            </Button>
            {confirmDelete && (
              <Button variant="ghost" onClick={() => setConfirmDelete(false)}>Cancel</Button>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
