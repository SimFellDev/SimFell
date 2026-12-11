import type { AbilityReport, HealingReport } from './simReport'

export interface AbilityGroup {
  row: AbilityReport
  parts: AbilityReport[]
}

export interface AbilityColumns {
  hits: string
  averageHit: string
  averageHitTip: string
  rate: string
  kind: string
  critTip: string
}

export interface Overheal {
  byName: Map<string, number>
  all?: number
}

export const damageColumns: AbilityColumns = {
  hits: 'Hits',
  averageHit: 'Avg hit',
  averageHitTip: 'Damage per hit, crits included',
  rate: 'DPS',
  kind: 'damage',
  critTip: "The hits' mean chance to crit (steadier than the crits rolled)",
}

export const healingColumns: AbilityColumns = {
  hits: 'Heals',
  averageHit: 'Avg heal',
  averageHitTip: 'Healing per heal or absorb, crits included',
  rate: 'HPS',
  kind: 'healing',
  critTip: 'The share of the heals that were critical hits',
}

export const sum = <T>(rows: T[], value: (row: T) => number) => rows.reduce((total, row) => total + value(row), 0)

export const most = <T>(rows: T[], value: (row: T) => number) => rows.reduce((top, row) => Math.max(top, value(row)), 0)

export const descending = <T>(rows: T[], value: (row: T) => number) => [...rows].sort((a, b) => value(b) - value(a))

export function abilityGroups(abilities: AbilityReport[]): AbilityGroup[] {
  const groups = abilities
    .filter((a) => a.group === undefined)
    .map((a): AbilityGroup => {
      const others = abilities.filter((p) => p.group === a.name)
      if (others.length === 0) return { row: a, parts: [] }
      const withDamage = [...others, a].filter((p) => p.damage > 0)
      const parts = descending(withDamage, (p) => p.damage)
      const damage = sum(parts, (p) => p.damage)
      const hits = sum(parts, (p) => p.hits)
      const row = {
        name: a.name,
        damage,
        dps: sum(parts, (p) => p.dps),
        casts: a.casts,
        hits,
        critChance: hits > 0 ? sum(parts, (p) => p.critChance * p.hits) / hits : 0,
        averageHit: hits > 0 ? damage / hits : 0,
        id: a.id !== 0 ? a.id : (parts[0]?.id ?? 0),
      }
      return { row, parts }
    })
  return descending(groups, (g) => g.row.damage)
}

export function healingGroups(rows: HealingReport[], self: boolean, duration: number): AbilityGroup[] {
  const abilities = rows.map((h): AbilityReport => {
    const damage = self ? h.heroAmount + h.heroAbsorbed : h.amount + h.absorbed
    const heals = self ? h.heroHeals : h.heals
    const selfHits = heals > 0 ? heals : h.heroAbsorbed > 0 ? h.absorbApplications : 0
    const hits = self ? selfHits : heals + h.absorbApplications
    return {
      name: h.name,
      damage,
      dps: duration > 0 ? damage / duration : 0,
      casts: h.casts,
      hits,
      critChance: h.heals > 0 ? h.crits / h.heals : 0,
      averageHit: hits > 0 ? damage / hits : 0,
      id: h.id,
    }
  })
  const healed = abilities.filter((a) => a.damage > 0)
  return descending(healed, (a) => a.damage).map((row) => ({ row, parts: [] }))
}

export function overhealOf(rows: HealingReport[], self: boolean): Overheal {
  const over = (h: HealingReport) => (self ? h.heroOverheal : h.overheal)
  const healed = (h: HealingReport) => (self ? h.heroAmount : h.amount)
  const raw = (h: HealingReport) => healed(h) + over(h)
  const byName = new Map(rows.filter((h) => raw(h) > 0).map((h) => [h.name, over(h) / raw(h)]))
  const total = sum(rows, raw)
  return { byName, all: total > 0 ? sum(rows, over) / total : undefined }
}
