/* eslint-disable @typescript-eslint/no-explicit-any */
import { contextBridge, ipcRenderer } from 'electron'

const on = (channel: string) => (cb: (payload: never) => void) => {
  const listener = (_e: unknown, payload: any) => cb(payload as never)
  ipcRenderer.on(channel, listener)
  return () => { ipcRenderer.removeListener(channel, listener) }
}

contextBridge.exposeInMainWorld('jobnator', {
  call: (path: string, args: unknown[]) => ipcRenderer.invoke('api', path, args),
  getPrefs: () => ipcRenderer.invoke('prefs:get'),
  setPrefs: (patch: unknown) => ipcRenderer.invoke('prefs:set', patch),
  connect: (url: string, token: string) => ipcRenderer.invoke('connect', url, token),
  disconnect: () => ipcRenderer.invoke('disconnect'),
  openUrl: (url: string) => ipcRenderer.invoke('open-url', url),
  pollNow: () => ipcRenderer.invoke('poll-now'),
  onJobsChanged: on('jobs-changed'),
  onPoll: on('poll'),
  onOpenJob: on('open-job'),
})
