import { start } from '#ui/tooltip/tooltip.js'
import './page.css'
import { showOnlyReport, startPages } from './pages'

start(document.getElementById('app-tooltip')!)
const overview = document.getElementById('overview')
const report = document.getElementById('report')!
if (overview) startPages(overview, report)
else showOnlyReport(report)
