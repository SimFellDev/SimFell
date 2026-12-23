<script setup lang="ts">
import { computed } from 'vue'
import { most } from './abilities'
import AmountCell from './AmountCell.vue'
import { fixed, percent, whole } from './format'
import ReportSection from './ReportSection.vue'
import type { DeathsReport, DtpsReport, TankReport } from './simReport'
import SummaryTile from './SummaryTile.vue'

const props = defineProps<{ tank: TankReport; dtps: DtpsReport; deaths?: DeathsReport }>()

interface Mechanic {
  name: string
  lethal: number
  deaths: number
}

const mechanics = computed((): Mechanic[] => {
  const rows = new Map<string, Mechanic>()
  const row = (name: string) => rows.get(name) ?? rows.set(name, { name, lethal: 0, deaths: 0 }).get(name)!
  for (const lethal of props.tank.lethalTankBustersByAbility ?? []) row(lethal.name).lethal += lethal.deaths
  for (const death of props.deaths?.byAbility ?? []) row(death.name).deaths += death.deaths
  return [...rows.values()]
})
const missedDeaths = computed(() => (props.tank.missedDefensives ?? []).reduce((sum, m) => sum + m.deaths, 0))
const twoPlaces = (value: number) => fixed(value, 2)
const lethalTip =
  "Boss mechanic hits a fight that would have killed the hero after its mitigation and own absorbs, from full health. Each leaves the hero at 30% to 70% of its health, and the heal is external healing. A lethal hit with one of the hero's own defensives ready and off, whose reduction would have kept the hero alive, is a death instead."

interface Part {
  name: string
  amount: number
  tip: string
}

const mitigation = computed(() => props.tank.mitigation)
const kinds = computed((): Part[] => [
  { name: 'Avoided hits', amount: mitigation.value.avoided, tip: 'Hits missed, dodged or parried, at their whole amount' },
  { name: 'Armor', amount: mitigation.value.armor, tip: "Damage the hero's armor took" },
  { name: 'Avoidance', amount: mitigation.value.avoidance, tip: "Damage the hero's Avoidance took from area hits" },
  { name: 'Block', amount: mitigation.value.blocked, tip: 'Damage blocks took' },
  {
    name: 'Damage reduction',
    amount: mitigation.value.damageReduction,
    tip: 'Damage the damage reduction auras and incoming damage multipliers took, after armor and Avoidance',
  },
  { name: 'Enemy debuffs', amount: mitigation.value.debuffed, tip: "Damage the enemies' damage debuffs took before the hit" },
  { name: 'Absorbs', amount: mitigation.value.absorbed, tip: "Damage every absorb on the hero took, the hero's own and others'" },
  { name: 'Damage taken', amount: mitigation.value.amount, tip: "Damage that reached the hero's health" },
])
const top = computed(() => most(kinds.value, (k) => k.amount))

const incoming = computed(() => props.dtps.mitigated + props.dtps.dtps)
const breakdown = computed((): Part[] => [
  { name: 'Prevented', amount: props.dtps.mitigated, tip: 'The mitigated damage, as Mitigated % has it' },
  {
    name: 'Absorbed',
    amount: props.dtps.absorbed - props.dtps.othersAbsorbed,
    tip: "Damage the hero's own absorbs and hit reductions took",
  },
  { name: 'Self-healed', amount: props.dtps.selfHealingDeducted, tip: "The hero's effective heals on itself, up to the health it lost since it was last at full health" },
  {
    name: 'EHR',
    amount: props.dtps.ehrps,
    tip: "External healing required: the health lost and the damage others' absorbs took, less the self-healed part",
  },
])
const breakdownTop = computed(() => most(breakdown.value, (p) => p.amount))

const dtpsTip =
  'Damage taken a second as FellowshipLogs has it: the health lost (Normal) and the damage absorbs took (Absorbed), over the whole fight. Blocked or Staggered is the share Deferred Fate and Aura of Solace move out of the hit, outside the 100%.'
const mitigatedTip = 'The mitigated damage over the mitigated damage and the damage taken (DTPS)'
const ehrpsTip =
  "External healing required a second, lower is better: the health lost and the damage others' absorbs took, the staggered share out, less the hero's own effective heals up to the health it lost since it was last at full health. Its Mitigated % is the mitigated damage over the mitigated damage and EHRPS."
const activeTip = 'The share of the fight inside gaps of 10 seconds or less between hits on the hero'
const sustainTip =
  "The hero's effective heals on itself and the damage its own absorbs on itself took, as a share of its damage taken and absorbed."
const share = (value: number | undefined) => (value === undefined ? '–' : percent(value))
</script>

