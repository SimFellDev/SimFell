<script setup lang="ts">
import { computed } from 'vue'
import ChartFrame from './ChartFrame.vue'
import { line, nice, shortTicks, y } from './charts'

const props = defineProps<{
  label: string
  lines: { values: number[]; kind: string }[]
  average?: number
  top?: number
  ticks?: string[]
}>()
const highest = computed(() => props.lines.reduce((max, l) => l.values.reduce((m, v) => Math.max(m, v), max), props.average ?? 0))
const scale = computed(() => props.top ?? nice(highest.value))
const seconds = computed(() => Math.max(...props.lines.map((l) => l.values.length)))
</script>

<template>
  <ChartFrame :label="label" :ticks="ticks ?? shortTicks(scale)" :seconds="seconds">
    <line v-if="average !== undefined" x1="0" x2="1000" :y1="y(average, scale)" :y2="y(average, scale)" class="average" />
    <path v-for="l in [...lines].reverse()" :key="l.kind" :d="line(l.values, scale)" :class="l.kind" />
  </ChartFrame>
</template>
