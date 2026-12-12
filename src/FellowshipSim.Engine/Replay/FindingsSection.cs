using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace FellowshipSim.Engine.Replay;

internal static class FindingsSection
{
    private const int TimelineBins = 120;

    private const double MinBarHeight = 2.0;

    private const int StateDigits = 4;

    private const string StatesProperty = "s", AurasProperty = "a";

    public static HashSet<int> Render(StringBuilder html, IReadOnlyList<Finding> findings, ReplayResult result)
    {
        var linkedSteps = new HashSet<int>();
        var states = new List<IssueState>();
        var issues = findings.Sum(f => f.Issues.Count);
        html.Append($"<h2>Findings ({findings.Count:N0})</h2><div class=\"muted\">{issues:N0} issues, one finding for each damage ID, resource, aura, ability and proc, in the order of work of docs/REPLAY_ACCURACY.md. A row opens to its numbers and examples. Findings JSON has these findings for /replay-fix.</div>");

        if (result.UnmodeledAbilities.Count > 0 || result.UnmodeledCustomizations.Count > 0)
        {
            html.Append("<h3>Unmodeled content</h3><div class=\"panel\">");
            if (result.UnmodeledAbilities.Count > 0)
            {
                html.Append($"<div>Abilities: {Html(string.Join(", ", result.UnmodeledAbilities.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} ({kv.Value:N0} casts)")))}</div>");
            }
            if (result.UnmodeledCustomizations.Count > 0) html.Append($"<div>Customizations: {Html(string.Join(", ", result.UnmodeledCustomizations))}</div>");
            html.Append("</div>");
        }

        foreach (var group in findings.GroupBy(f => f.Group))
        {
            var collapsed = group.Key == FindingGroup.WithinTargets;
            if (collapsed) html.Append($"<details class=\"panel\"><summary>{GroupTitle(group.Key)} ({group.Count():N0})</summary>");
            else html.Append($"<h3>{GroupTitle(group.Key)} ({group.Count():N0})</h3><div class=\"muted\">{GroupNote(group.Key)}</div>");
            html.Append($"<div class=\"{(collapsed ? "scroll" : "panel scroll")}\"><table class=\"findings\"><thead><tr><th>Subject</th><th class=num>ID</th><th class=num>Impact</th><th class=num>Issues</th><th>Numbers</th><th class=num>First</th></tr></thead><tbody>");
            foreach (var finding in group) RenderFinding(html, finding, result, states, linkedSteps);
            html.Append("</tbody></table></div>");
            if (collapsed) html.Append("</details>");
        }

        html.Append("<script type=\"application/json\" id=\"engine-states\">");
        html.Append(StatesJson(states));
        html.Append("</script><script>");
        html.Append(Script);
        html.Append("</script>");
        return linkedSteps;
    }

    private static string GroupTitle(FindingGroup group) => group switch
    {
        FindingGroup.UnmodeledContent => "Damage with no engine hit",
        FindingGroup.Calibration => "Calibration",
        FindingGroup.HitCounts => "Hit counts",
        FindingGroup.ReplayPairing => "Replay pairing",
        FindingGroup.Ticks => "Ticks",
        FindingGroup.Resources => "Resources",
        FindingGroup.Auras => "Auras",
        FindingGroup.CastsAndCooldowns => "Casts and cooldowns",
        FindingGroup.Procs => "Procs",
        _ => "Within the targets",
    };

    private static string GroupNote(FindingGroup group) => group switch
    {
        FindingGroup.UnmodeledContent => "Damage IDs in the log with no engine hit at all.",
        FindingGroup.Calibration => "Mean log/engine off 1.00, or ratios wider than the damage spread. Impact is log damage x |1 - ratio| over the log's damage.",
        FindingGroup.HitCounts => "Engine-only and missing hits. Impact is their damage over the log's damage.",
        FindingGroup.ReplayPairing => "Out-of-range hits fit another engine hit of their release, and release totals match the log: the replay paired log hits with the wrong engine hits, so single hits' ratios are not the game's. Impact is the release totals' offset and the unmatched hits. The place to read is LogOutcomeSource.",
        FindingGroup.Ticks => "Damage IDs inside their damage targets with periodic tick issues.",
        FindingGroup.Resources => "The replay takes the log's reading after every check, so each issue is one step's difference. Net is what the engine gains too little or too much over the fight.",
        FindingGroup.Auras => "The replay takes the log's stacks after every check, so each issue is one step's difference.",
        FindingGroup.CastsAndCooldowns => "Log casts the engine refuses or times differently.",
        FindingGroup.Procs => "Proc rolls the log and the engine disagree on.",
        _ => "",
    };

    private static void RenderFinding(StringBuilder html, Finding finding, ReplayResult result, List<IssueState> states, HashSet<int> linkedSteps)
    {
        html.Append($"<tr class=\"finding\" tabindex=\"0\"><td>{Html(finding.Name)}</td><td class=num>{(finding.Entity.Id > 0 ? finding.Entity.Id : "—")}</td>");
        html.Append($"<td class=num>{(finding.Impact is { } impact ? impact.ToString("0.00%", CultureInfo.InvariantCulture) : "—")}</td><td class=num>{finding.Issues.Count:N0}</td>");
        html.Append($"<td class=\"wrap\">{Html(finding.Headline)}</td><td class=num>{(finding.Issues.Count > 0 ? $"{finding.Issues.Min(i => i.Time):F1}s" : "—")}</td></tr>");

        html.Append("<tr class=\"finding-detail\" hidden><td colspan=\"6\">");
        if (finding.Issues.Count > 0)
        {
            html.Append("<strong>Issues over the fight</strong>");
            Timeline(html, finding.Issues, result.DurationSeconds);
        }
        if (finding.Facts.Count > 0)
        {
            html.Append("<ul>");
            foreach (var fact in finding.Facts) html.Append($"<li>{Html(fact)}</li>");
            html.Append("</ul>");
        }
        if (finding.Splits.Count > 0)
        {
            html.Append("<strong>Conditions dividing the ratio</strong><div class=\"scroll\"><table><thead><tr><th>Condition</th><th class=num>Ratio with</th><th class=num>Hits</th><th class=num>Ratio without</th><th class=num>Hits</th></tr></thead><tbody>");
            foreach (var split in finding.Splits)
            {
                html.Append($"<tr><td class=\"wrap\">{Html(split.Condition)}</td><td class=num>{split.RatioWith:F3}</td><td class=num>{split.HitsWith:N0}</td><td class=num>{split.RatioWithout:F3}</td><td class=num>{split.HitsWithout:N0}</td></tr>");
            }
            html.Append("</tbody></table></div>");
        }
        if (finding.Examples.Count > 0)
        {
            html.Append("<div class=\"muted\">");
            html.Append(Html(string.Join(" · ", finding.Issues.GroupBy(ReplayFindings.Kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Count():N0} {g.Key}"))));
            html.Append("</div><div class=\"scroll\"><table class=\"issues\"><thead><tr><th class=num>Time</th><th class=num>Step</th><th>Example</th><th class=num>Expected</th><th class=num>Observed</th><th class=num>Deviation</th><th class=num>Relative</th><th></th></tr></thead><tbody>");
            foreach (var example in finding.Examples)
            {
                linkedSteps.Add(example.Step);
                var unit = example.Expected?.Unit ?? "";
                html.Append($"<tr><td class=num>{example.Time:F3}</td><td class=num><a href=\"#step-{example.Step}\">{example.Step}</a></td><td class=\"wrap\">{Html(example.Message)}</td>");
                html.Append($"<td class=num>{(example.Expected is { } expected ? Html(expected.ToString()) : "—")}</td>");
                html.Append($"<td class=num>{(example.Observed is { } observed ? Html(ExpectedRange.Format(observed, unit)) : "—")}</td>");
                html.Append($"<td class=num>{(example.Deviation is { } deviation ? Html((deviation > 0 ? "+" : "") + ExpectedRange.Format(deviation, unit)) : "—")}</td>");
                html.Append($"<td class=num>{(example.RelativeDeviation is { } rel ? rel.ToString("+0.0%;-0.0%;0.0%", CultureInfo.InvariantCulture) : "—")}</td>");
                if (example.State is { } state)
                {
                    html.Append($"<td><button class=\"state\" data-s=\"{states.Count}\">Engine state</button></td></tr>");
                    states.Add(new IssueState(example, state));
                }
                else html.Append("<td></td></tr>");
            }
            html.Append("</tbody></table></div>");
        }
        html.Append("</td></tr>");
    }

    private static void Timeline(StringBuilder html, IReadOnlyList<ReplayIssue> issues, double duration)
    {
        const double Height = 24;
        var bins = new int[TimelineBins];
        var seconds = Math.Max(1.0, Math.Max(duration, issues.Max(i => i.Time)));
        foreach (var issue in issues) bins[Math.Clamp((int)(issue.Time / seconds * TimelineBins), 0, TimelineBins - 1)]++;
        var peak = bins.Max();
        html.Append($"<svg class=\"timeline\" viewBox=\"0 0 {TimelineBins} {Height:F0}\" preserveAspectRatio=\"none\" role=\"img\"><rect class=\"track\" width=\"{TimelineBins}\" height=\"{Height:F0}\"/>");
        for (var i = 0; i < TimelineBins; i++)
        {
            if (bins[i] == 0) continue;
            var height = Math.Max(MinBarHeight, Height * bins[i] / peak);
            html.Append(FormattableString.Invariant($"<rect x=\"{i}\" y=\"{Height - height:F1}\" width=\"0.9\" height=\"{height:F1}\"/>"));
        }
        html.Append($"</svg><div class=\"timeline-axis muted\"><span>0:00</span><span>{(int)seconds / SimTime.SecondsPerMinute}:{(int)seconds % SimTime.SecondsPerMinute:00}</span></div>");
    }

    private static string StatesJson(List<IssueState> states)
    {
        var auraIndex = new Dictionary<AuraKey, int>();
        var auraList = new List<AuraKey>();
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            void Number(double value) => writer.WriteNumberValue(Math.Round(value, StateDigits));
            void NullableNumber(double? value) { if (value is { } number) Number(number); else writer.WriteNullValue(); }
            void Auras(IReadOnlyList<EngineAura> auras)
            {
                writer.WriteStartArray();
                foreach (var aura in auras)
                {
                    var key = new AuraKey(aura.Name, aura.LogId, aura.Modifiers);
                    if (!auraIndex.TryGetValue(key, out var index))
                    {
                        auraIndex[key] = index = auraList.Count;
                        auraList.Add(key);
                    }
                    writer.WriteStartArray();
                    writer.WriteNumberValue(index);
                    writer.WriteNumberValue(aura.Stacks);
                    NullableNumber(aura.SecondsLeft);
                    writer.WriteEndArray();
                }
                writer.WriteEndArray();
            }

            writer.WriteStartObject();
            writer.WritePropertyName(StatesProperty);
            writer.WriteStartArray();
            foreach (var (issue, state) in states)
            {
                writer.WriteStartArray();
                Number(state.Time);
                writer.WriteStringValue(issue.Message);

                var hero = state.Hero;
                writer.WriteStartArray();
                foreach (var value in new[] { hero.PrimaryAttribute, hero.CritChance, hero.CritChanceAgainstTarget, hero.CritMultiplier, hero.Haste, hero.Expertise, hero.Spirit, hero.DamageScale, hero.GlobalCooldownEnd }) Number(value);
                writer.WriteStringValue(string.Join(", ", hero.Resources.Select(x => $"{x.Name} {x.Current.ToString("0.##", CultureInfo.InvariantCulture)}/{x.Max.ToString("0.##", CultureInfo.InvariantCulture)}")));
                writer.WriteStringValue(hero.CurrentCast);
                writer.WriteStringValue(hero.CurrentChannel);
                writer.WriteNumberValue(hero.ActiveEnemies);
                Auras(hero.Auras);
                writer.WriteEndArray();

                if (state.Target is { } target)
                {
                    writer.WriteStartArray();
                    writer.WriteStringValue($"{target.Name} ({target.Id}.{target.InstanceId})");
                    Number(target.HealthFraction);
                    Number(target.IncomingDamageMultiplier);
                    Auras(target.Auras);
                    writer.WriteEndArray();
                }
                else writer.WriteNullValue();

                if (state.Hit is { } hit)
                {
                    writer.WriteStartArray();
                    writer.WriteStringValue($"{hit.AbilityName} ({hit.AbilityId})");
                    Number(hit.BaseDamage);
                    NullableNumber(hit.HitDamageMultiplier);
                    NullableNumber(hit.AbilityDamageMultiplier);
                    Number(hit.TargetDamageMultiplier);
                    Number(hit.CritChance);
                    NullableNumber(hit.CastCritChance);
                    NullableNumber(hit.ExtraCritChance);
                    Number(hit.CritMultiplier);
                    Number(hit.TickFraction);
                    writer.WriteBooleanValue(hit.Snapshot == true);
                    Number(hit.ReleaseTime);
                    NullableNumber(hit.LandingTime);
                    writer.WriteEndArray();
                }
                else writer.WriteNullValue();

                if (state.Cast is { } cast)
                {
                    writer.WriteStartArray();
                    writer.WriteStringValue(cast.Ability);
                    Number(cast.CastTime);
                    Number(cast.GlobalCooldown);
                    writer.WriteBooleanValue(cast.GlobalCooldownScalesWithHaste);
                    Number(cast.CooldownLeft);
                    writer.WriteNumberValue(cast.Charges);
                    Number(cast.CooldownRate);
                    writer.WriteStringValue(cast.Refusal);
                    writer.WriteEndArray();
                }
                else writer.WriteNullValue();
                writer.WriteEndArray();
            }
            writer.WriteEndArray();

            writer.WritePropertyName(AurasProperty);
            writer.WriteStartArray();
            foreach (var (name, logId, modifiers) in auraList)
            {
                writer.WriteStartArray();
                writer.WriteStringValue(name);
                writer.WriteNumberValue(logId);
                writer.WriteStartArray();
                foreach (var modifier in modifiers) writer.WriteStringValue($"{modifier.Type} {modifier.Operation} {modifier.Value.ToString("0.####", CultureInfo.InvariantCulture)}");
                writer.WriteEndArray();
                writer.WriteEndArray();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private const string Script = """
(()=>{const root=window.reviewRoot??document,d=JSON.parse(root.querySelector('#engine-states').textContent),A=d.a;
const e=s=>String(s??'').replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
const p=v=>(v*100).toFixed(2)+'%',f=v=>v==null?'—':String(v),t=v=>v==null?'never':v.toFixed(3)+'s';
const auras=l=>l.length?l.map(([i,st,left])=>{const[n,id,m]=A[i];return e(n)+(id>0?' ('+id+')':'')+' x'+st+(left==null?'':', '+left.toFixed(3)+'s left')+(m.length?'<span class="muted"> — '+e(m.map(x=>n+' x'+st+': '+x).join('; '))+'</span>':'')}).join('<br>'):'none';
const draw=([time,msg,h,g,x,c])=>{let o='<div class="muted">'+e(msg)+'</div><div class="grid"><div><strong>Hero</strong> <span class="muted">@ '+time.toFixed(3)+'s</span><br>'
+'Primary attribute '+h[0]+' · crit '+p(h[1])+' ('+p(h[2])+' against the target) · crit multiplier '+h[3]+'<br>'
+'Haste '+p(h[4])+' · Expertise '+p(h[5])+' · Spirit '+p(h[6])+' · damage scale '+h[7]+'<br>Resources: '+e(h[9])+'<br>'
+'Global cooldown ends '+h[8].toFixed(3)+'s · casting '+e(h[10]??'nothing')+' · channeling '+e(h[11]??'nothing')+' · '+h[12]+' active enemies<br>Auras:<br>'+auras(h[13])+'</div>';
if(g)o+='<div><strong>Target</strong> '+e(g[0])+'<br>Health '+p(g[1])+' · incoming damage multiplier '+g[2]+'<br>Auras:<br>'+auras(g[3])+'</div>';
if(x)o+='<div><strong>Hit</strong> '+e(x[0])+'<br>Base damage '+x[1].toFixed(1)+' · tick fraction '+x[9]+(x[10]?' · snapshot':'')+'<br>Hit damage multiplier '+f(x[2])+' · ability damage multiplier '+f(x[3])+' · target damage multiplier '+x[4]+'<br>'
+'Crit chance '+p(x[5])+' (cast '+(x[6]==null?'—':p(x[6]))+', hit '+(x[7]==null?'—':p(x[7]))+') · crit multiplier '+x[8]+'<br>Released '+t(x[11])+' · landed '+t(x[12])+'</div>';
if(c)o+='<div><strong>Cast</strong> '+e(c[0])+'<br>Cast time '+c[1].toFixed(3)+'s · global cooldown '+c[2]+'s'+(c[3]?' (hasted)':'')+'<br>Cooldown left '+c[4].toFixed(3)+'s · '+c[5]+' charges · cooldown rate '+c[6]+(c[7]?'<br>Refusal: '+e(c[7]):'')+'</div>';
return o+'</div>'};
const toggle=row=>{const d=row.nextElementSibling;d.hidden=!d.hidden;row.classList.toggle('open',!d.hidden)};
root.addEventListener('keydown',ev=>{if(ev.key==='Enter'&&ev.target.matches('tr.finding'))toggle(ev.target)});
const openStep=t=>{for(let p=t;p;p=p.parentElement?.closest('details'))p.open=true};
if(location.hash.startsWith('#step-'))openStep(root.querySelector(location.hash));
root.addEventListener('click',ev=>{const link=ev.target.closest('a[href^="#step-"]');if(link){openStep(root.querySelector(link.getAttribute('href')));return}const finding=ev.target.closest('tr.finding');if(finding){toggle(finding);return}const b=ev.target.closest('button.state');if(!b)return;const row=b.closest('tr'),next=row.nextElementSibling;
if(next&&next.classList.contains('state-row')){next.remove();return}
const r=document.createElement('tr');r.className='state-row';r.innerHTML='<td colspan="8">'+draw(d.s[+b.dataset.s])+'</td>';row.after(r)})})();
""";

    private static string Html(string text) => WebUtility.HtmlEncode(text);

    private readonly record struct IssueState(ReplayIssue Issue, EngineState State);

    private readonly record struct AuraKey(string Name, int LogId, IReadOnlyList<StatModifier> Modifiers);
}
