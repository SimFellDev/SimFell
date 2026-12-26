export interface SimReportData {
  title: string
  hero: string
  profile: string
  result: SimResult
  margin: number
  marginPercent?: number
  externalMargin: number
  windowSeconds: number
  icons: SimReportIcons
}

export interface SimResult {
  meanDps: number
  minDps: number
  maxDps: number
  standardDeviation: number
  abilityDps: Record<string, number>
  iterations: number
  durationSeconds: number
  timeline?: SimTimeline
  abilities?: AbilityReport[]
  buffs?: BuffReport[]
  primaryTargetDps?: number
  casts?: CastReport[]
  spirit?: SpiritTimeline
  bossDps?: number
  hits?: HitReport[]
  typicalFight?: number
  partyDps?: number
  groupDamageShare?: number
  distribution?: DpsDistribution
  targetError?: number
  bossFightDps?: number
  groupDamageShareBossFights?: number
  groupDamageShareTrash?: number
  meanDtps?: number
  meanUnmitigatedDtps?: number
  meanHps?: number
  meanRawHps?: number
  overhealShare?: number
  damageTaken?: DamageTakenReport[]
  healing?: HealingReport[]
  deaths?: DeathsReport
  partyDeaths?: PartyDeathsReport
  partyDamageTaken?: PartyDamageTakenReport
  meanPartyDtps?: number
  healthTimeline?: HealthTimeline
  hitsTaken?: HitTakenReport[]
  heals?: HealReport[]
  deathEvents?: DeathReport[]
  meanExternalHealingRequired?: number
  meanExternalHealingRequiredShare?: number
  externalHealingRequiredStandardDeviation?: number
  externalHealingRequiredShareStandardDeviation?: number
  externalHealingTimeline?: number[]
  heroSeries?: HeroSeries
  hpsDistribution?: DpsDistribution
  healingByTarget?: HealingByTarget
  tank?: TankReport
  dtps?: DtpsReport
  healingDeficit?: HealingDeficitReport
  seeds?: FightSeeds
}

export interface SimReportIcons {
  ids: Record<string, string>
  names: Record<string, string>
}

export interface SimTimeline {
  damage: number[]
  damageLow: number[]
  damageHigh: number[]
  dps: number[]
  dpsLow: number[]
  dpsHigh: number[]
  rollingSeconds: number
  partyDps?: number[]
}

export interface AbilityReport {
  name: string
  damage: number
  dps: number
  casts: number
  hits: number
  critChance: number
  averageHit: number
  id: number
  group?: string
}

export interface BuffReport {
  name: string
  onTarget: boolean
  uptime: number
  applications: number
  refreshes: number
  averageDuration: number
  averageStacks: number
  maxStacks: number
  atMaxStacks: number
  averageGap: number
  logId: number
  spans?: number[]
}

export interface CastReport {
  time: number
  name: string
  id: number
}

export interface SpiritTimeline {
  mean: number[]
  typical: number[]
  max: number
}

export interface HitReport {
  time: number
  name: string
  id: number
  amount: number
  crit: boolean
}

export interface DpsDistribution {
  min: number
  max: number
  counts: number[]
  lowerQuartile?: number
  median?: number
  upperQuartile?: number
}

export interface DamageTakenReport {
  name: string
  id: number
  creature: string
  hits: number
  unmitigated: number
  mitigated: number
  blocked: number
  absorbed: number
  amount: number
  misses: number
  dodges: number
  parries: number
  blocks: number
  crits: number
  share: number
  avoided: number
  debuffed: number
  armor: number
  avoidance: number
  damageReduction: number
}

export interface HealingReport {
  name: string
  id: number
  casts: number
  heals: number
  crits: number
  amount: number
  overheal: number
  heroHeals: number
  heroAmount: number
  heroOverheal: number
  otherHeals: number
  otherAmount: number
  otherOverheal: number
  absorbApplications: number
  absorbApplied: number
  absorbed: number
  heroAbsorbed: number
  undamagedHeals: number
  undamagedAmount: number
  undamagedOverheal: number
  undamagedAbsorbApplied: number
}

export interface DeathsReport {
  deaths: number
  fightsWithDeath: number
  firstDeathTime?: number
  secondsDead: number
  byAbility: DeathCauseReport[]
}

export interface PartyDeathsReport {
  members: MemberDeathsReport[]
}

export interface PartyDamageTakenReport {
  byAbility: PartyDamageTakenRow[]
  byMember: PartyDamageTakenRow[]
}

export interface HealthTimeline {
  mean: number[]
  percentile10: number[]
}

export interface HitTakenReport {
  time: number
  name: string
  id: number
  creature: string
  unmitigated: number
  mitigated: number
  absorbed: number
  amount: number
  outcome: 'Hit' | 'Crit' | 'Miss' | 'Dodge' | 'Parry' | 'Block'
}

export interface HealReport {
  time: number
  name: string
  id: number
  target: string
  amount: number
  overheal: number
  crit: boolean
  isAbsorb: boolean
}

export interface DeathReport {
  time: number
  member: string
  name: string
  id: number
}

export interface HeroSeries {
  healing: number[]
  taken: number[]
  mitigated: number[]
  selfHealing: number[]
}

export interface HealingByTarget {
  selfHealing: number
  selfOverheal: number
  selfAbsorbed: number
  otherHealing: number
  otherOverheal: number
  otherAbsorbed: number
  absorbApplied: number
  undamagedHealing: number
  undamagedOverheal: number
  undamagedAbsorbApplied: number
  selfOverhealShare?: number
  otherOverhealShare?: number
}

export interface TankReport {
  selfSustainShare?: number
  selfHealing: number
  selfOverheal: number
  selfAbsorbed: number
  damageTaken: number
  absorbed: number
  mitigation: MitigationReport
  lethalTankBusters: number
  lethalTankBustersByAbility?: DeathCauseReport[]
  missedDefensives?: DeathCauseReport[]
}

export interface DtpsReport {
  dtps: number
  normal: number
  absorbed: number
  staggered: number
  mitigated: number
  mitigatedShare?: number
  ehrps: number
  ehrpsMitigatedShare?: number
  activeShare: number
  othersAbsorbed: number
  selfHealingDeducted: number
  ehrpsStandardDeviation?: number
}

export interface HealingDeficitReport {
  perSecond: number
  heroPerSecond: number
  members: MemberHealingDeficitReport[]
  timeline: number[]
}

export interface FightSeeds {
  run: string
  part: 'Sims' | 'Candidates' | 'ModifierValues' | 'Sample' | 'SampleChecks' | 'WholeGain' | 'FullResults'
  round: number
  build: number
  firstFight: number
}

export interface DeathCauseReport {
  name: string
  id: number
  deaths: number
}

export interface MemberDeathsReport {
  name: string
  deaths: number
  byAbility?: DeathCauseReport[]
}

export interface PartyDamageTakenRow {
  name: string
  id: number
  creature?: string
  hits: number
  unmitigated: number
  absorbed: number
  amount: number
  dtps: number
}

export interface MitigationReport {
  unmitigated: number
  avoided: number
  armor: number
  avoidance: number
  blocked: number
  damageReduction: number
  debuffed: number
  absorbed: number
  amount: number
}

export interface MemberHealingDeficitReport {
  name: string
  perSecond: number
}