<template>
  <ReportSection name="tank" title="Tank">
    <template #legend><span data-tooltip="Each value is a mean a second over the fights, apart from the shares">A second</span></template>
    <div class="tiles">
      <SummaryTile
        name="DTPS"
        :value="whole(dtps.dtps)"
        :tip="dtpsTip"
        :notes="[
          `${whole(dtps.normal)} Normal`,
          `${whole(dtps.absorbed)} Absorbed`,
          `${whole(dtps.staggered)} Blocked or Staggered`,
        ]"
      />
      <SummaryTile name="Mitigated %" :value="share(dtps.mitigatedShare)" :tip="mitigatedTip" :notes="['of DTPS']" />
      <SummaryTile
        name="EHRPS"
        :value="whole(dtps.ehrps)"
        :tip="ehrpsTip"
        :notes="[`${share(dtps.ehrpsMitigatedShare)} mitigated`]"
      />
      <SummaryTile name="Active %" :value="percent(dtps.activeShare)" :tip="activeTip" :notes="['of the fight']" />
      <SummaryTile
        name="Self-sustain"
        :value="share(tank.selfSustainShare)"
        :tip="sustainTip"
        :notes="['of damage taken and absorbed']"
      />
      <SummaryTile
        name="Effective self-healing"
        :value="whole(tank.selfHealing)"
        tip="Heals on the hero from its own abilities, overhealing out"
        :notes="[`${whole(tank.selfOverheal)} overhealing a second`, `${whole(tank.selfAbsorbed)} own absorbs consumed a second`]"
      />
      <SummaryTile
        name="Lethal tank busters"
        :value="twoPlaces(tank.lethalTankBusters)"
        :tip="lethalTip"
        :notes="['a fight', `${twoPlaces(missedDeaths)} deaths with a defensive ready`]"
      />
    </div>
    <div v-if="mechanics.length" class="table-wrap">
      <table class="report-table mechanics">
        <thead>
          <tr>
            <th>Boss mechanic</th>
            <th class="amount-cell" data-tooltip="Lethal hits a fight, each rescued by external healing">Lethal</th>
            <th class="amount-cell" data-tooltip="Deaths a fight, each with one of the hero's own defensives ready and off">Deaths</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="mechanic in mechanics" :key="mechanic.name">
            <td class="name">{{ mechanic.name }}</td>
            <td class="amount-cell">{{ twoPlaces(mechanic.lethal) }}</td>
            <td class="amount-cell">{{ twoPlaces(mechanic.deaths) }}</td>
          </tr>
          <tr v-for="missed in tank.missedDefensives ?? []" :key="`missed-${missed.name}`">
            <td class="name" data-tooltip="Deaths a fight with this defensive ready and off">{{ missed.name }} ready</td>
            <td class="amount-cell">–</td>
            <td class="amount-cell">{{ twoPlaces(missed.deaths) }}</td>
          </tr>
        </tbody>
      </table>
    </div>
    <div class="table-wrap">
      <table class="report-table incoming">
        <thead>
          <tr>
            <th>Incoming damage</th>
            <th class="amount-cell" data-tooltip="Damage a second, and its share of the mitigated damage and DTPS">Amount</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="part in breakdown" :key="part.name">
            <td class="name" :data-tooltip="part.tip">{{ part.name }}</td>
            <AmountCell :amount="part.amount" :total="incoming" :most="breakdownTop" />
          </tr>
          <tr class="total">
            <td class="name" data-tooltip="The mitigated damage and DTPS">Incoming</td>
            <td class="amount-cell"><span class="amount"><span class="value">{{ whole(incoming) }}</span></span></td>
          </tr>
        </tbody>
      </table>
    </div>
    <div class="table-wrap">
      <table class="report-table mitigation">
        <thead>
          <tr>
            <th>Mitigation</th>
            <th class="amount-cell" data-tooltip="Damage a second, and its share of the unmitigated damage">Amount</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="kind in kinds" :key="kind.name">
            <td class="name" :data-tooltip="kind.tip">{{ kind.name }}</td>
            <AmountCell :amount="kind.amount" :total="mitigation.unmitigated" :most="top" />
          </tr>
          <tr class="total">
            <td class="name" data-tooltip="Damage before enemy debuffs, avoided hits, armor, Avoidance, damage reduction, blocks and absorbs">Unmitigated</td>
            <td class="amount-cell"><span class="amount"><span class="value">{{ whole(mitigation.unmitigated) }}</span></span></td>
          </tr>
        </tbody>
      </table>
    </div>
  </ReportSection>
</template>
