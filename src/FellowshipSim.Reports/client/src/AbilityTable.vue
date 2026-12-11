<script setup lang="ts">
import { computed, ref } from 'vue'
import { most, sum, type AbilityColumns, type AbilityGroup, type Overheal } from './abilities'
import AbilityCells from './AbilityCells.vue'
import ChevronIcon from './ChevronIcon.vue'
import { percent, whole } from './format'
import GameIcon from './GameIcon.vue'

const props = defineProps<{ groups: AbilityGroup[]; rate: number; columns: AbilityColumns; overheal?: Overheal }>()
const total = computed(() => sum(props.groups, (g) => g.row.damage))
const top = computed(() => most(props.groups, (g) => g.row.damage))
const groupNames = computed(() => props.groups.filter((g) => g.parts.length > 0).map((g) => g.row.name))
const open = ref(new Set<string>())
const allOpen = computed(() => groupNames.value.every((name) => open.value.has(name)))

function toggle(name: string) {
  if (!open.value.delete(name)) open.value.add(name)
}

function toggleAll() {
  open.value = new Set(allOpen.value ? [] : groupNames.value)
}

function overhealText(name: string): string {
  const share = props.overheal?.byName.get(name)
  return share === undefined ? '–' : percent(share)
}
</script>

<template>
  <div v-if="groupNames.length > 0" class="card-tools">
    <button type="button" class="link-button" data-tooltip="Every ability's sources under other names" @click="toggleAll">
      {{ allOpen ? 'Collapse all' : 'Expand all' }}
    </button>
  </div>
  <div class="table-wrap">
    <table class="report-table">
      <thead>
        <tr>
          <th>Ability</th>
          <th class="amount-cell">Amount</th>
          <th>Casts</th>
          <th :data-tooltip="`The ${columns.kind} per cast`">Avg cast</th>
          <th>{{ columns.hits }}</th>
          <th :data-tooltip="columns.averageHitTip">{{ columns.averageHit }}</th>
          <th :data-tooltip="columns.critTip">Crit %</th>
          <th>{{ columns.rate }}</th>
          <th v-if="overheal" data-tooltip="Healing past full health, as a share of the heals' raw amount">Overheal %</th>
        </tr>
      </thead>
      <tbody>
        <template v-for="group in groups" :key="group.row.name">
          <tr :class="{ group: group.parts.length > 0 }">
            <td class="name">
              <button
                v-if="group.parts.length > 0"
                type="button"
                class="group-toggle"
                :class="{ open: open.has(group.row.name) }"
                :aria-expanded="open.has(group.row.name)"
                :data-tooltip="open.has(group.row.name) ? 'Collapse' : `Expand: ${group.parts.length} sources`"
                @click="toggle(group.row.name)"
              >
                <ChevronIcon /><GameIcon :id="group.row.id" :name="group.row.name" /><span>{{ group.row.name }}</span>
              </button>
              <template v-else>
                <span v-if="groupNames.length > 0" class="chevron-space"></span>
                <GameIcon :id="group.row.id" :name="group.row.name" /><span>{{ group.row.name }}</span>
              </template>
            </td>
            <AbilityCells :ability="group.row" :total="total" :most="top" />
            <td v-if="overheal">{{ overhealText(group.row.name) }}</td>
          </tr>
          <template v-if="open.has(group.row.name)">
            <tr v-for="part in group.parts" :key="`${group.row.name}/${part.name}`" class="part">
              <td class="name"><GameIcon :id="part.id" :name="part.name" /><span>{{ part.name }}</span></td>
              <AbilityCells :ability="part" :total="total" :most="top" />
              <td v-if="overheal"></td>
            </tr>
          </template>
        </template>
        <tr class="total">
          <td class="name">Total</td>
          <td class="amount-cell"><span class="amount"><span class="value">{{ whole(total) }}</span></span></td>
          <td v-for="n in 5" :key="n"></td>
          <td>{{ whole(rate) }}</td>
          <td v-if="overheal">{{ overheal.all === undefined ? '' : percent(overheal.all) }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
