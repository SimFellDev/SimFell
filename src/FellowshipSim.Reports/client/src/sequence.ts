import { clock, whole } from './format'
import type { CastReport, HitTakenReport, SimResult } from './simReport'

export interface SequenceHit {
  amount: number
  crit: boolean
}

export interface SequenceRow {
  time: number
  name: string
  iconId: number
  kind?: string
  tip?: string
  hits: SequenceHit[]
  rowClass?: string
}

export interface SequenceOptions {
  auras: boolean
  events: boolean
}

export const rowHeight = 37
export const shownCastWindows = 2

const castWindowSeconds = 30
const hitKind = 'hit'
const fightEndSeconds = 0.05
const headingCharWidth = 1.1

const takenKinds: Partial<Record<HitTakenReport['outcome'], string>> = { Miss: 'missed', Dodge: 'dodged', Parry: 'parried', Block: 'blocked' }

export const hasFightEvents = (result: SimResult) =>
  [result.hitsTaken, result.heals, result.deathEvents].some((events) => events !== undefined && events.length > 0)

export function castWindows(casts: CastReport[]): { start: number; casts: CastReport[] }[] {
  const windows = Map.groupBy(casts, (cast) => Math.trunc(cast.time / castWindowSeconds) * castWindowSeconds)
  return [...windows].map(([start, inWindow]) => ({ start, casts: inWindow }))
}

export function sequenceRows(result: SimResult, options: SequenceOptions): SequenceRow[] {
  const at = (event: { time: number; name: string }) => `${event.time}/${event.name}`
  const hitsAt = Map.groupBy(result.hits ?? [], at)
  const rows: SequenceRow[] = []
  for (const cast of result.casts ?? []) {
    rows.push({ time: cast.time, name: cast.name, iconId: cast.id, hits: hitsAt.get(at(cast)) ?? [] })
    hitsAt.delete(at(cast))
  }
  for (const hits of hitsAt.values()) {
    for (const [id, same] of Map.groupBy(hits, (h) => h.id)) {
      rows.push({ time: same[0]!.time, name: same[0]!.name, iconId: id, kind: hitKind, tip: `Damage ID ${id}`, hits: same })
    }
  }
  if (options.auras) {
    for (const aura of result.buffs ?? []) {
      const spans = aura.spans ?? []
      const row = { name: aura.name, iconId: aura.logId, hits: [], rowClass: 'aura-row' }
      const kind = aura.onTarget ? 'debuff' : 'buff'
      for (let i = 0; i + 1 < spans.length; i += 2) {
        rows.push({ ...row, time: spans[i]!, kind: `${kind} gained` })
        if (spans[i + 1]! < result.durationSeconds - fightEndSeconds) rows.push({ ...row, time: spans[i + 1]!, kind: `${kind} faded` })
      }
    }
  }
  if (options.events) {
    for (const taken of result.hitsTaken ?? []) {
      rows.push({
        time: taken.time,
        name: taken.name,
        iconId: taken.id,
        kind: takenKinds[taken.outcome] ?? 'damage taken',
        tip: `${taken.creature}: ${whole(taken.unmitigated)} unmitigated, ${whole(taken.mitigated)} mitigated, ${whole(taken.absorbed)} absorbed`,
        hits: [{ amount: taken.amount, crit: taken.outcome === 'Crit' }],
        rowClass: 'taken-row',
      })
    }
    for (const heal of result.heals ?? []) {
      rows.push({
        time: heal.time,
        name: heal.name,
        iconId: heal.id,
        kind: heal.isAbsorb ? 'absorb' : 'heal',
        tip: heal.isAbsorb ? `On ${heal.target}` : `On ${heal.target}, ${whole(heal.overheal)} overhealing`,
        hits: [heal],
        rowClass: 'heal-row',
      })
    }
    for (const death of result.deathEvents ?? []) {
      rows.push({
        time: death.time,
        name: `${death.member} died`,
        iconId: death.id,
        kind: 'death',
        tip: `Killed by ${death.name}`,
        hits: [],
        rowClass: 'death-row',
      })
    }
  }
  const order = (row: SequenceRow) => (row.kind === undefined ? 0 : row.kind === hitKind ? 1 : 2)
  return rows.sort((a, b) => a.time - b.time || order(a) - order(b))
}

export function nameHeading({ auras, events }: SequenceOptions): string {
  if (auras) return events ? 'Cast, hit, buff, debuff or event' : 'Cast, hit, buff or debuff'
  return events ? 'Cast, hit or event' : 'Cast or hit'
}

export function columnWidths(rows: SequenceRow[], heading: string) {
  let time = 0
  let name = heading.length * headingCharWidth
  let hits = ''
  let widest = -1
  for (const row of rows) {
    time = Math.max(time, clock(row.time, 2).length)
    name = Math.max(name, row.name.length + ((row.kind?.length ?? 0) * 11) / 13)
    const chars = row.hits.reduce((total, hit) => total + whole(hit.amount).length, 0)
    if (chars + row.hits.length > widest) {
      widest = chars + row.hits.length
      hits = `calc(${chars}ch + ${Math.max(0, row.hits.length - 1) * 10 + 20}px)`
    }
  }
  const timeWidth = `calc(${time}ch + 20px)`
  const nameWidth = `calc(${Math.ceil(name)}ch + 56px)`
  return {
    table: `table-layout: fixed; width: max(100%, ${timeWidth} + ${nameWidth} + ${hits || '20px'})`,
    time: `width: ${timeWidth}`,
    name: `width: ${nameWidth}`,
  }
}
