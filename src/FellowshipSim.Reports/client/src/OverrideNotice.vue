<script setup lang="ts">
import { upTo } from './format'
import type { AppliedOverride } from './simReport'

defineProps<{ overrides: AppliedOverride[] }>()

const mostDecimals = 10
const number = (value: number) => upTo(value, mostDecimals)
const nameOf = (overridden: AppliedOverride) => `${overridden.record} ${overridden.value.replaceAll('_', ' ')}`
</script>

<template>
  <section class="override-notice" aria-label="Overridden game values">
    <h3>Overridden game values</h3>
    <table>
      <thead>
        <tr>
          <th>Value</th>
          <th>Game</th>
          <th>Sim</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="overridden in overrides" :key="overridden.line">
          <td>{{ nameOf(overridden) }}</td>
          <td>{{ number(overridden.default) }}</td>
          <td>{{ number(overridden.amount) }}</td>
        </tr>
      </tbody>
    </table>
  </section>
</template>
