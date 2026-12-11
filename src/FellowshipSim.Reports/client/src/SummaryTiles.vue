<script setup lang="ts">
import { computed } from 'vue'
import { sum } from './abilities'
import { outlineKey, prefixKey, required } from './context'
import { clock, percent, perSecond, upTo, whole } from './format'
import SummaryTile from './SummaryTile.vue'
import type { SimReportData } from './simReport'

const props = defineProps<{ data: SimReportData }>()
const result = computed(() => props.data.result)
const id = `${required(prefixKey)}-summary`
required(outlineKey).push({ id, title: 'Summary' })

const ofMean = (value: number) => percent(result.value.meanDps > 0 ? value / result.value.meanDps : 0)

const mainTarget = computed(() => {
  const primary = result.value.primaryTargetDps ?? 0
  return primary > 0 && primary < result.value.meanDps * 0.999 ? primary : undefined
})

const boss = computed(() => {
  const { bossDps = 0, bossFightDps = 0 } = result.value
  if (bossDps <= 0) return undefined
  return bossFightDps > 0
    ? { value: bossFightDps, note: `${percent(bossDps / bossFightDps)} on bosses` }
    : { value: bossDps, note: 'to bosses alone' }
})

const partyTip = computed(() => {
  const { groupDamageShare, groupDamageShareBossFights, groupDamageShareTrash } = result.value
  if (groupDamageShare === undefined) return undefined
  const parts = [`${percent(groupDamageShare)} overall`]
  if (groupDamageShareBossFights !== undefined) parts.push(`${percent(groupDamageShareBossFights)} in boss fights`)
  if (groupDamageShareTrash !== undefined) parts.push(`${percent(groupDamageShareTrash)} on trash`)
  return parts.length > 1 ? `Share of group damage: ${parts.join(', ')}` : undefined
})

const externalTip = computed(() => {
  const interval = result.value.externalHealingInterval
  const wait = interval === undefined ? 'a moment' : `${upTo(interval, 3)} s`
  return `Lower is better. The healing a second the hero needs from outside itself: its damage taken less its own heals, with the hero restored to full health ${wait} after a hit.`
})

const dtpsTip = computed(() => {
  const unmitigated = result.value.meanUnmitigatedDtps
  const text = 'Damage taken a second after mitigation and absorbs.'
  return unmitigated === undefined ? text : `${text} Unmitigated: ${whole(unmitigated)} a second.`
})

const hpsTip = computed(() => {
  const { meanRawHps, overhealShare } = result.value
  const parts = ["The hero's healing and absorbs a second, overhealing out."]
  if (meanRawHps !== undefined) parts.push(`Raw HPS, overhealing in: ${whole(meanRawHps)}.`)
  if (overhealShare !== undefined) parts.push(`Overhealing: ${percent(overhealShare)} of the heals' raw amount.`)
  return parts.join(' ')
})

const note = (value: number | undefined, text: (value: number) => string) => (value === undefined ? undefined : text(value))
</script>

<template>
  <div :id="id" class="tiles">
    <SummaryTile
      v-if="result.meanExternalHealingRequired !== undefined"
      main
      name="External healing required"
      :value="whole(result.meanExternalHealingRequired)"
      :tip="externalTip"
      :notes="[
        note(result.meanExternalHealingRequiredShare, (v) => `${percent(v, 2)} of max health a second`),
        note(result.externalHealingInterval, (v) => `restored every ${upTo(v, 3)} s`),
      ]"
    />
    <SummaryTile :main="result.meanExternalHealingRequired === undefined" name="Mean DPS" :value="whole(result.meanDps)" :notes="['DPS']" />
    <SummaryTile v-if="mainTarget !== undefined" name="Main target DPS" :value="whole(mainTarget)" :notes="[`${ofMean(mainTarget)} of damage`]" />
    <SummaryTile v-if="boss" name="Boss DPS" :value="whole(boss.value)" :notes="[boss.note]" />
    <SummaryTile
      v-if="result.partyDps !== undefined"
      name="Party DPS"
      :value="whole(result.partyDps)"
      :tip="partyTip"
      :notes="[note(result.groupDamageShare, (v) => `${percent(v)} of group damage`)]"
    />
    <SummaryTile
      v-if="result.meanDtps !== undefined"
      name="DTPS"
      :value="whole(result.meanDtps)"
      :tip="dtpsTip"
      :notes="['damage taken a second', note(result.meanPartyDtps, (v) => `${whole(v)} party DTPS`)]"
    />
    <SummaryTile
      v-if="result.meanHps !== undefined"
      name="HPS"
      :value="whole(result.meanHps)"
      :tip="hpsTip"
      :notes="[note(result.overhealShare, (v) => `${percent(v)} overhealing`)]"
    />
    <SummaryTile
      v-if="result.deaths"
      name="Deaths"
      :value="upTo(result.deaths.deaths, 2)"
      :notes="[`${percent(result.deaths.fightsWithDeath)} of fights with a death`]"
    />
    <SummaryTile name="Range" :value="`${whole(result.minDps)} – ${whole(result.maxDps)}`" :notes="['DPS']" />
    <SummaryTile name="Std dev" :value="whole(result.standardDeviation)" :notes="[`${ofMean(result.standardDeviation)} of mean`]" />
    <SummaryTile
      name="Mean damage"
      :value="whole(result.meanDps * result.durationSeconds)"
      :notes="[!!result.abilities?.length && `${whole(sum(result.abilities, (a) => a.hits))} hits`]"
    />
    <SummaryTile name="Fights" :value="whole(result.iterations)" :notes="[`mean ${clock(result.durationSeconds)}`]" />
    <SummaryTile
      name="Margin of error"
      :value="data.marginPercent === undefined ? '±–' : `±${percent(data.marginPercent / 100, 2)}`"
      :notes="[
        result.meanExternalHealingRequired === undefined
          ? `±${perSecond(data.margin)} DPS`
          : `±${perSecond(data.externalMargin)} external healing required`,
        note(result.targetError, (v) => `target ±${upTo(v, 3)}%`),
      ]"
    />
  </div>
</template>
