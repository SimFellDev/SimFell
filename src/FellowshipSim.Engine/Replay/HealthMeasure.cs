namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The replay's comparison of the damage the hero takes, its outcomes, the hero's heals and absorbs and its health with the
/// log's, from an exact replay (<see cref="ReplayResult"/>): the sections of the accuracy measure and of the review page.
/// Each row's values are sums, so the rows of several fights add up (<see cref="Merge"/>). The targets are in
/// docs/REPLAY_ACCURACY.md.
/// </summary>
public static class HealthMeasure
{
    /// <summary>A row's calibration is on target from <see cref="CalibrationLow"/> to <see cref="CalibrationHigh"/>.</summary>
    public const double CalibrationLow = 0.98, CalibrationHigh = 1.02;

    /// <summary>A row with this share of its section's total or more has the calibration target.</summary>
    public const double TargetShare = 0.01;

    /// <summary>The health corrections are on target under this share of the hero's hits taken.</summary>
    public const double CorrectionTarget = 0.02;

    /// <summary>A hit's engine amount is within this share of the log's for <see cref="TakenRow.WithinTwoPercent"/>.</summary>
    public const double HitTolerance = 0.02;

    /// <summary>
    /// One enemy ability's hits on the hero: every hit, the hits compared (those whose log has
    /// <c>unmitigated = amount + mitigated + absorbed</c>, <see cref="LogHitTaken.SumHolds"/>) and those breaking the sum, then over
    /// the compared hits the log's and the engine's mitigated, absorbed, damage after mitigation (the log's
    /// <see cref="HitTakenPair.LogAfterMitigation"/>, the engine's unmitigated − mitigated) and health lost (the log's
    /// <see cref="HitTakenPair.LogHealthLoss"/>), the hits with the engine's damage after mitigation within 2% of the log's,
    /// and the hits whose terms are the log's rule (no creature hit, <see cref="IncomingHitTerms.LogRule"/>). The log's
    /// mitigated is unmitigated − its damage after mitigation.
    /// </summary>
    public sealed record TakenRow(int Id, string Name, int Hits, int Compared, int SumBroken, double LogMitigated, double EngineMitigated,
        double LogAbsorbed, double EngineAbsorbed, double LogAmount, double EngineAmount, int WithinTwoPercent, int ByLogRule = 0,
        double LogHealthLoss = 0, double EngineHealthLoss = 0)
    {
        /// <summary>The engine's damage after mitigation over the log's, over the compared hits.</summary>
        public double Calibration => LogAmount > 0 ? EngineAmount / LogAmount : 0;

        /// <summary>The engine's health lost over the log's, over the compared hits.</summary>
        public double HealthCalibration => LogHealthLoss > 0 ? EngineHealthLoss / LogHealthLoss : 0;

        public TakenRow Add(TakenRow o) => new(Id, Name, Hits + o.Hits, Compared + o.Compared, SumBroken + o.SumBroken,
            LogMitigated + o.LogMitigated, EngineMitigated + o.EngineMitigated, LogAbsorbed + o.LogAbsorbed, EngineAbsorbed + o.EngineAbsorbed,
            LogAmount + o.LogAmount, EngineAmount + o.EngineAmount, WithinTwoPercent + o.WithinTwoPercent, ByLogRule + o.ByLogRule,
            LogHealthLoss + o.LogHealthLoss, EngineHealthLoss + o.EngineHealthLoss);
    }

    /// <summary>
    /// The hits on the hero by outcome: the log's counts (the exact replay's outcomes are the log's), the expected counts of
    /// the exact replay's chances, and the expected counts of free dice (null without a free-dice run).
    /// </summary>
    public sealed record OutcomeRow(string Outcome, double LogCount, double ExactExpected, double? FreeDiceExpected);

