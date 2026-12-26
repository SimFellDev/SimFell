import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, expect, test } from 'vitest'
import { showOnlyReport, startPages } from './pages'
import { dataOf } from './testData'

let stop: () => void

async function go(hash: string) {
  location.hash = hash
  window.dispatchEvent(new Event('hashchange'))
  await flushPromises()
}

const report = () => document.getElementById('report')!
const buttonNamed = (text: string) => [...report().querySelectorAll('button')].find((b) => b.textContent!.includes(text))!

beforeEach(() => {
  document.body.innerHTML = '<div id="overview" data-back="Back to all profiles"></div><div id="report" hidden></div>'
  for (const key of ['hr_rime', 'a <b>']) {
    const script = document.createElement('script')
    script.type = 'application/json'
    script.dataset.report = key
    script.textContent = JSON.stringify(dataOf(key))
    document.body.append(script)
  }
  stop = startPages(document.getElementById('overview')!, report())
})

afterEach(async () => {
  await go('')
  stop()
})

test('the address of a profile has its sim report, and the address without one has the overview', async () => {
  await go('#hr_rime')
  expect(document.getElementById('overview')!.hidden).toBe(true)
  expect(report().querySelector('h1')!.textContent).toBe('hr_rime')
  expect(document.title).toContain('hr_rime')
  expect(report().querySelector('.back')!.textContent).toContain('Back to all profiles')
  await go('#a%20%3Cb%3E')
  expect(report().querySelector('h1')!.textContent).toBe('a <b>')
  await go('')
  expect(document.getElementById('overview')!.hidden).toBe(false)
  expect(report().hidden).toBe(true)
})

test('the outline has each section of the report', async () => {
  await go('#hr_rime')
  expect([...report().querySelectorAll('.outline a')].map((a) => a.textContent)).toEqual([
    'Summary',
    'DPS',
    'DPS distribution',
    'Damage by ability',
    'Cast sequence',
    'Buffs',
    'Advanced',
  ])
  expect([...report().querySelectorAll('.outline a')].every((a) => document.getElementById(a.getAttribute('href')!.slice(1)))).toBe(true)
})

test('a report with overrides has their notice first, and one without them has none', async () => {
  await go('#hr_rime')
  expect(report().querySelector('.override-notice')).toBeNull()
  await go('')
  const data = dataOf('hr_rime')
  data.result.overrides = [
    { line: 'override.ability.frost_bolt.coefficient', record: 'Frost Bolt', value: 'coefficient', default: 2.017, amount: 2.2 },
    { line: 'override.ability.frost_bolt.cast_time', record: 'Frost Bolt', value: 'cast_time', default: 1.5, amount: 0.0125 },
  ]
  document.querySelector<HTMLScriptElement>('script[data-report="hr_rime"]')!.textContent = JSON.stringify(data)
  await go('#hr_rime')
  const notice = report().querySelector('.report-body')!.firstElementChild!
  expect(notice.querySelector('h3')!.textContent).toBe('Overridden game values')
  expect([...notice.querySelectorAll('tr')].map((r) => [...r.children].map((c) => c.textContent))).toEqual([
    ['Value', 'Game', 'Sim'],
    ['Frost Bolt coefficient', '2.017', '2.2'],
    ['Frost Bolt cast time', '1.5', '0.0125'],
  ])
})

test('a group of abilities opens and closes', async () => {
  await go('#hr_rime')
  buttonNamed('Frost Bolt').click()
  await flushPromises()
  expect(report().querySelector('tr.part:last-of-type, tr.part + tr.part')!.textContent).toContain('Frost Shard')
  buttonNamed('Collapse all').click()
  await flushPromises()
  expect(report().querySelector('tr.part')).toBeNull()
})

test('the cast sequence shows the whole fight, and its list mode every cast and hit', async () => {
  await go('#hr_rime')
  expect(report().querySelectorAll('.cast-row').length).toBe(2)
  buttonNamed('Show the whole fight').click()
  await flushPromises()
  expect(report().querySelectorAll('.cast-row').length).toBe(3)
  report().querySelector<HTMLInputElement>('.switch input')!.click()
  await flushPromises()
  expect(report().querySelectorAll('.cast-table tbody tr').length).toBe(5)
})

test('a page of one report has it without a way back', () => {
  showOnlyReport(report())
  expect(report().querySelector('h1')!.textContent).toBe('hr_rime')
  expect(report().querySelector('.back')).toBeNull()
})
