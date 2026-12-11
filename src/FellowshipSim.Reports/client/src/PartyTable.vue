<script setup lang="ts">
import { computed } from 'vue'
import { descending, most, sum } from './abilities'
import AmountCell from './AmountCell.vue'
import { fixed, whole } from './format'
import GameIcon from './GameIcon.vue'
import type { PartyDamageTakenRow } from './simReport'

const props = defineProps<{ rows: PartyDamageTakenRow[]; heading: string; creature: boolean }>()
const sorted = computed(() => descending(props.rows, (r) => r.amount))
const total = computed(() => sum(props.rows, (r) => r.amount))
const top = computed(() => most(props.rows, (r) => r.amount))
</script>

<template>
  <div class="table-wrap">
    <table class="report-table">
      <thead>
        <tr>
          <th>{{ heading }}</th>
          <th v-if="creature" class="creature">Creature</th>
          <th class="amount-cell">Amount</th>
          <th>Hits</th>
          <th data-tooltip="Damage before armor, avoidance, blocks and absorbs">Unmitigated</th>
          <th data-tooltip="Damage absorbs took">Absorbed</th>
          <th data-tooltip="Amount a second of the fights">DTPS</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="row in sorted" :key="`${row.name}/${row.id}/${row.creature}`">
          <td class="name"><GameIcon v-if="creature" :id="row.id" :name="row.name" /><span>{{ row.name }}</span></td>
          <td v-if="creature" class="name creature">{{ row.creature }}</td>
          <AmountCell :amount="row.amount" :total="total" :most="top" />
          <td>{{ fixed(row.hits, 1) }}</td>
          <td>{{ whole(row.unmitigated) }}</td>
          <td>{{ whole(row.absorbed) }}</td>
          <td>{{ whole(row.dtps) }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
