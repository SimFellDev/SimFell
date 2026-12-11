<script setup lang="ts">
import AmountCell from './AmountCell.vue'
import { fixed, percent, whole } from './format'
import type { AbilityReport } from './simReport'

defineProps<{ ability: AbilityReport; total: number; most: number }>()
</script>

<template>
  <AmountCell :amount="ability.damage" :total="total" :most="most" />
  <td>{{ ability.casts > 0 ? fixed(ability.casts, 1) : '–' }}</td>
  <td>{{ ability.casts > 0 ? whole(ability.damage / ability.casts) : '–' }}</td>
  <td>{{ fixed(ability.hits, 1) }}</td>
  <td>{{ whole(ability.averageHit) }}</td>
  <td>{{ percent(ability.critChance) }}</td>
  <td>{{ whole(ability.dps) }}</td>
</template>
