import { expect, test } from 'vitest'
import { abilityGroups } from './abilities'
import { bars, binOf, nice, rolling } from './charts'
import { clock } from './format'
import { resultOf } from './testData'

test.each([
  [0, 1],
  [390, 400],
  [39574, 40000],
  [130, 160],
])('the axis of %d has its top at %d', (max, top) => {
  expect(nice(max)).toBe(top)
})

test('a rolling value is the mean of the window before it', () => {
  expect(rolling([1, 2, 3, 4], 2)).toEqual([1, 1.5, 2.5, 3.5])
})

test('a bar names its range and fights', () => {
  const distribution = { min: 0, max: 200, counts: [1, 3] }
  expect(bars(distribution, 'DPS').map((b) => b.tip)).toEqual(['0 – 100 DPS: 1 fight', '100 – 200 DPS: 3 fights'])
  expect([binOf(distribution, 99), binOf(distribution, 200)]).toEqual([0, 1])
})

test.each([
  [59.999, 2, '1:00.00'],
  [75.5, 2, '1:15.50'],
  [75.9, 0, '1:15'],
])('%d seconds to %d decimals is %s', (time, decimals, text) => {
  expect(clock(time, decimals)).toBe(text)
})

test('a group has the damage of its sources', () => {
  const [group] = abilityGroups(resultOf().abilities!)
  expect(group!.row).toMatchObject({ name: 'Frost Bolt', damage: 400, hits: 4, averageHit: 100 })
  expect(group!.parts.map((p) => p.name)).toEqual(['Frost Bolt', 'Frost Shard'])
})
