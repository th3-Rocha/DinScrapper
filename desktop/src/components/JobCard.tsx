import { useState } from 'react'
import type { Job } from '../hooks/useJobs'
import { Card, CardContent } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { CheckCircle2, Circle, MapPin, Clock, Users, Zap, ExternalLink } from "lucide-react"

interface Props {
  job: Job
  isNew: boolean
  index: number
}

const ACCENTS = ['bg-indigo-500', 'bg-cyan-500', 'bg-emerald-500', 'bg-amber-500', 'bg-pink-500']
const TEXT_ACCENTS = ['text-indigo-500', 'text-cyan-500', 'text-emerald-500', 'text-amber-500', 'text-pink-500']
const WORKPLACE: Record<string, string> = { '1': 'On-site', '2': 'Remote', '3': 'Hybrid', Remote: 'Remote', 'On-site': 'On-site', Hybrid: 'Hybrid' }

export function JobCard({ job, isNew, index }: Props) {
  const [applied, setApplied] = useState(false)

  const colorIndex = job.id % ACCENTS.length
  const accentBg = applied ? 'bg-green-500' : ACCENTS[colorIndex]
  const accentText = applied ? 'text-green-500' : TEXT_ACCENTS[colorIndex]
  
  const initial = job.company ? job.company.charAt(0).toUpperCase() : '💼'
  const workplace = WORKPLACE[job.workplaceType] ?? job.workplaceType
  const cleanDesc = job.description ? job.description.replace(/\s+/g, ' ').trim() : ''

  const handleCardClick = (e: React.MouseEvent) => {
    if ((e.target as HTMLElement).closest('.apply-toggle')) return
    window.electron.openUrl(job.link)
  }

  const handleApply = (e: React.MouseEvent) => {
    e.stopPropagation()
    setApplied((v) => !v)
  }

  return (
    <Card 
      className={`relative overflow-hidden cursor-pointer transition-all hover:shadow-md border-l-4 ${applied ? 'border-l-green-500 opacity-70' : isNew ? `border-l-blue-500` : `border-l-transparent`}`}
      onClick={handleCardClick}
      style={{ animationFillMode: 'both', animationDuration: '400ms', animationName: 'fadeIn', animationDelay: `${Math.min(index * 30, 300)}ms` }}
    >
      <div className={`absolute top-0 left-0 w-full h-1 ${accentBg} opacity-20`} />
      
      <CardContent className="p-4 sm:p-5">
        <div className="flex gap-4">
          {/* Avatar */}
          <div className={`flex-shrink-0 w-12 h-12 rounded-xl flex items-center justify-center text-lg font-bold bg-muted border ${accentText} ${applied ? 'border-green-500/30' : 'border-border'}`}>
            {initial}
          </div>

          <div className="flex-1 min-w-0">
            {/* Title & Badges */}
            <div className="flex items-start justify-between gap-2">
              <h3 className={`font-semibold text-base leading-tight truncate ${applied ? 'line-through text-muted-foreground' : 'text-foreground group-hover:text-primary transition-colors'}`}>
                {job.title}
              </h3>
              <div className="flex shrink-0 gap-1.5 items-center">
                {isNew && <Badge className="bg-blue-500">New</Badge>}
                {applied && <Badge variant="outline" className="text-green-500 border-green-500/30 bg-green-500/10">Sent</Badge>}
                <ExternalLink className="h-4 w-4 text-muted-foreground opacity-50 ml-1" />
              </div>
            </div>
            
            {/* Company & Location */}
            <div className="flex items-center gap-2 mt-1.5 text-sm text-muted-foreground truncate">
              <span className="font-medium text-foreground/80">{job.company}</span>
              {job.location && (
                <>
                  <span className="w-1 h-1 rounded-full bg-border" />
                  <span className="truncate">{job.location}</span>
                </>
              )}
            </div>

            {/* Description Preview */}
            {cleanDesc && (
              <p className="mt-3 text-sm text-muted-foreground line-clamp-2 leading-relaxed">
                {cleanDesc}
              </p>
            )}

            {/* Bottom Row */}
            <div className="mt-4 flex flex-wrap items-center justify-between gap-3 pt-3 border-t border-border/50">
              <div className="flex flex-wrap gap-2">
                {workplace && (
                  <Badge variant="secondary" className="font-normal text-xs bg-secondary/50">
                    <MapPin className="mr-1 h-3 w-3 opacity-70" /> {workplace}
                  </Badge>
                )}
                <Badge variant="secondary" className="font-normal text-xs bg-secondary/50">
                  <Clock className="mr-1 h-3 w-3 opacity-70" /> {job.timePosted || 'Recent'}
                </Badge>
                {job.applicantCount && (
                  <Badge variant="secondary" className="font-normal text-xs bg-secondary/50">
                    <Users className="mr-1 h-3 w-3 opacity-70" /> {job.applicantCount}
                  </Badge>
                )}
                {job.isEasyApply && (
                  <Badge variant="outline" className="font-medium text-xs text-amber-500 border-amber-500/30 bg-amber-500/10">
                    <Zap className="mr-1 h-3 w-3 fill-current" /> Easy Apply
                  </Badge>
                )}
              </div>

              {/* Apply Toggle */}
              <button 
                className={`apply-toggle flex items-center gap-1.5 text-sm font-medium transition-colors p-1.5 -m-1.5 rounded-md ${applied ? 'text-green-500 hover:text-green-600' : 'text-muted-foreground hover:text-foreground'}`}
                onClick={handleApply}
              >
                {applied ? <CheckCircle2 className="h-5 w-5" /> : <Circle className="h-5 w-5" />}
                <span>{applied ? 'Applied' : 'Mark applied'}</span>
              </button>
            </div>
          </div>
        </div>
      </CardContent>
    </Card>
  )
}
