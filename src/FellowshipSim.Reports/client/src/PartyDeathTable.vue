<script setup lang="ts">
import { computed } from 'vue'
import { descending, sum } from './abilities'
import { fixed, whole } from './format'
import GameIcon from './GameIcon.vue'
import type { DeathsReport, HealingDeficitReport, MemberDeathsReport } from './simReport'

const props = defineProps<{ hero: string; deaths: DeathsReport; members: MemberDeathsReport[]; deficit: HealingDeficitReport }>()

interface Member extends MemberDeathsReport {
  deficit: number
}

const party = computed((): Member[] => [
  { name: props.hero, deaths: props.deaths.deaths, byAbility: props.deaths.byAbility, deficit: props.deficit.heroPerSecond },
  ...props.members.map((member) => ({ ...member, deficit: props.deficit.members.find((m) => m.name === member.name)?.perSecond ?? 0 })),
])
const total = computed(() => sum(party.value, (m) => m.deaths))

interface Cause {
  name: string
  id: number
  deaths: number[]
  total: number
}

const causes = computed(() => {
  const rows = new Map<string, Cause>()
  party.value.forEach((member, i) => {
    for (const { name, id, deaths } of member.byAbility ?? []) {
      const row = rows.get(name) ?? { name, id, deaths: party.value.map(() => 0), total: 0 }
      row.deaths[i]! += deaths
      row.total += deaths
      rows.set(name, row)
    }
  })
  return descending([...rows.values()], (c) => c.total)
})
const twoPlaces = (value: number) => fixed(value, 2)
</script>

<template>
  <div class="table-wrap">
    <table class="report-table party-deaths">
      <thead>
        <tr>
          <th>Member</th>
          <th data-tooltip="Hits a fight that would have killed the member. Each one is healed, and the fight continues">Deaths</th>
          <th data-tooltip="The heals a second that left the member at 30% to 70% of its health, from the health the lethal hit would have left. HPS excludes them">Healing deficit a second</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="(member, i) in party" :key="i">
          <td class="name">{{ member.name }}</td>
          <td>{{ twoPlaces(member.deaths) }}</td>
          <td>{{ whole(member.deficit) }}</td>
        </tr>
        <tr class="total">
          <td class="name">Party</td>
          <td>{{ twoPlaces(total) }}</td>
          <td>{{ whole(deficit.perSecond) }}</td>
        </tr>
      </tbody>
    </table>
  </div>
  <div v-if="causes.length > 0" class="table-wrap">
    <table class="report-table death-causes">
      <thead>
        <tr>
          <th>Killing ability</th>
          <th>Party</th>
          <th v-for="(member, i) in party" :key="i">{{ member.name }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="cause in causes" :key="cause.name">
          <td class="name"><GameIcon :id="cause.id" :name="cause.name" /><span>{{ cause.name }}</span></td>
          <td>{{ twoPlaces(cause.total) }}</td>
          <td v-for="(deaths, i) in cause.deaths" :key="i">{{ twoPlaces(deaths) }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
