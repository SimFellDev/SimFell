import { fileURLToPath } from 'node:url'
import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vitest/config'

const path = (relative: string) => fileURLToPath(new URL(relative, import.meta.url))

export default defineConfig(({ command }) => ({
  plugins: [vue()],
  define: command === 'build' ? { 'process.env.NODE_ENV': '"production"' } : {},
  resolve: { alias: { '#ui': path('../../FellowshipSim.UI/wwwroot') } },
  build: {
    lib: { entry: path('src/main.ts'), formats: ['iife'], name: 'SimFellReport', fileName: () => 'report.js', cssFileName: 'report' },
  },
  test: { environment: 'happy-dom' },
}))
