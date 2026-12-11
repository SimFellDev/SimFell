let locale = 'en-US'

export function setLocale(name: string) {
  locale = name
}

export function fixed(value: number, decimals: number): string {
  return value.toLocaleString(locale, { minimumFractionDigits: decimals, maximumFractionDigits: decimals })
}

export function upTo(value: number, decimals: number): string {
  return value.toLocaleString(locale, { maximumFractionDigits: decimals })
}

export const whole = (value: number) => fixed(value, 0)

export const percent = (share: number, decimals = 1) => `${fixed(share * 100, decimals)}%`

export const perSecond = (value: number) => fixed(value, Math.abs(value) >= 100 ? 0 : Math.abs(value) >= 10 ? 1 : 2)

export const count = (value: number) => (value > 0 ? fixed(value, 1) : '–')

export function short(value: number): string {
  if (value >= 1e6) return `${upTo(value / 1e6, 1)}M`
  if (value >= 1e3) return `${upTo(value / 1e3, 1)}k`
  return whole(value)
}

export function clock(time: number, decimals = 0): string {
  const unit = 10 ** decimals
  const total = decimals > 0 ? Math.round(time * unit) : Math.trunc(time)
  const rest = total % (60 * unit)
  const width = decimals > 0 ? 3 + decimals : 2
  return `${(total - rest) / (60 * unit)}:${(rest / unit).toFixed(decimals).padStart(width, '0')}`
}
