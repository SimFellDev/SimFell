import type { SimReportData, SimResult } from './simReport'

export const resultOf = (): SimResult => ({
  meanDps: 100,
  minDps: 80,
  maxDps: 120,
  standardDeviation: 5,
  abilityDps: { 'Frost Bolt': 100 },
  iterations: 10,
  durationSeconds: 90,
  timeline: { damage: [], damageLow: [], damageHigh: [], dps: [90, 110], dpsLow: [], dpsHigh: [], rollingSeconds: 10 },
  distribution: { min: 80, max: 120, counts: [4, 6] },
  abilities: [
    { name: 'Frost Bolt', damage: 300, dps: 3, casts: 3, hits: 2, critChance: 0.5, averageHit: 150, id: 5 },
    { name: 'Frost Shard', damage: 100, dps: 1, casts: 0, hits: 2, critChance: 0.5, averageHit: 50, id: 6, group: 'Frost Bolt' },
  ],
  buffs: [
    {
      name: 'Icy Flow',
      onTarget: false,
      uptime: 0.5,
      applications: 2,
      refreshes: 0,
      averageDuration: 10,
      averageStacks: 1,
      maxStacks: 1,
      atMaxStacks: 0,
      averageGap: 0,
      logId: 9,
      spans: [0, 10, 50, 90],
    },
  ],
  casts: [
    { time: 1, name: 'Frost Bolt', id: 5 },
    { time: 40, name: 'Frost Bolt', id: 5 },
    { time: 70, name: 'Frost Bolt', id: 5 },
  ],
  hits: [
    { time: 1, name: 'Frost Bolt', id: 5, amount: 100, crit: false },
    { time: 1, name: 'Frost Bolt', id: 5, amount: 250, crit: true },
    { time: 2, name: 'Frost Swallow', id: 7, amount: 10, crit: false },
    { time: 2, name: 'Frost Swallow', id: 8, amount: 20, crit: false },
  ],
})

export const dataOf = (title: string): SimReportData => ({
  title,
  hero: 'Rime',
  profile: 'rime="hr_rime"',
  result: resultOf(),
  margin: 1,
  marginPercent: 1,
  externalMargin: 0,
  windowSeconds: 10,
  icons: { ids: {}, names: {} },
})
