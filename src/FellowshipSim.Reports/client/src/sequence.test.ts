import { expect, test } from 'vitest'
import { castWindows, sequenceRows } from './sequence'
import { resultOf } from './testData'

test('a cast has the hits of its name at its time', () => {
  const rows = sequenceRows(resultOf(), { auras: false, events: false })
  expect(rows[0]).toMatchObject({ time: 1, name: 'Frost Bolt' })
  expect(rows[0]!.hits.map((h) => h.amount)).toEqual([100, 250])
})

test('hits away from a cast are a line for each damage ID', () => {
  const rows = sequenceRows(resultOf(), { auras: false, events: false })
  expect(rows.filter((r) => r.kind === 'hit').map((r) => r.iconId)).toEqual([7, 8])
})

test("an aura's end with the fight has no line", () => {
  const rows = sequenceRows(resultOf(), { auras: true, events: false })
  expect(rows.filter((r) => r.rowClass === 'aura-row').map((r) => [r.time, r.kind])).toEqual([
    [0, 'buff gained'],
    [10, 'buff faded'],
    [50, 'buff gained'],
  ])
})

test('the casts are in windows of 30 seconds', () => {
  expect(castWindows(resultOf().casts!).map((w) => [w.start, w.casts.length])).toEqual([
    [0, 1],
    [30, 1],
    [60, 1],
  ])
})
