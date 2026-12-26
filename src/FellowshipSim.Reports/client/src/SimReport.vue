<script setup lang="ts">
import { computed, provide, reactive } from 'vue'
import { abilityGroups, damageColumns, descending, healingColumns, healingGroups, overhealOf, sum } from './abilities'
import AbilityTable from './AbilityTable.vue'
import AuraTable from './AuraTable.vue'
import CastSequence from './CastSequence.vue'
import ChartFrame from './ChartFrame.vue'
import { line, rolling, wholeTicks } from './charts'
import { iconsKey, outlineKey, prefixKey, type OutlineEntry } from './context'
import DeathTable from './DeathTable.vue'
import DistributionChart from './DistributionChart.vue'
import { clock, perSecond, whole } from './format'
import GameIcon from './GameIcon.vue'
import LineChart from './LineChart.vue'
import OverrideNotice from './OverrideNotice.vue'
import PartyDeathTable from './PartyDeathTable.vue'
import PartyTable from './PartyTable.vue'
import ReportOutline from './ReportOutline.vue'
import ReportSection from './ReportSection.vue'
import { hasFightEvents } from './sequence'
import type { SimReportData } from './simReport'
import SummaryTiles from './SummaryTiles.vue'
import TakenTable from './TakenTable.vue'
import TankSection from './TankSection.vue'

const props = withDefaults(defineProps<{ data: SimReportData; prefix?: string }>(), { prefix: 'section' })
const outline = reactive<OutlineEntry[]>([])
provide(iconsKey, props.data.icons)
provide(outlineKey, outline)
provide(prefixKey, props.prefix)

const perFight = 'Each value is a mean over the fights'
const healthTicks = ['100%', '75%', '50%', '25%', '0%']

const result = computed(() => props.data.result)
const tank = computed(() => result.value.meanExternalHealingRequired !== undefined)
const series = computed(() => result.value.heroSeries)
const abilities = computed(() => abilityGroups(result.value.abilities ?? []))
const plainAbilities = computed(() => descending(Object.entries(result.value.abilityDps), ([, dps]) => dps))
const healing = computed(() => result.value.healing ?? [])
const heals = computed(() => healingGroups(healing.value, tank.value, result.value.durationSeconds))
const overheal = computed(() =>
  overhealOf(healing.value, tank.value, tank.value ? result.value.healingByTarget?.selfOverhealShare : result.value.overhealShare),
)
const selfRate = computed(() => (result.value.durationSeconds > 0 ? sum(heals.value, (g) => g.row.damage) / result.value.durationSeconds : 0))
const taken = computed(() => result.value.damageTaken ?? [])
const casts = computed(() => result.value.casts ?? [])
const buffs = computed(() => (result.value.buffs ?? []).filter((b) => !b.onTarget))
const debuffs = computed(() => (result.value.buffs ?? []).filter((b) => b.onTarget))
const spiritTop = computed(() => Math.max(40, Math.ceil((result.value.spirit?.max ?? 0) / 40) * 40))
const otherMembers = computed(() =>
  (result.value.partyDeaths?.members ?? []).filter((m) => m.name.toLowerCase() !== props.data.hero.toLowerCase()),
)
const rolled = (values: number[]) => rolling(values, props.data.windowSeconds)
</script>