    /// <summary>
    /// One heal ID of the hero's: the log's heals and the engine's, the pairs, then over the pairs the log's and the engine's
    /// <c>amount + overheal</c>, the log's and the engine's crits, and the pairs with the log's heal inside the engine's
    /// spread; then the log's and the engine's <c>amount</c> and <c>overheal</c> over every heal.
    /// </summary>
    public sealed record HealRow(int Id, string Name, int LogHeals, int EngineHeals, int Paired, double LogRaw, double EngineRaw,
        int LogCrits, int EngineCrits, int WithinSpread, double LogAmount, double EngineAmount, double LogOverheal, double EngineOverheal)
    {
        /// <summary>The engine's <c>amount + overheal</c> over the log's, over the pairs.</summary>
        public double Calibration => LogRaw > 0 ? EngineRaw / LogRaw : 0;

        public HealRow Add(HealRow o) => new(Id, Name, LogHeals + o.LogHeals, EngineHeals + o.EngineHeals, Paired + o.Paired,
            LogRaw + o.LogRaw, EngineRaw + o.EngineRaw, LogCrits + o.LogCrits, EngineCrits + o.EngineCrits, WithinSpread + o.WithinSpread,
            LogAmount + o.LogAmount, EngineAmount + o.EngineAmount, LogOverheal + o.LogOverheal, EngineOverheal + o.EngineOverheal);
    }

    /// <summary>
    /// One absorb ID: whether the hero cast it, the log's and the engine's applications, applied amount and absorbed amount.
    /// An absorb of another caster's on the hero has the log's applications and amounts in the engine.
    /// </summary>
    public sealed record AbsorbRow(int Id, string Name, bool ByHero, int LogApplications, int EngineApplications, double LogApplied,
        double EngineApplied, double LogAbsorbed, double EngineAbsorbed)
    {
        /// <summary>The engine's applied amount over the log's.</summary>
        public double Calibration => LogApplied > 0 ? EngineApplied / LogApplied : 0;

        public AbsorbRow Add(AbsorbRow o) => new(Id, Name, ByHero, LogApplications + o.LogApplications, EngineApplications + o.EngineApplications,
            LogApplied + o.LogApplied, EngineApplied + o.EngineApplied, LogAbsorbed + o.LogAbsorbed, EngineAbsorbed + o.EngineAbsorbed);
    }

    /// <summary>
    /// The hero's health: its readings, the corrections and the hits taken, the sum of the engine's health share less the
    /// log's and of its absolute value, and the sum of the engine's max health over the log's.
    /// </summary>
    public sealed record HealthRow(int Readings, int Corrections, int HitsTaken, double ShareDifferenceSum, double AbsoluteShareDifferenceSum,
        double MaxHealthRatioSum)
    {
        public double MeanShareDifference => Readings > 0 ? ShareDifferenceSum / Readings : 0;
        public double MeanAbsoluteShareDifference => Readings > 0 ? AbsoluteShareDifferenceSum / Readings : 0;
        public double MeanMaxHealthRatio => Readings > 0 ? MaxHealthRatioSum / Readings : 0;
        public double CorrectionShare => HitsTaken > 0 ? (double)Corrections / HitsTaken : 0;

        public HealthRow Add(HealthRow o) => new(Readings + o.Readings, Corrections + o.Corrections, HitsTaken + o.HitsTaken,
            ShareDifferenceSum + o.ShareDifferenceSum, AbsoluteShareDifferenceSum + o.AbsoluteShareDifferenceSum, MaxHealthRatioSum + o.MaxHealthRatioSum);
    }

    /// <summary>
    /// One member effect ID of the hero's (<see cref="Core.Domain.Hero.MemberEffectLogIds"/>): the log's and the engine's count
    /// and amount. The log's are its absorbed parts of that ID on the hero and each member's damage of that ID on itself
    /// before absorbs (Aeona's staggered parts of her own hits, and every member's Stagger ticks).
    /// </summary>
    public sealed record EffectRow(int Id, string Name, int LogCount, int EngineCount, double LogAmount, double EngineAmount)
    {
        /// <summary>The engine's amount over the log's.</summary>
        public double Calibration => LogAmount > 0 ? EngineAmount / LogAmount : 0;

        public EffectRow Add(EffectRow o) => new(Id, Name, LogCount + o.LogCount, EngineCount + o.EngineCount, LogAmount + o.LogAmount,
            EngineAmount + o.EngineAmount);
    }

