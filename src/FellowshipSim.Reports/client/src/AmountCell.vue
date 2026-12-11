<script setup lang="ts">
import { percent, whole } from './format'

defineProps<{ amount: number; total: number; most: number }>()

const share = (amount: number, of: number) => (of > 0 ? amount / of : 0)
</script>

<template>
  <td class="amount-cell">
    <span class="amount">
      <span class="pct">{{ percent(share(amount, total)) }}</span>
      <span class="bar"><b :style="{ width: `${share(amount, most) * 100}%` }"></b></span>
      <span class="value">{{ whole(amount) }}</span>
    </span>
  </td>
</template>
