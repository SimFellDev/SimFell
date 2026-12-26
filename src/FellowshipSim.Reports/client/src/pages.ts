import { createApp, type App } from 'vue'
import ReportPage from './ReportPage.vue'
import type { SimReportData } from './simReport'

export function keyOf(hash: string): string {
  try {
    return decodeURIComponent(hash.slice(1))
  } catch {
    return ''
  }
}

export function startPages(overview: HTMLElement, report: HTMLElement): () => void {
  const pageTitle = document.title
  let app: App | undefined
  let overviewScroll = 0

  function show() {
    const key = keyOf(location.hash)
    const scripts = document.querySelectorAll<HTMLScriptElement>('script[data-report]')
    const text = [...scripts].find((s) => s.dataset.report === key)?.textContent
    if (!overview.hidden) overviewScroll = window.scrollY
    app?.unmount()
    app = undefined
    overview.hidden = !!text
    report.hidden = !text
    if (text) {
      const data: SimReportData = JSON.parse(text)
      document.title = `${data.title} · ${pageTitle}`
      app = createApp(ReportPage, { data, back: overview.dataset.back ?? 'Back' })
      app.mount(report)
      window.scrollTo(0, 0)
    } else {
      document.title = pageTitle
      window.scrollTo(0, overviewScroll)
    }
  }

  window.addEventListener('hashchange', show)
  if (keyOf(location.hash)) show()
  return () => window.removeEventListener('hashchange', show)
}

export function showOnlyReport(report: HTMLElement) {
  const data: SimReportData = JSON.parse(document.querySelector('script[data-report]')!.textContent!)
  createApp(ReportPage, { data }).mount(report)
}