    /// <summary>The sections of one fight or of several; <paramref name="Effects"/> is null for a hero with no member effect ID.</summary>
    public sealed record Tables(IReadOnlyList<TakenRow> Taken, IReadOnlyList<OutcomeRow> Outcomes, IReadOnlyList<HealRow> Healing,
        IReadOnlyList<AbsorbRow> Absorbs, HealthRow Health,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<EffectRow>? Effects = null)
    {
        /// <summary>The rows of a section with <see cref="TargetShare"/> of its total or more whose calibration is off target.</summary>
        public IEnumerable<TakenRow> TakenOffTarget() => Taken.Where(r => r.LogAmount >= TargetShare * Taken.Sum(t => t.LogAmount) && !OnTarget(r.Calibration));
        public IEnumerable<HealRow> HealingOffTarget() => Healing.Where(r => r.LogRaw >= TargetShare * Healing.Sum(h => h.LogRaw) && !OnTarget(r.Calibration));
        public IEnumerable<AbsorbRow> AbsorbsOffTarget() => Absorbs.Where(r => r.ByHero && r.LogApplied >= TargetShare * Absorbs.Where(a => a.ByHero).Sum(a => a.LogApplied)
            && !OnTarget(r.Calibration));
        public bool HealthOnTarget() => Health.CorrectionShare < CorrectionTarget;
    }

    public static bool OnTarget(double calibration) => calibration >= CalibrationLow && calibration <= CalibrationHigh;

    /// <summary>The sections of one exact replay, with the free dice's expected outcomes when there is a free-dice run.</summary>
    public static Tables From(ReplayResult result, IncomingOutcomes? freeDice = null) =>
        new(Taken(result), Outcomes(result, freeDice), Healing(result), Absorbs(result), Health(result),
            result.MemberEffectIds.Count > 0 ? Effects(result) : null);

    /// <summary>The sections of several fights: each row the sum of its rows, the largest first.</summary>
    public static Tables Merge(IEnumerable<Tables> fights)
    {
        var list = fights.ToList();
        var taken = list.SelectMany(t => t.Taken).GroupBy(r => r.Id).Select(g => g.Aggregate((a, b) => a.Add(b)))
            .OrderByDescending(r => r.LogAmount).ThenBy(r => r.Id).ToList();
        var outcomes = list.SelectMany(t => t.Outcomes).GroupBy(r => r.Outcome)
            .Select(g => new OutcomeRow(g.Key, g.Sum(r => r.LogCount), g.Sum(r => r.ExactExpected),
                g.All(r => r.FreeDiceExpected == null) ? null : g.Sum(r => r.FreeDiceExpected ?? 0)))
            .OrderBy(r => Array.IndexOf(OutcomeNames, r.Outcome)).ToList();
        var healing = list.SelectMany(t => t.Healing).GroupBy(r => r.Id).Select(g => g.Aggregate((a, b) => a.Add(b)))
            .OrderByDescending(r => r.LogRaw + r.EngineRaw).ThenBy(r => r.Id).ToList();
        var absorbs = list.SelectMany(t => t.Absorbs).GroupBy(r => (r.Id, r.ByHero)).Select(g => g.Aggregate((a, b) => a.Add(b)))
            .OrderByDescending(r => r.ByHero).ThenByDescending(r => r.LogApplied).ThenBy(r => r.Id).ToList();
        var health = list.Select(t => t.Health).Aggregate(new HealthRow(0, 0, 0, 0, 0, 0), (a, b) => a.Add(b));
        var effects = list.SelectMany(t => t.Effects ?? []).GroupBy(r => r.Id).Select(g => g.Aggregate((a, b) => a.Add(b)))
            .OrderByDescending(r => r.LogAmount).ThenBy(r => r.Id).ToList();
        return new Tables(taken, outcomes, healing, absorbs, health, effects.Count > 0 ? effects : null);
    }

    /// <summary>The outcomes in the order of the measure: hits, then each outcome of the attack table.</summary>
    public static readonly string[] OutcomeNames = ["Hits", "Misses", "Dodges", "Parries", "Blocks", "Crits"];

