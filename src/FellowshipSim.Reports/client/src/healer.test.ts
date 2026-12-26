import { expect, test } from 'vitest'
import { mount } from './app'
import type { SimReportData } from './simReport'
import { dataOf } from './testData'

const healerData = (): SimReportData => {
  const data = dataOf('sylvie')
  data.hero = 'Sylvie'
  data.result.meanHps = 10_000
  data.result.deaths = {
    deaths: 4.5,
    fightsWithDeath: 0.95,
    firstDeathTime: 65,
    secondsDead: 0,
    byAbility: [
      { name: 'boss_aoe', id: 0, deaths: 3 },
      { name: 'boss_spell_not_tank', id: 0, deaths: 1.5 },
    ],
  }
  data.result.partyDeaths = {
    members: [
      { name: 'Helena', deaths: 5, byAbility: [{ name: 'boss_aoe', id: 0, deaths: 5 }] },
      { name: 'Mara', deaths: 0, byAbility: [] },
    ],
  }
  data.result.healingDeficit = {
    perSecond: 900,
    heroPerSecond: 400,
    members: [
      { name: 'Helena', perSecond: 500 },
      { name: 'Mara', perSecond: 0 },
    ],
    timeline: [0, 800, 1000],
  }
  return data
}

const mounted = (data: SimReportData) => {
  const element = document.createElement('div')
  const report = mount(element, JSON.stringify(data), 'en-US')
  return { element, report }
}

const rowsOf = (table: Element | null) => [...table!.querySelectorAll('tbody tr')].map((r) => [...r.querySelectorAll('td')].map((c) => c.textContent))

test("a healer's deaths have the hero, each party member and the party, with the healing deficit of each", () => {
  const { element, report } = mounted(healerData())
  const section = element.querySelector('[id$="-deaths"]')!
  expect(rowsOf(section.querySelector('table.party-deaths'))).toEqual([
    ['Sylvie', '4.50', '400'],
    ['Helena', '5.00', '500'],
    ['Mara', '0.00', '0'],
    ['Party', '9.50', '900'],
  ])
  expect(rowsOf(section.querySelector('table.death-causes'))).toEqual([
    ['boss_aoe', '8.00', '3.00', '5.00', '0.00'],
    ['boss_spell_not_tank', '1.50', '1.50', '0.00', '0.00'],
  ])
  expect(section.textContent).toContain('First death at 1:05')
  expect(section.textContent).not.toContain('s dead a fight')
  expect(element.querySelector('[id$="-deficit"]')!.textContent).toContain('Healing deficit')
  report.dispose()
})

test("a healer's summary has the hero's deaths, the party's and the healing deficit, and no external healing", () => {
  const { element, report } = mounted(healerData())
  const tiles = [...element.querySelectorAll('[id$="-summary"] .tile')].map((t) => t.textContent!)
  const deaths = tiles.find((t) => t.includes('Deaths'))!
  expect(deaths).toContain('4.5')
  expect(deaths).toContain('9.5 in the party')
  expect(tiles.find((t) => t.includes('Healing deficit'))!).toContain('900')
  expect(tiles.some((t) => t.includes('EHRPS'))).toBe(false)
  expect(element.querySelector('[id$="-tank"]')).toBeNull()
  report.dispose()
})

test("a healer's report saved before the healing deficit has its deaths and its seconds dead", () => {
  const data = healerData()
  delete data.result.healingDeficit
  data.result.deaths!.secondsDead = 240
  data.result.partyDeaths!.members = [{ name: 'Helena', deaths: 1 }]
  const { element, report } = mounted(data)
  const section = element.querySelector('[id$="-deaths"]')!
  expect(section.textContent).toContain('240 s dead a fight')
  expect(section.querySelector('table.party-deaths')).toBeNull()
  expect(section.textContent).toContain('Helena')
  expect(element.querySelector('[id$="-deficit"]')).toBeNull()
  report.dispose()
})
