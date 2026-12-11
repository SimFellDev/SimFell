<script setup lang="ts">
import { computed, ref } from 'vue'
import { clock, fixed, whole } from './format'
import GameIcon from './GameIcon.vue'
import { castWindows, columnWidths, hasFightEvents, nameHeading, rowHeight, sequenceRows, shownCastWindows } from './sequence'
import type { SimResult } from './simReport'

const props = defineProps<{ result: SimResult }>()
const overscan = 20
const viewHeight = 560

const casts = computed(() => props.result.casts ?? [])
const fightEvents = computed(() => hasFightEvents(props.result))
const list = ref(false)
const auras = ref(false)
const events = ref(true)
const everyCast = ref(false)
const scrolled = ref(0)

const listShown = computed(() => list.value || casts.value.length === 0)
const windows = computed(() => castWindows(casts.value))
const shownWindows = computed(() => (everyCast.value ? windows.value : windows.value.slice(0, shownCastWindows)))
const options = computed(() => ({ auras: auras.value, events: events.value && fightEvents.value }))
const rows = computed(() => (listShown.value ? sequenceRows(props.result, options.value) : []))
const heading = computed(() => nameHeading(options.value))
const widths = computed(() => columnWidths(rows.value, heading.value))
const first = computed(() => Math.max(0, Math.min(Math.trunc(scrolled.value / rowHeight), rows.value.length - 1) - overscan))
const last = computed(() => Math.min(rows.value.length, Math.ceil((scrolled.value + viewHeight) / rowHeight) + overscan))

const scroll = (event: Event) => (scrolled.value = (event.target as HTMLElement).scrollTop)
</script>

<template>
  <div class="card-tools">
    <span class="sequence-switches">
      <label v-if="casts.length > 0" class="switch" data-tooltip="Every cast and hit as a line with its time, and each hit's damage">
        <input v-model="list" type="checkbox" />
        <span>List mode</span>
      </label>
      <template v-if="listShown">
        <label class="switch" data-tooltip="When each buff on the hero and each debuff on a target starts and ends, in the same fight">
          <input v-model="auras" type="checkbox" />
          <span>Buffs and debuffs</span>
        </label>
        <label v-if="fightEvents" class="switch" data-tooltip="Each enemy hit on the hero, each heal and absorb of the hero's, and each death, in the same fight">
          <input v-model="events" type="checkbox" />
          <span>Damage taken, healing and deaths</span>
        </label>
      </template>
    </span>
  </div>
  <div v-if="listShown" class="table-wrap cast-table" :style="{ maxHeight: `${viewHeight}px` }" @scroll.passive="scroll">
    <table class="report-table" :style="widths.table">
      <colgroup>
        <col :style="widths.time" />
        <col :style="widths.name" />
        <col />
      </colgroup>
      <thead>
        <tr>
          <th>Time</th>
          <th>{{ heading }}</th>
          <th>{{ options.events ? 'Amount' : 'Damage' }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-if="first > 0" class="spacer" :style="{ height: `${first * rowHeight}px` }"></tr>
        <tr v-for="(row, i) in rows.slice(first, last)" :key="first + i" :class="row.rowClass">
          <td class="time">{{ clock(row.time, 2) }}</td>
          <td class="name">
            <GameIcon :id="row.iconId" :name="row.name" /><span>{{ row.name }}</span>
            <span v-if="row.kind" class="meta" :data-tooltip="row.tip">{{ row.kind }}</span>
          </td>
          <td class="hits">
            <span v-if="row.hits.length > 1" class="count" :data-tooltip="`${row.hits.length} hits at this moment`">{{ row.hits.length }}×</span>
            <template v-for="(hit, h) in row.hits" :key="h">
              {{ ' ' }}<strong v-if="hit.crit" class="hit crit" data-tooltip="Critical hit">{{ whole(hit.amount) }}</strong>
              <span v-else class="hit">{{ whole(hit.amount) }}</span>
            </template>
          </td>
        </tr>
        <tr v-if="last < rows.length" class="spacer" :style="{ height: `${(rows.length - last) * rowHeight}px` }"></tr>
      </tbody>
    </table>
  </div>
  <template v-else>
    <div class="casts">
      <div v-for="window in shownWindows" :key="window.start" class="cast-row">
        <span class="cast-time">{{ clock(window.start) }}</span>
        <ol class="cast-list">
          <li v-for="(cast, i) in window.casts" :key="i" :data-tooltip="`${cast.name} at ${clock(cast.time, 2)}`">
            <GameIcon :id="cast.id" :name="cast.name" :size="30" />
            <span>{{ fixed(cast.time, 1) }}</span>
          </li>
        </ol>
      </div>
    </div>
    <button v-if="windows.length > shownCastWindows" type="button" class="link-button" @click="everyCast = !everyCast">
      {{ everyCast ? 'Show the first minute' : `Show the whole fight (${whole(casts.length)} casts)` }}
    </button>
  </template>
</template>
