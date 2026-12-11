import { expect, test } from 'vitest'
import { mount } from './app'
import { dataOf } from './testData'

test('two reports on one page have section IDs of their own', () => {
  const elements = [document.createElement('div'), document.createElement('div')]
  const reports = elements.map((e) => mount(e, JSON.stringify(dataOf('hr_rime')), 'en-US'))
  const ids = elements.flatMap((e) => [...e.querySelectorAll('[id]')].map((x) => x.id))
  expect(ids.length).toBeGreaterThan(0)
  expect(new Set(ids).size).toBe(ids.length)
  reports.forEach((r) => r.dispose())
  expect(elements.every((e) => e.innerHTML === '')).toBe(true)
})

test('numbers have the format of the locale', () => {
  const element = document.createElement('div')
  const data = dataOf('hr_rime')
  data.result.meanDps = 39574
  const report = mount(element, JSON.stringify(data), 'de-DE')
  expect(element.querySelector('.tile strong')!.textContent).toBe('39.574')
  report.dispose()
  mount(element, JSON.stringify(data), 'en-US').dispose()
})
