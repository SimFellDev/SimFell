<script setup lang="ts">
import { computed } from 'vue'
import { descending, most, sum } from './abilities'
import AmountCell from './AmountCell.vue'
import { count, fixed, percent, upTo, whole } from './format'
import GameIcon from './GameIcon.vue'
import type { DamageTakenReport } from './simReport'

const props = defineProps<{ rows: DamageTakenReport[]; mitigation: boolean; duration: number }>()
const amount = (row: DamageTakenReport) => (props.mitigation ? row.mitigated : row.amount)
const avoided = (row: DamageTakenReport) => row.misses + row.dodges + row.parries + row.blocks
const sorted = computed(() => descending(props.rows, amount))
const total = computed(() => sum(props.rows, amount))
const top = computed(() => most(props.rows, amount))
const all = (value: (row: DamageTakenReport) => number) => sum(props.rows, value)
const rate = (value: number) => whole(props.duration > 0 ? value / props.duration : 0)
const shareOf = (part: number, unmitigated: number) => (unmitigated > 0 ? percent(part / unmitigated) : '–')

const avoidedTip = (misses: number, dodges: number, parries: number, blocks: number) =>
  `${upTo(misses, 2)} misses, ${upTo(dodges, 2)} dodges, ${upTo(parries, 2)} parries, ${upTo(blocks, 2)} blocks a fight`

const avoidedHeading = 'Hits missed, dodged, parried or blocked: hover a row for each'
const mitigatedHeading = 'Damage armor, avoidance, resistances and blocks took'
</script>

<template>
  <div class="table-wrap">
    <table class="report-table">
      <thead>
        <tr>
          <th>Ability</th>
          <th class="creature">Creature</th>
          <template v-if="mitigation">
            <th class="amount-cell" :data-tooltip="mitigatedHeading">Mitigated</th>
            <th data-tooltip="The mitigated damage as a share of the unmitigated damage">Mitigated %</th>
            <th data-tooltip="Damage blocks took, part of the mitigated damage">Blocked</th>
          </template>
          <template v-else>
            <th class="amount-cell" data-tooltip="Damage that reached the hero's health: unmitigated less mitigated and absorbed">Amount</th>
            <th>Hits</th>
            <th data-tooltip="Damage before armor, avoidance, blocks and absorbs">Unmitigated</th>
            <th :data-tooltip="mitigatedHeading">Mitigated</th>
          </template>
          <th data-tooltip="Damage absorbs took">Absorbed</th>
          <th :data-tooltip="avoidedHeading">Avoided</th>
          <th v-if="mitigation" data-tooltip="Mitigated damage a second">MPS</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="row in sorted" :key="`${row.creature}/${row.id}/${row.name}`">
          <td class="name"><GameIcon :id="row.id" :name="row.name" /><span>{{ row.name }}</span></td>
          <td class="name creature">{{ row.creature }}</td>
          <AmountCell :amount="amount(row)" :total="total" :most="top" />
          <template v-if="mitigation">
            <td>{{ shareOf(row.mitigated, row.unmitigated) }}</td>
            <td>{{ whole(row.blocked) }}</td>
          </template>
          <template v-else>
            <td>{{ fixed(row.hits, 1) }}</td>
            <td>{{ whole(row.unmitigated) }}</td>
            <td>{{ whole(row.mitigated) }}</td>
          </template>
          <td>{{ whole(row.absorbed) }}</td>
          <td :data-tooltip="avoidedTip(row.misses, row.dodges, row.parries, row.blocks)">{{ count(avoided(row)) }}</td>
          <td v-if="mitigation">{{ rate(row.mitigated) }}</td>
        </tr>
        <tr class="total">
          <td class="name">Total</td>
          <td></td>
          <td class="amount-cell"><span class="amount"><span class="value">{{ whole(total) }}</span></span></td>
          <template v-if="mitigation">
            <td>{{ shareOf(total, all((r) => r.unmitigated)) }}</td>
            <td>{{ whole(all((r) => r.blocked)) }}</td>
          </template>
          <template v-else>
            <td>{{ fixed(all((r) => r.hits), 1) }}</td>
            <td>{{ whole(all((r) => r.unmitigated)) }}</td>
            <td>{{ whole(all((r) => r.mitigated)) }}</td>
          </template>
          <td>{{ whole(all((r) => r.absorbed)) }}</td>
          <td :data-tooltip="avoidedTip(all((r) => r.misses), all((r) => r.dodges), all((r) => r.parries), all((r) => r.blocks))">{{ count(all(avoided)) }}</td>
          <td v-if="mitigation">{{ rate(total) }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
