import react from '@vitejs/plugin-react'
import { defineConfig } from 'electron-vite'
import { resolve } from 'node:path'

// Everything (including @jobnator/shared and i18next) is bundled, so the packaged app
// doesn't depend on the monorepo's hoisted node_modules.
export default defineConfig({
  main: {
    build: { lib: { entry: resolve(__dirname, 'electron/main.ts') } },
  },
  preload: {
    build: { lib: { entry: resolve(__dirname, 'electron/preload.ts') } },
  },
  renderer: {
    root: '.',
    resolve: { alias: { '@': resolve(__dirname, 'src') } },
    build: { rollupOptions: { input: resolve(__dirname, 'index.html') } },
    plugins: [react()],
  },
})
