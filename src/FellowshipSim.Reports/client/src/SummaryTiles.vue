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

const ehrps = computed(() => (result.value.meanExternalHealingRequired === undefined ? undefined : result.value.dtps))

const ehrpsTip = computed(() => {
  const text =
    "Lower is better. External healing required a second, as FellowshipLogs has it: the health the hero lost and the damage others' absorbs took, less its own effective heals on itself up to the health it lost since it was last at full health."
  const prevention = result.value.meanExternalHealingRequired
  return prevention === undefined
    ? text
    : `${text} A death-prevention heal leaves it at 30% to 70% of its health when a hit would kill it. Death-prevention healing: ${whole(prevention)} a second.`
})

const dtpsTip = computed(() => {
  const { meanUnmitigatedDtps, dtps } = result.value
  const parts = ['Damage taken a second as FellowshipLogs has it: the health lost (Normal) and the damage absorbs took (Absorbed).']
  if (dtps !== undefined) {
    parts.push(`Normal: ${whole(dtps.normal)}. Absorbed: ${whole(dtps.absorbed)}. Blocked or Staggered: ${whole(dtps.staggered)}.`)
    if (dtps.mitigatedShare !== undefined) parts.push(`Mitigated: ${percent(dtps.mitigatedShare)}.`)
  }
  if (meanUnmitigatedDtps !== undefined) parts.push(`Unmitigated: ${whole(meanUnmitigatedDtps)} a second.`)
  return parts.join(' ')
})

const hpsTip = computed(() => {
  const { meanRawHps, overhealShare, healingByTarget } = result.value
  const parts = ["The hero's heals and the damage its absorbs took a second, overhealing out, on members who take damage."]
  if (meanRawHps !== undefined) parts.push(`Raw HPS, overhealing in: ${whole(meanRawHps)}.`)
  if (overhealShare !== undefined) parts.push(`Overhealing: ${percent(overhealShare)} of raw HPS.`)
  if (healingByTarget !== undefined) {
    const { selfHealing, selfAbsorbed, selfOverheal, otherHealing, otherAbsorbed, otherOverheal, absorbApplied } = healingByTarget
    parts.push(`On the hero: ${whole(selfHealing + selfAbsorbed)}, ${whole(selfOverheal)} overhealing.`)
    parts.push(`On others: ${whole(otherHealing + otherAbsorbed)}, ${whole(otherOverheal)} overhealing.`)
    parts.push(`Absorbs applied: ${whole(absorbApplied)} of absorb pool a second.`)
    const undamaged = healingByTarget.undamagedHealing + healingByTarget.undamagedOverheal
    if (undamaged > 0) parts.push(`Heals on members who take no damage, out of HPS: ${whole(undamaged)}.`)
  }
  return parts.join(' ')
})

const deathNotes = computed(() => {
  const { deaths, partyDeaths, healingDeficit } = result.value
  if (!deaths) return []
  const party = deaths.deaths + sum(partyDeaths?.members ?? [], (m) => m.deaths)
  return [healingDeficit && `${upTo(party, 2)} in the party`, `${percent(deaths.fightsWithDeath)} of fights with a death`]
})

const deficitTip =
  "Lower is better. The heals a second that keep each dying member in the fight: from the health the lethal hit would have left, below zero, to 30% to 70% of the member's health. HPS excludes them."

const note = (value: number | undefined, text: (value: number) => string) => (value === undefined ? undefined : text(value))
</script>

<template>
  <div :id="id" class="tiles">
    <SummaryTile
      v-if="ehrps"
      main
      name="EHRPS"
      :value="whole(ehrps.ehrps)"
      :tip="ehrpsTip"
      :notes="[note(ehrps.ehrpsMitigatedShare, (v) => `${percent(v)} mitigated`)]"
    />
    <SummaryTile :main="!ehrps" name="Mean DPS" :value="whole(result.meanDps)" :notes="['DPS']" />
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
      v-if="result.dtps !== undefined"
      name="DTPS"
      :value="whole(result.dtps.dtps)"
      :tip="dtpsTip"
      :notes="[`${whole(result.dtps.normal)} Normal`, note(result.meanPartyDtps, (v) => `${whole(v)} party DTPS`)]"
    />
    <SummaryTile
      v-if="result.meanHps !== undefined"
      name="HPS"
      :value="whole(result.meanHps)"
      :tip="hpsTip"
      :notes="[note(result.overhealShare, (v) => `${percent(v)} of raw HPS overhealing`)]"
    />
    <SummaryTile
      v-if="result.deaths"
      name="Deaths"
      :value="upTo(result.deaths.deaths, 2)"
      :notes="deathNotes"
    />
    <SummaryTile
      v-if="result.healingDeficit"
      name="Healing deficit"
      :value="whole(result.healingDeficit.perSecond)"
      :tip="deficitTip"
      :notes="['a second']"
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
        ehrps ? `±${perSecond(data.externalMargin)} EHRPS` : `±${perSecond(data.margin)} DPS`,
        note(result.targetError, (v) => `target ±${upTo(v, 3)}%`),
      ]"
    />
  </div>
</template>
