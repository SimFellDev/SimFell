<script setup lang="ts">
import ChevronIcon from './ChevronIcon.vue'
import { outlineKey, prefixKey, required } from './context'

const props = defineProps<{ name: string; title: string; closed?: boolean }>()
const id = `${required(prefixKey)}-${props.name}`
required(outlineKey).push({ id, title: props.title })
</script>

<template>
  <details :id="id" class="card section" :open="!closed">
    <summary class="card-head">
      <span class="section-title"><ChevronIcon /><h3>{{ title }}</h3></span>
      <span v-if="$slots.legend" class="legend"><slot name="legend" /></span>
    </summary>
    <slot />
  </details>
</template>