    private static List<TakenRow> Taken(ReplayResult result) => result.HitsTaken
        .GroupBy(p => p.Log.AbilityId)
        .Select(g =>
        {
            var compared = g.Where(p => p.Log.SumHolds).ToList();
            return new TakenRow(g.Key, g.First().Log.AbilityName, g.Count(), compared.Count, g.Count() - compared.Count,
                compared.Sum(p => p.Log.Unmitigated - p.LogAfterMitigation), compared.Sum(p => p.Engine.Mitigated),
                compared.Sum(p => p.Log.Absorbed), compared.Sum(p => p.Engine.Absorbed),
                compared.Sum(p => p.LogAfterMitigation), compared.Sum(p => p.EngineAfterMitigation),
                compared.Count(p => Math.Abs(p.EngineAfterMitigation - p.LogAfterMitigation) <= Math.Max(HitTolerance * p.LogAfterMitigation, 1.0)),
                g.Count(p => p.ByLogRule),
                compared.Sum(p => p.LogHealthLoss), compared.Sum(p => p.Engine.Amount));
        })
        .OrderByDescending(r => r.LogAmount).ThenBy(r => r.Id).ToList();

    private static List<OutcomeRow> Outcomes(ReplayResult result, IncomingOutcomes? freeDice)
    {
        var log = result.HitsTaken.Aggregate(IncomingOutcomes.None, (sum, p) => sum.Add(IncomingOutcomes.Of(IncomingOutcomes.FromHitType(p.Log.HitType))));
        var exact = result.ExpectedOutcomes;
        double[] Values(IncomingOutcomes o) => [o.Hits, o.Misses, o.Dodges, o.Parries, o.Blocks, o.Crits];
        var l = Values(log);
        var e = Values(exact);
        var f = freeDice == null ? null : Values(freeDice);
        return OutcomeNames.Select((name, i) => new OutcomeRow(name, l[i], e[i], f?[i])).ToList();
    }

    private static List<HealRow> Healing(ReplayResult result)
    {
        var engine = result.Heals.GroupBy(h => h.Log?.AbilityId ?? h.Id).ToDictionary(g => g.Key, g => g.ToList());
        var log = result.LogHeals.GroupBy(h => h.AbilityId).ToDictionary(g => g.Key, g => g.ToList());
        return engine.Keys.Union(log.Keys).Select(id =>
        {
            var e = engine.GetValueOrDefault(id) ?? [];
            var l = log.GetValueOrDefault(id) ?? [];
            var pairs = e.Where(p => p.Log != null).ToList();
            string name = l.FirstOrDefault()?.AbilityName ?? e.First().Name;
            return new HealRow(id, name, l.Count, e.Count, pairs.Count, pairs.Sum(p => p.Log!.Raw), pairs.Sum(p => p.Engine.Raw),
                l.Count(h => h.Crit), e.Count(p => p.Engine.IsCrit), pairs.Count(p => p.WithinSpread),
                l.Sum(h => h.Amount), e.Sum(p => p.Engine.Amount), l.Sum(h => h.Overheal), e.Sum(p => p.Engine.Overheal));
        }).OrderByDescending(r => r.LogRaw + r.EngineRaw).ThenBy(r => r.Id).ToList();
    }

