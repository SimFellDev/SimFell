import { short, whole } from './format'
import type { DpsDistribution } from './simReport'

export const height = 240

const px = (value: number, decimals = 1) => String(Number(value.toFixed(decimals)))

export function nice(max: number): number {
  if (max <= 0) return 1
  const step = max / 4
  const power = 10 ** Math.floor(Math.log10(step))
  return ([1, 1.5, 2, 2.5, 3, 4, 5, 6, 8].find((m) => m * power >= step) ?? 10) * power * 4
}

const quarters = (top: number, text: (value: number) => string) => [4, 3, 2, 1, 0].map((i) => text((top * i) / 4))

export const shortTicks = (top: number) => quarters(top, short)

export const wholeTicks = (top: number) => quarters(top, whole)

export const y = (value: number, top: number) => px(height - (value / top) * height)

export function line(values: number[], top: number): string {
  const step = values.length > 1 ? 1000 / (values.length - 1) : 0
  return values.map((value, i) => `${i === 0 ? 'M' : 'L'}${px(i * step)} ${y(value, top)}`).join(' ')
}

export function rolling(perSecond: number[], window: number): number[] {
  let sum = 0
  return perSecond.map((value, i) => {
    sum += value - (i >= window ? perSecond[i - window]! : 0)
    return sum / Math.min(i + 1, window)
  })
}

export const countTop = (counts: number[]) => Math.max(1, Math.ceil(nice(Math.max(...counts)) / 4)) * 4

export function timeLabels(length: number): { text: string; left: string }[] {
  const step = [15, 30, 60, 120, 300, 600].find((s) => Math.trunc(length / s) <= 10) ?? 600
  const labels = []
  for (let t = 0; t < length; t += step) {
    const left = length <= 1 ? 0 : Math.min((t * 100) / (length - 1), 100)
    labels.push({ text: `${Math.trunc(t / 60)}:${String(t % 60).padStart(2, '0')}`, left: `${px(left, 2)}%` })
  }
  return labels
}

export function binOf({ min, max, counts }: DpsDistribution, value: number): number {
  return max > min ? Math.min(Math.max(Math.trunc(((value - min) / (max - min)) * counts.length), 0), counts.length - 1) : 0
}

export function bars({ min, max, counts }: DpsDistribution, unit: string) {
  const top = countTop(counts)
  const width = 1000 / counts.length
  const span = (max - min) / counts.length
  return counts.map((fights, i) => {
    const size = (fights / top) * height
    return {
      x: px(i * width + Math.min(2, width / 4), 2),
      y: px(height - size, 2),
      width: px(width - Math.min(4, width / 2), 2),
      height: px(size, 2),
      tip: `${whole(min + i * span)} – ${whole(min + (i + 1) * span)} ${unit}: ${whole(fights)} ${fights === 1 ? 'fight' : 'fights'}`,
    }
  })
}

export function meanLeft({ min, max }: DpsDistribution, mean: number): string {
  return `${px(max > min ? Math.min(Math.max(((mean - min) / (max - min)) * 100, 15), 85) : 50, 2)}%`
}

export function spanPath(spans: number[] | undefined, duration: number): string {
  if (!spans || spans.length < 2 || duration <= 0) return ''
  let path = ''
  for (let i = 0; i + 1 < spans.length; i += 2) {
    const start = (spans[i]! / duration) * 1000
    const end = Math.max(start + 2, (spans[i + 1]! / duration) * 1000)
    path += `M${px(start)} 2.5H${px(end)}V5.5H${px(start)}Z `
  }
  return path
}
