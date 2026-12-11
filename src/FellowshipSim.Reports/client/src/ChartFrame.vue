<script setup lang="ts">
import { timeLabels } from './charts'

defineProps<{ label: string; ticks: string[]; seconds?: number }>()
</script>

<template>
  <div class="chart">
    <div class="y">
      <span v-for="(tick, i) in ticks" :key="i">{{ tick }}</span>
    </div>
    <svg viewBox="0 0 1000 240" preserveAspectRatio="none" role="img" :aria-label="label">
      <line v-for="g in 3" :key="g" x1="0" x2="1000" :y1="g * 60" :y2="g * 60" class="grid" />
      <slot />
    </svg>
    <div class="x">
      <slot name="x">
        <span v-for="at in timeLabels(seconds ?? 0)" :key="at.text" :style="{ left: at.left }">{{ at.text }}</span>
      </slot>
    </div>
  </div>
</template>
