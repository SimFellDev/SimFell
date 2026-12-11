import { inject, type InjectionKey } from 'vue'
import type { SimReportIcons } from './simReport'

export interface OutlineEntry {
  id: string
  title: string
}

export const iconsKey: InjectionKey<SimReportIcons> = Symbol('icons')
export const outlineKey: InjectionKey<OutlineEntry[]> = Symbol('outline')
export const prefixKey: InjectionKey<string> = Symbol('prefix')

export function required<T>(key: InjectionKey<T>): T {
  const value = inject(key)
  if (value === undefined) throw new Error(`No ${key.description} above this component.`)
  return value
}
