import { fileURLToPath } from 'node:url'
import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vitest/config'

const path = (relative: string) => fileURLToPath(new URL(relative, import.meta.url))

export default defineConfig(({ command, mode }) => ({
  plugins: [vue()],
  define: command === 'build' ? { 'process.env.NODE_ENV': '"production"' } : {},
  resolve: { alias: { '#ui': path('../../FellowshipSim.UI/wwwroot') } },
  build: {
    outDir: path(mode === 'app' ? '../../FellowshipSim.UI/wwwroot/lib/report' : 'dist'),
    emptyOutDir: true,
    lib: {
      entry: path(mode === 'app' ? 'src/app.ts' : 'src/main.ts'),
      formats: [mode === 'app' ? 'es' : 'iife'],
      name: 'SimFellReport',
      fileName: () => 'report.js',
      cssFileName: 'report',
    },
  },
  test: { environment: 'happy-dom' },
}))
