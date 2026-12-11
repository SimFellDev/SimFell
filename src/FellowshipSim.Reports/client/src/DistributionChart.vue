<script setup lang="ts">
import { computed } from 'vue'
import ChartFrame from './ChartFrame.vue'
import { bars, binOf, countTop, height, meanLeft, wholeTicks } from './charts'
import { whole } from './format'
import type { DpsDistribution } from './simReport'

const props = defineProps<{ distribution: DpsDistribution; mean: number; unit: string }>()
const meanBin = computed(() => binOf(props.distribution, props.mean))
</script>

<template>
  <ChartFrame class="distribution" :label="`The fights by ${unit}`" :ticks="wholeTicks(countTop(distribution.counts))">
    <g v-for="(bar, i) in bars(distribution, unit)" :key="i" class="bin" :class="{ 'mean-bin': i === meanBin }" :data-tooltip="bar.tip">
      <rect :x="bar.x" y="0" :width="bar.width" :height="height" class="hover" />
      <rect :x="bar.x" :y="bar.y" :width="bar.width" :height="bar.height" class="fights" />
    </g>
    <template #x>
      <span>min {{ whole(distribution.min) }}</span>
      <span :style="{ left: meanLeft(distribution, mean) }">mean {{ whole(mean) }}</span>
      <span class="end">max {{ whole(distribution.max) }}</span>
    </template>
  </ChartFrame>
</template>
