<script setup lang="ts">
import type { OutlineEntry } from './context'

defineProps<{ entries: OutlineEntry[] }>()

function open(id: string) {
  const section = document.getElementById(id)
  if (section instanceof HTMLDetailsElement) section.open = true
  section?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}
</script>

<template>
  <nav class="outline" aria-label="Report outline">
    <span class="outline-title">Outline</span>
    <ol>
      <li v-for="entry in entries" :key="entry.id">
        <a :href="`#${entry.id}`" @click.prevent="open(entry.id)">{{ entry.title }}</a>
      </li>
    </ol>
  </nav>
</template>