    private static List<AbsorbRow> Absorbs(ReplayResult result)
    {
        // The player is the caster of the log's absorbs of the hero's: an application's source is the player.
        var heroApplications = result.LogAbsorbs.Where(a => a.IsApplication && IsHeros(result, a)).ToList();
        var otherApplications = result.LogAbsorbs.Where(a => a.IsApplication && !IsHeros(result, a)).ToList();
        int player = result.PlayerId;
        var logAbsorbed = result.LogAbsorbed.GroupBy(a => (a.AbilityId, a.Source == player)).ToDictionary(g => g.Key, g => g.Sum(a => a.Amount));
        var rows = new List<AbsorbRow>();
        var heroIds = heroApplications.Select(a => a.AbilityId).Concat(result.AbsorbApplications.Where(a => a.ByHero).Select(a => a.Id))
            .Concat(result.LogAbsorbed.Where(a => a.Source == player).Select(a => a.AbilityId)).Distinct();
        foreach (int id in heroIds)
        {
            var l = heroApplications.Where(a => a.AbilityId == id).ToList();
            var e = result.AbsorbApplications.Where(a => a.ByHero && a.Id == id).ToList();
            string name = l.FirstOrDefault()?.AbilityName ?? e.FirstOrDefault()?.Name
                ?? result.LogAbsorbed.First(a => a.AbilityId == id).AbilityName;
            rows.Add(new AbsorbRow(id, name, true, l.Count, e.Count, l.Sum(a => a.Absorb ?? 0), PairedApplied(l, e),
                logAbsorbed.GetValueOrDefault((id, true)), result.EngineAbsorbed.GetValueOrDefault(id)));
        }
        foreach (var g in otherApplications.Where(a => a.Target == player).GroupBy(a => a.AbilityId))
        {
            var e = result.AbsorbApplications.Where(a => !a.ByHero && a.Id == g.Key).ToList();
            rows.Add(new AbsorbRow(g.Key, g.First().AbilityName, false, g.Count(), e.Count, g.Sum(a => a.Absorb ?? 0), e.Sum(a => a.Amount),
                logAbsorbed.GetValueOrDefault((g.Key, false)), result.ExternalAbsorbed.GetValueOrDefault(g.Key)));
        }
        return rows.OrderByDescending(r => r.ByHero).ThenByDescending(r => r.LogApplied).ThenBy(r => r.Id).ToList();
    }

    private static bool IsHeros(ReplayResult result, LogAbsorbAura a) => a.Source == result.PlayerId;

    /// <summary>
    /// The engine's applied amount at the log's applications: each <c>applybuff</c> with an amount takes the engine's
    /// application of its target nearest it within <see cref="ApplicationPairSeconds"/> no other took. A refresh logs no
    /// amount (Helena's barrier: 1,432 <c>applybuff</c>s and 2,296 <c>refreshbuff</c>s), so the engine's applications at
    /// refreshes stay out of the sum.
    /// </summary>
    private static double PairedApplied(List<LogAbsorbAura> log, List<AbsorbApplication> engine)
    {
        var taken = new HashSet<AbsorbApplication>(ReferenceEqualityComparer.Instance);
        double sum = 0;
        foreach (var a in log.Where(a => a.Absorb is > 0))
        {
            var e = engine.Where(x => x.Target == a.Target && !taken.Contains(x) && Math.Abs(x.Time - a.Time) <= ApplicationPairSeconds)
                .OrderBy(x => Math.Abs(x.Time - a.Time)).FirstOrDefault();
            if (e == null) continue;
            taken.Add(e);
            sum += e.Amount;
        }
        return sum;
    }

    /// <summary>An engine application pairs with a log application this far from it.</summary>
    public const double ApplicationPairSeconds = 0.1;

    private static List<EffectRow> Effects(ReplayResult result)
    {
        int player = result.PlayerId;
        return result.MemberEffectIds.Select(id =>
        {
            var parts = result.LogAbsorbed.Where(a => a.AbilityId == id && a.Source == player && a.Target == player).ToList();
            var self = result.LogSelfDamage.Where(d => d.AbilityId == id).ToList();
            var (engine, count) = result.EngineMemberEffects.GetValueOrDefault(id);
            string name = parts.FirstOrDefault()?.AbilityName ?? self.FirstOrDefault()?.AbilityName ?? $"Effect {id}";
            return new EffectRow(id, name, parts.Count + self.Count, count, parts.Sum(a => a.Amount) + self.Sum(d => d.BeforeAbsorbs), engine);
        }).ToList();
    }

    private static HealthRow Health(ReplayResult result)
    {
        var r = result.HealthReadings;
        return new HealthRow(r.Count, r.Count(x => x.Corrected), result.HitsTaken.Count,
            r.Sum(x => x.ShareDifference), r.Sum(x => Math.Abs(x.ShareDifference)), r.Sum(x => x.LogMax > 0 ? x.EngineMax / x.LogMax : 0));
    }
}
