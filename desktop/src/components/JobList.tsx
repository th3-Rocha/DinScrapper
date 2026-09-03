import { useState } from 'react'
import { JobCard } from './JobCard'
import { useJobs, type FilterMode, type ActiveTab } from '../hooks/useJobs'
import { Button } from "@/components/ui/button"
import { Badge } from "@/components/ui/badge"
import { Rocket, RotateCcw, AlertTriangle, Search } from "lucide-react"

export function JobList() {
  const {
    jobs, loading, error, reload,
    filter, setFilter,
    activeTab, setActiveTab,
    tabCounts, newJobIds, lastPoll, isScraping,
  } = useJobs()

  const [scraping, setScraping] = useState(false)

  const handleScrape = async () => {
    setScraping(true)
    await window.electron.triggerScrape()
    setTimeout(() => setScraping(false), 3000)
  }

  const FILTERS: { key: FilterMode; label: string }[] = [
    { key: 'ALL', label: 'Scraped' },
    { key: 'FEWEST_APPLICANTS', label: 'Applicants' },
    { key: 'RECENT_POSTED', label: 'Recent' },
  ]

  const TABS: { key: ActiveTab; label: string }[] = [
    { key: 'LOCAL', label: 'Local' },
    { key: 'ENGLISH', label: 'EN' },
    { key: 'UNDEFINED', label: 'Indefinido' },
  ]

  const pollText = lastPoll
    ? lastPoll.ok
      ? lastPoll.newCount > 0
        ? `${lastPoll.newCount} new jobs found · ${lastPoll.total} total`
        : `No new jobs · ${lastPoll.total} total`
      : 'Last poll failed — check connection'
    : 'Waiting for first poll…'

  return (
    <div className="flex-1 flex flex-col min-w-0 bg-background relative">
      {(scraping || isScraping) && (
        <div className="absolute top-0 left-0 right-0 h-1 bg-primary/20 overflow-hidden z-10">
          <div className="h-full bg-primary animate-[pulse_2s_cubic-bezier(0.4,0,0.6,1)_infinite] w-1/3" />
        </div>
      )}

      {/* Header */}
      <div className="p-4 border-b border-border bg-card/50 backdrop-blur sticky top-0 z-10">
        <div className="flex items-start justify-between">
          <div>
            <div className="flex items-center gap-2">
              <h1 className="text-xl font-bold tracking-tight">Jobs</h1>
              {jobs.length > 0 && <Badge variant="secondary" className="font-mono">{jobs.length}</Badge>}
              {newJobIds.size > 0 && <Badge variant="default" className="bg-blue-500 hover:bg-blue-600">+{newJobIds.size} new</Badge>}
            </div>
            <p className="text-xs text-muted-foreground mt-1">{pollText}</p>
          </div>
          
          <div className="flex items-center gap-2">
            <div className="flex bg-muted/50 rounded-lg p-1 mr-2">
              {FILTERS.map((f) => (
                <button 
                  key={f.key} 
                  className={`text-xs px-3 py-1.5 rounded-md transition-colors ${filter === f.key ? 'bg-background shadow-sm font-medium text-foreground' : 'text-muted-foreground hover:text-foreground'}`}
                  onClick={() => setFilter(f.key)}
                >
                  {f.label}
                </button>
              ))}
            </div>
            <Button variant="outline" size="icon" className="h-8 w-8" onClick={reload} disabled={loading}>
              <RotateCcw className={`h-4 w-4 ${loading ? 'animate-spin' : ''}`} />
            </Button>
            <Button size="sm" className="h-8" onClick={handleScrape} disabled={scraping || isScraping}>
              <Rocket className={`mr-2 h-4 w-4 ${scraping || isScraping ? 'animate-bounce' : ''}`} />
              {scraping || isScraping ? 'Scraping...' : 'Scrape Now'}
            </Button>
          </div>
        </div>

        {/* Tabs */}
        <div className="flex mt-6 gap-6 border-b border-border">
          {TABS.map((t) => (
            <button
              key={t.key}
              className={`pb-3 text-sm font-medium transition-colors relative flex items-center gap-2 ${activeTab === t.key ? 'text-foreground' : 'text-muted-foreground hover:text-foreground/80'}`}
              onClick={() => setActiveTab(t.key)}
            >
              {t.label}
              {tabCounts[t.key] > 0 && (
                <Badge variant={activeTab === t.key ? "default" : "secondary"} className="h-5 px-1.5 text-[10px]">
                  {tabCounts[t.key]}
                </Badge>
              )}
              {activeTab === t.key && (
                <div className="absolute bottom-[-1px] left-0 right-0 h-0.5 bg-primary" />
              )}
            </button>
          ))}
        </div>
      </div>

      {/* Content */}
      <div className="flex-1 overflow-y-auto p-4 md:p-6 bg-muted/20">
        {loading ? (
          <div className="flex flex-col items-center justify-center h-full text-muted-foreground gap-4">
            <div className="animate-spin rounded-full h-8 w-8 border-b-2 border-primary"></div>
            Loading jobs...
          </div>
        ) : error ? (
          <div className="flex flex-col items-center justify-center h-full text-destructive gap-3 text-center">
            <AlertTriangle className="h-10 w-10 opacity-80" />
            <h3 className="font-semibold text-lg">Connection Error</h3>
            <p className="text-sm opacity-80 max-w-sm">{error}</p>
            <Button variant="outline" onClick={reload} className="mt-4">Try Again</Button>
          </div>
        ) : jobs.length === 0 ? (
          <div className="flex flex-col items-center justify-center h-full text-muted-foreground gap-3">
            <Search className="h-10 w-10 opacity-20" />
            <h3 className="font-medium">No jobs in this tab</h3>
            <p className="text-sm opacity-60">
              {activeTab === 'LOCAL' && 'No local-language jobs found yet.'}
              {activeTab === 'ENGLISH' && 'No English jobs found yet.'}
              {activeTab === 'UNDEFINED' && 'No unclassified jobs.'}
            </p>
            <Button onClick={handleScrape} className="mt-4"><Rocket className="mr-2 h-4 w-4"/>Scrape Now</Button>
          </div>
        ) : (
          <div className="grid gap-4 max-w-4xl mx-auto">
            {jobs.map((job, i) => (
              <JobCard key={job.id} job={job} isNew={newJobIds.has(job.id)} index={i} />
            ))}
          </div>
        )}
      </div>
    </div>
  )
}
