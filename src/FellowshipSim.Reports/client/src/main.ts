import { start } from '#ui/tooltip/tooltip.js'
import './page.css'
import { startPages } from './pages'

start(document.getElementById('app-tooltip')!)
startPages(document.getElementById('overview')!, document.getElementById('report')!)
