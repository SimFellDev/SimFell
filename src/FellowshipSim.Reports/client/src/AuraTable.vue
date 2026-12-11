<script setup lang="ts">
import { spanPath } from './charts'
import { fixed, percent } from './format'
import GameIcon from './GameIcon.vue'
import type { BuffReport } from './simReport'

defineProps<{ auras: BuffReport[]; kind: string; duration: number }>()

const seconds = (value: number) => `${fixed(value, 1)} s`
</script>

<template>
  <div class="table-wrap">
    <table class="report-table">
      <thead>
        <tr>
          <th>{{ kind }}</th>
          <th class="amount-cell">Uptime</th>
          <th data-tooltip="Applications: times it starts, per fight">Apps</th>
          <th data-tooltip="Refreshes: times it is applied again while up, per fight">Refr.</th>
          <th data-tooltip="Average duration">Dur.</th>
          <th data-tooltip="Average stacks while up">Stacks</th>
          <th data-tooltip="Most stacks">Max</th>
          <th data-tooltip="Share of the fight at the most stacks">At max</th>
          <th data-tooltip="Average gap: time from one ending to the next starting">Gap</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="aura in auras" :key="aura.name">
          <td class="name"><GameIcon :id="aura.logId" :name="aura.name" /><span>{{ aura.name }}</span></td>
          <td class="amount-cell">
            <span class="amount">
              <span class="pct">{{ percent(aura.uptime) }}</span>
              <svg class="spans" viewBox="0 0 1000 8" preserveAspectRatio="none" role="img" :aria-label="`When ${aura.name} was up in a typical fight`">
                <path :d="spanPath(aura.spans, duration)" fill="currentColor" />
              </svg>
            </span>
          </td>
          <td>{{ fixed(aura.applications, 1) }}</td>
          <td>{{ fixed(aura.refreshes, 1) }}</td>
          <td>{{ seconds(aura.averageDuration) }}</td>
          <td>{{ aura.maxStacks > 1 ? fixed(aura.averageStacks, 1) : '–' }}</td>
          <td>{{ aura.maxStacks > 1 ? aura.maxStacks : '–' }}</td>
          <td>{{ aura.maxStacks > 1 && aura.atMaxStacks > 0 ? percent(aura.atMaxStacks) : '–' }}</td>
          <td>{{ aura.averageGap > 0 ? seconds(aura.averageGap) : '–' }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
