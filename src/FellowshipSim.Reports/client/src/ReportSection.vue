<script setup lang="ts">
import ChevronIcon from './ChevronIcon.vue'
import { outlineKey, required } from './context'

const props = defineProps<{ name: string; title: string }>()
const id = `section-${props.name}`
required(outlineKey).push({ id, title: props.title })
</script>

<template>
  <details :id="id" class="card section" open>
    <summary class="card-head">
      <span class="section-title"><ChevronIcon /><h3>{{ title }}</h3></span>
      <span v-if="$slots.legend" class="legend"><slot name="legend" /></span>
    </summary>
    <slot />
  </details>
</template>
