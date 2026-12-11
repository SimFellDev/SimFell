import { createApp } from 'vue'
import { setLocale } from './format'
import './report.css'
import SimReport from './SimReport.vue'

let mounted = 0

export function mount(element: HTMLElement, json: string, locale: string) {
  setLocale(locale)
  const app = createApp(SimReport, { data: JSON.parse(json), prefix: `report-${++mounted}` })
  app.mount(element)
  return { dispose: () => app.unmount() }
}
