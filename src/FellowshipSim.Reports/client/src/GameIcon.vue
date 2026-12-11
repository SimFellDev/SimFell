<script setup lang="ts">
import { computed } from 'vue'
import { iconsKey, required } from './context'

const props = withDefaults(defineProps<{ id?: number; name: string; size?: number }>(), { id: 0, size: 22 })
const icons = required(iconsKey)
const url = computed(() => icons.ids[props.id] ?? icons.names[props.name])
</script>

<template>
  <img v-if="url" class="icon" :src="url" alt="" :width="size" :height="size" loading="lazy" />
  <span v-else class="icon empty" :style="{ width: `${size}px`, height: `${size}px` }"></span>
</template>