<template>
  <div class="sim-report">
    <div class="report">
      <div class="report-body">
        <OverrideNotice v-if="result.overrides?.length" :overrides="result.overrides" />
        <SummaryTiles :data="data" />

        <ReportSection v-if="result.timeline && result.timeline.dps.length > 1" name="dps" title="DPS">
          <template #legend>
            <i class="mean"></i>Mean of every fight <i class="average"></i>Mean DPS
            <template v-if="result.timeline.partyDps"><i class="party"></i>Party DPS</template>
          </template>
          <LineChart
            label="DPS: the mean of every fight"
            :average="result.meanDps"
            :lines="[
              { values: result.timeline.dps, kind: 'mean' },
              ...(result.timeline.partyDps ? [{ values: result.timeline.partyDps, kind: 'party' }] : []),
            ]"
          />
        </ReportSection>

        <ReportSection v-if="result.distribution" name="dps-distribution" title="DPS distribution">
          <template #legend><i class="bin"></i>Fights <i class="bin mean-bin"></i>Bin of the mean DPS</template>
          <DistributionChart :distribution="result.distribution" :mean="result.meanDps" unit="DPS" />
        </ReportSection>

        <ReportSection name="damage" title="Damage by ability">
          <template #legend><span :data-tooltip="perFight">A fight</span></template>
          <AbilityTable v-if="abilities.length > 0" :groups="abilities" :rate="result.meanDps" :columns="damageColumns" />
          <div v-else class="table-wrap">
            <table class="report-table">
              <thead>
                <tr>
                  <th>Ability</th>
                  <th>DPS</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="[ability, dps] in plainAbilities" :key="ability">
                  <td class="name"><GameIcon :name="ability" /><span>{{ ability }}</span></td>
                  <td>{{ whole(dps) }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </ReportSection>

        <TankSection v-if="result.tank && result.dtps" :tank="result.tank" :dtps="result.dtps" :deaths="result.deaths" />

        <template v-if="!tank && healing.length > 0">
          <ReportSection v-if="series && series.healing.length > 1" name="hps" title="HPS">
            <template #legend>
              <span :data-tooltip="`Heals and the damage the hero's absorbs took, over the last ${whole(data.windowSeconds)} seconds`">
                <i class="mean"></i>Mean of every fight <i class="average"></i>Mean HPS
              </span>
            </template>
            <LineChart label="HPS: the mean of every fight" :average="result.meanHps ?? 0" :lines="[{ values: rolled(series.healing), kind: 'mean' }]" />
          </ReportSection>
          <ReportSection v-if="result.hpsDistribution" name="hps-distribution" title="HPS distribution">
            <template #legend><i class="bin"></i>Fights <i class="bin mean-bin"></i>Bin of the mean HPS</template>
            <DistributionChart :distribution="result.hpsDistribution" :mean="result.meanHps ?? 0" unit="HPS" />
          </ReportSection>
          <ReportSection name="healing" title="Healing by ability">
            <template #legend><span :data-tooltip="perFight">A fight</span></template>
            <AbilityTable :groups="heals" :rate="result.meanHps ?? 0" :columns="healingColumns" :overheal="overheal" />
          </ReportSection>
        </template>

        <ReportSection v-if="tank && series && series.taken.length > 1 && result.meanDtps !== undefined" name="dtps" title="Normal damage taken">
          <template #legend>
            <span :data-tooltip="`Damage that reached the hero's health, over the last ${whole(data.windowSeconds)} seconds`">
              <i class="mean"></i>Mean of every fight <i class="average"></i>Mean Normal
            </span>
          </template>
          <LineChart label="Normal damage taken a second, the health lost: the mean of every fight" :average="result.meanDtps" :lines="[{ values: rolled(series.taken), kind: 'mean' }]" />
        </ReportSection>

        <ReportSection v-if="taken.length > 0" name="taken" title="Damage taken by ability">
          <template #legend><span :data-tooltip="perFight">A fight</span></template>
          <TakenTable :rows="taken" :mitigation="false" :duration="result.durationSeconds" />
        </ReportSection>

        <ReportSection v-if="tank && series && series.mitigated.length > 1" name="sustain" title="Self-sustain">
          <template #legend>
            <span :data-tooltip="`Each over the last ${whole(data.windowSeconds)} seconds`">
              <i class="mean"></i>Mitigated <i class="party"></i>Self healing <i class="average"></i>Mean Normal
            </span>
          </template>
          <LineChart
            label="Damage the hero's mitigation took and its own heals and absorbs on itself a second: the mean of every fight"
            :average="result.meanDtps ?? 0"
            :lines="[
              { values: rolled(series.mitigated), kind: 'mean' },
              { values: rolled(series.selfHealing), kind: 'party' },
            ]"
          />
        </ReportSection>

        <ReportSection v-if="tank && sum(taken, (t) => t.mitigated) > 0" name="mitigation" title="Mitigation by ability">
          <template #legend><span :data-tooltip="perFight">A fight</span></template>
          <TakenTable :rows="taken" :mitigation="true" :duration="result.durationSeconds" />
        </ReportSection>

        <ReportSection v-if="tank && heals.length > 0" name="self-healing" title="Self healing by ability">
          <template #legend>
            <span data-tooltip="The hero's heals on itself and the damage its absorbs on itself took. Each value is a mean over the fights">A fight</span>
          </template>
          <AbilityTable :groups="heals" :rate="selfRate" :columns="healingColumns" :overheal="overheal" />
        </ReportSection>

        <ReportSection v-if="result.externalHealingTimeline && result.externalHealingTimeline.length > 1" name="external" title="Death-prevention healing">
          <template #legend>
            <i class="mean"></i>Mean of every fight <i class="average"></i>Mean death-prevention healing
            <span data-tooltip="The heal that leaves the hero at 30% to 70% of its health when a hit would kill it, at its second. EHRPS has it with the health lost over the fight.">· lower is better</span>
          </template>
          <LineChart
            label="Death-prevention healing: the mean of every fight"
            :average="result.meanExternalHealingRequired ?? 0"
            :lines="[{ values: result.externalHealingTimeline.map((v) => Math.max(0, v)), kind: 'mean' }]"
          />
        </ReportSection>

        <ReportSection v-if="result.healthTimeline && result.healthTimeline.mean.length > 1" name="health" title="Health">
          <template #legend><i class="mean"></i>Mean of the sampled fights <i class="low"></i>10th percentile</template>
          <LineChart
            label="The hero's health share: the mean of the sampled fights and its 10th percentile"
            :top="1"
            :ticks="healthTicks"
            :lines="[
              { values: result.healthTimeline.mean, kind: 'mean' },
              { values: result.healthTimeline.percentile10 ?? [], kind: 'low' },
            ]"
          />
        </ReportSection>

        <ReportSection v-if="result.spirit && result.spirit.mean.length > 1 && result.spirit.max > 0" name="spirit" title="Spirit">
          <template #legend>
            <i class="spirit-mean"></i>Mean of every fight <i class="average"></i>Most ({{ whole(result.spirit.max) }})
          </template>
          <ChartFrame label="Spirit Points over the fight: the mean of every fight" :ticks="wholeTicks(spiritTop)" :seconds="result.spirit.mean.length">
            <line x1="0" x2="1000" :y1="240 - (result.spirit.max / spiritTop) * 240" :y2="240 - (result.spirit.max / spiritTop) * 240" class="average" />
            <path :d="line(result.spirit.mean, spiritTop)" class="spirit-mean" />
          </ChartFrame>
        </ReportSection>

        <template v-if="result.partyDamageTaken">
          <ReportSection v-if="result.partyDamageTaken.byAbility.length > 0" name="party-taken" title="Party damage taken by ability">
            <template #legend><span data-tooltip="Every member's damage taken, the hero's among it">A fight</span></template>
            <PartyTable :rows="result.partyDamageTaken.byAbility" heading="Ability" :creature="true" />
          </ReportSection>
          <ReportSection v-if="result.partyDamageTaken.byMember.length > 0" name="party-members" title="Party damage taken by member">
            <template #legend>A fight</template>
            <PartyTable :rows="result.partyDamageTaken.byMember" heading="Member" :creature="false" />
          </ReportSection>
        </template>

        <ReportSection v-if="result.deaths" name="deaths" title="Deaths">
          <template #legend>
            <template v-if="result.deaths.firstDeathTime !== undefined">
              <span data-tooltip="Mean seconds into a fight of the hero's first death, over the fights with one">First death at {{ clock(result.deaths.firstDeathTime) }}</span>
              <span>·</span>
            </template>
            <span v-if="result.deaths.secondsDead > 0" data-tooltip="Seconds from each death to the revive or the fight's end, a fight">{{ perSecond(result.deaths.secondsDead) }} s dead a fight</span>
            <span v-else :data-tooltip="perFight">A fight</span>
          </template>
          <PartyDeathTable v-if="result.healingDeficit" :hero="data.hero" :deaths="result.deaths" :members="result.partyDeaths?.members ?? []" :deficit="result.healingDeficit" />
          <DeathTable v-else :deaths="result.deaths" :members="otherMembers" />
        </ReportSection>

        <ReportSection v-if="result.healingDeficit && result.healingDeficit.timeline.length > 1" name="deficit" title="Healing deficit">
          <template #legend>
            <i class="mean"></i>Mean of every fight <i class="average"></i>Mean healing deficit
            <span data-tooltip="The heals that leave each dying member at 30% to 70% of its health, at their second. HPS excludes them.">· lower is better</span>
          </template>
          <LineChart
            label="Healing deficit: the mean of every fight"
            :average="result.healingDeficit.perSecond"
            :lines="[{ values: result.healingDeficit.timeline, kind: 'mean' }]"
          />
        </ReportSection>

        <ReportSection v-if="casts.length > 0 || hasFightEvents(result)" name="casts" title="Cast sequence">
          <template #legend>
            <span data-tooltip="The sampled fight nearest the mean damage, fought again with its seed and with crits and damage spread rolled">
              One typical fight · {{ whole(casts.length) }} casts
            </span>
          </template>
          <CastSequence :result="result" />
        </ReportSection>

        <ReportSection v-if="buffs.length > 0" name="buffs" title="Buffs">
          <AuraTable :auras="buffs" kind="Buff" :duration="result.durationSeconds" />
        </ReportSection>
        <ReportSection v-if="debuffs.length > 0" name="debuffs" title="Debuffs">
          <AuraTable :auras="debuffs" kind="Debuff" :duration="result.durationSeconds" />
        </ReportSection>

        <ReportSection name="advanced" title="Advanced" closed>
          <p class="hint">The <code>.simc</code> profile this sim ran: the build, the sim settings, the dungeon of a dungeon fight, then the action list.</p>
          <pre class="profile">{{ data.profile }}</pre>
        </ReportSection>
      </div>
      <ReportOutline :entries="outline" />
    </div>
  </div>
</template>
