<script setup lang="ts">
import SimReport from './SimReport.vue'
import type { SimReportData } from './simReport'

defineProps<{ data: SimReportData }>()
</script>

<template>
  <div class="report-head">
    <a class="back" href="#">‹ Back to all profiles</a>
    <h1>{{ data.title }}</h1>
  </div>
  <SimReport :data="data" />
</template>
