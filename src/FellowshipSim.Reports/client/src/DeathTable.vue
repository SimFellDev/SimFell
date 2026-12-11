<script setup lang="ts">
import { computed } from 'vue'
import { descending } from './abilities'
import { upTo } from './format'
import GameIcon from './GameIcon.vue'
import type { DeathsReport, MemberDeathsReport } from './simReport'

const props = defineProps<{ deaths: DeathsReport; members: MemberDeathsReport[] }>()
const causes = computed(() => descending(props.deaths.byAbility, (c) => c.deaths))
</script>

<template>
  <div class="table-wrap">
    <table class="report-table">
      <thead>
        <tr>
          <th>Killing ability</th>
          <th class="amount-cell">Deaths a fight</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="cause in causes" :key="`${cause.name}/${cause.id}`">
          <td class="name"><GameIcon :id="cause.id" :name="cause.name" /><span>{{ cause.name }}</span></td>
          <td class="amount-cell">{{ upTo(cause.deaths, 3) }}</td>
        </tr>
        <tr class="total">
          <td class="name">Total</td>
          <td class="amount-cell">{{ upTo(deaths.deaths, 3) }}</td>
        </tr>
      </tbody>
    </table>
  </div>
  <div v-if="members.length > 0" class="table-wrap">
    <table class="report-table">
      <thead>
        <tr>
          <th>Other member</th>
          <th class="amount-cell">Deaths a fight</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="member in members" :key="member.name">
          <td class="name">{{ member.name }}</td>
          <td class="amount-cell">{{ upTo(member.deaths, 3) }}</td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
