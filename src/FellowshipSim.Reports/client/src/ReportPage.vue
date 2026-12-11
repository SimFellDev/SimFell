<script setup lang="ts">
import SimReport from './SimReport.vue'
import type { SimReportData } from './simReport'

defineProps<{ data: SimReportData; back: boolean }>()
</script>

<template>
  <div class="report-head">
    <a v-if="back" class="back" href="#">‹ Back to all profiles</a>
    <h1>{{ data.title }}</h1>
  </div>
  <SimReport :data="data" />
</template>
