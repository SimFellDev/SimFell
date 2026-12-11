<script setup lang="ts">
defineProps<{ name: string; value: string; notes: (string | false | undefined)[]; tip?: string; main?: boolean }>()
</script>

<template>
  <div class="tile" :class="{ main, tipped: tip !== undefined }" :data-tooltip="tip">
    <svg v-if="tip !== undefined" class="icon tip-mark" viewBox="0 0 16 16" aria-hidden="true">
      <circle cx="8" cy="8" r="6.25" fill="none" stroke="currentColor" stroke-width="1.3" />
      <path d="M8 7.25v4" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" />
      <circle cx="8" cy="4.75" r="0.9" fill="currentColor" />
    </svg>
    <span>{{ name }}</span>
    <strong>{{ value }}</strong>
    <template v-for="(note, i) in notes" :key="i">
      <em v-if="note">{{ note }}</em>
    </template>
  </div>
</template>
