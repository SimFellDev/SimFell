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
  externalHealingInterval?: number
  heroSeries?: HeroSeries
  hpsDistribution?: DpsDistribution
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
  fightsWithEveryMemberDead: number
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

export interface DeathCauseReport {
  name: string
  id: number
  deaths: number
}

export interface MemberDeathsReport {
  name: string
  deaths: number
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
