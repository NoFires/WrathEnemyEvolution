using System;
using System.Collections.Generic;
using System.Text;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.Utility;
using WrathEnemyEvolution.Blueprints;
using WrathEnemyEvolution.Core;
using WrathEnemyEvolution.Feedback;

namespace WrathEnemyEvolution.Mechanics
{
    /// <summary>
    /// Runtime executor for M1 Counterplay Payoffs.
    /// Tracks all player/enemy payoff buffs independently from EliteAffixRuntime.s_Buffs,
    /// enforces per-source and party ICDs via CounterplayPayoffTracker, and applies bounded
    /// incoming/spell damage multipliers via EventBus IGlobalRulebookHandler&lt;RuleCalculateDamage&gt;.
    /// </summary>
    public sealed class CounterplayPayoffRuntime : IGlobalRulebookHandler<RuleCalculateDamage>
    {
        private static readonly CounterplayPayoffTracker s_Tracker = new CounterplayPayoffTracker();
        private static readonly List<Buff> s_TrackedBuffs = new List<Buff>();

        private static bool IsRemovable(Buff buff) =>
            buff != null && buff.IsAttached && !buff.IsDisposed && buff.Owner?.Unit?.IsDisposed == false;

        private static void SafeRemoveBuff(Buff buff)
        {
            if (IsRemovable(buff))
                buff.Remove();
        }

        private static bool IsLivingEnemy(UnitEntityData unit) =>
            EnemyScope.IsEnemy(unit) && !unit.Descriptor.State.IsDead && unit.Descriptor.HPLeft > 0;

        private static bool IsLivingPlayerUnit(UnitEntityData unit) =>
            unit != null && !unit.IsDisposed && unit.IsInGame && unit.IsPlayerFaction
            && !unit.Descriptor.State.IsDead && unit.Descriptor.HPLeft > 0 && unit.Buffs != null;

        public static bool TryTrigger(
            CounterplayTriggerKind trigger,
            UnitEntityData source,
            UnitEntityData actor = null,
            IReadOnlyList<UnitEntityData> partnerTargets = null,
            string detailCn = null,
            string detailEn = null)
        {
            if (!Main.IsEnabled || Main.Settings == null || !Main.Settings.EnableCounterplayPayoffs
                || source == null || source.IsDisposed || string.IsNullOrEmpty(source.UniqueId))
                return false;

            bool sourceAlive = !source.IsDisposed && !source.Descriptor.State.IsDead
                && source.Descriptor.HPLeft > 0 && EnemyScope.IsEnemy(source);

            List<UnitEntityData> livingPartners = null;
            if (partnerTargets != null && partnerTargets.Count > 0)
            {
                var seenPartners = new HashSet<UnitEntityData>();
                for (int i = 0; i < partnerTargets.Count; i++)
                {
                    var partner = partnerTargets[i];
                    if (partner != null && partner != source && IsLivingEnemy(partner) && seenPartners.Add(partner))
                        (livingPartners ??= new List<UnitEntityData>()).Add(partner);
                }
            }
            bool hasLivingPartners = livingPartners != null && livingPartners.Count > 0;

            var decision = s_Tracker.Evaluate(
                trigger,
                source.UniqueId,
                Main.CombatSeconds,
                enabled: true,
                sourceAlive: sourceAlive,
                hasLivingPartners: hasLivingPartners);
            if (!decision.Accepted)
                return false;

            var validActor = IsLivingPlayerUnit(actor) ? actor : null;

            if (decision.ApplyEnemyExposed && sourceAlive && decision.EnemyExposedSeconds > 0f)
            {
                ApplyTrackedBuff(source, EliteAffixBlueprints.BuffCounterplayExposed, decision.EnemyExposedSeconds, validActor ?? source);
            }

            if (decision.ApplyExposedToPartners && livingPartners != null && decision.EnemyExposedSeconds > 0f)
            {
                for (int i = 0; i < livingPartners.Count; i++)
                {
                    var partner = livingPartners[i];
                    ApplyTrackedBuff(partner, EliteAffixBlueprints.BuffCounterplayExposed, decision.EnemyExposedSeconds, validActor ?? partner);
                }
            }

            if (decision.ApplyPartyMomentum && decision.PartyMomentumSeconds > 0f)
            {
                ApplyPartyBuff(EliteAffixBlueprints.BuffTacticalOpening, decision.PartyMomentumSeconds, validActor, rangeFromActorMeters: null);
            }

            if (decision.ApplySpellOpening && decision.SpellOpeningSeconds > 0f)
            {
                ApplyPartyBuff(EliteAffixBlueprints.BuffSpellOpening, decision.SpellOpeningSeconds, validActor, rangeFromActorMeters: 15f);
            }

            EmitFeedback(trigger, decision, source, sourceAlive, validActor, hasLivingPartners, detailCn, detailEn);
            return true;
        }

        public void OnEventAboutToTrigger(RuleCalculateDamage evt)
        {
            if (!Main.IsEnabled || Main.Settings == null || !Main.Settings.EnableCounterplayPayoffs
                || evt?.Initiator == null || evt.Initiator.IsDisposed
                || evt.Target == null || evt.Target.IsDisposed
                || evt.ParentRule == null)
                return;

            if (!evt.Initiator.IsPlayerFaction || !EnemyScope.IsEnemy(evt.Target))
                return;

            float bonusRatio = 0f;

            var exposedBp = EliteAffixBlueprints.BuffCounterplayExposed;
            if (exposedBp != null && evt.Target.Buffs?.GetBuff(exposedBp)?.IsActive == true)
            {
                bonusRatio += CounterplayPayoffPolicy.ResolveIncomingDamageBonusRatio(true);
            }

            var weapon = evt.DamageBundle?.Weapon;
            bool isSpellDamage = evt.DamageBundle != null && (
                weapon == null
                || evt.ParentRule.SourceAbility?.IsSpell == true
                || weapon.Blueprint?.Category == WeaponCategory.Ray
                || weapon.Blueprint?.Category == WeaponCategory.Touch);
            if (isSpellDamage)
            {
                var tacticalBp = EliteAffixBlueprints.BuffTacticalOpening;
                var spellBp = EliteAffixBlueprints.BuffSpellOpening;
                bool hasTactical = tacticalBp != null && evt.Initiator.Buffs?.GetBuff(tacticalBp)?.IsActive == true;
                bool hasSpell = spellBp != null && evt.Initiator.Buffs?.GetBuff(spellBp)?.IsActive == true;
                int spellPct = CounterplayPayoffPolicy.ResolveSpellDamageBonusPercent(hasTactical, hasSpell);
                if (spellPct > 0)
                    bonusRatio += spellPct / 100f;
            }

            if (bonusRatio > 0f)
            {
                evt.ParentRule.ModifierBonus = (evt.ParentRule.ModifierBonus ?? 0f) + bonusRatio;
            }
        }

        public void OnEventDidTrigger(RuleCalculateDamage evt) { }

        public static void Tick()
        {
            if (s_TrackedBuffs.Count == 0)
                return;

            for (int i = s_TrackedBuffs.Count - 1; i >= 0; i--)
            {
                var buff = s_TrackedBuffs[i];
                if (!IsRemovable(buff) || !buff.IsActive)
                    s_TrackedBuffs.RemoveAt(i);
            }
        }

        public static void ResetCombatState()
        {
            for (int i = 0; i < s_TrackedBuffs.Count; i++)
                SafeRemoveBuff(s_TrackedBuffs[i]);
            s_TrackedBuffs.Clear();
            s_Tracker.Reset();
        }

        internal static void CollectHudEntries(List<CombatHudEntry> output, bool zh)
        {
            if (!Main.IsEnabled || Main.Settings == null || !Main.Settings.EnableCounterplayPayoffs
                || output == null || s_TrackedBuffs.Count == 0)
                return;

            double tacticalLeft = 0;
            double spellLeft = 0;
            var tacticalBp = EliteAffixBlueprints.BuffTacticalOpening;
            var spellBp = EliteAffixBlueprints.BuffSpellOpening;

            for (int i = 0; i < s_TrackedBuffs.Count; i++)
            {
                var buff = s_TrackedBuffs[i];
                if (!IsRemovable(buff) || !buff.IsActive || !buff.Owner.Unit.IsPlayerFaction)
                    continue;

                double left = buff.TimeLeft.TotalSeconds;
                if (left <= 0)
                    continue;

                if (tacticalBp != null && buff.Blueprint == tacticalBp && left > tacticalLeft)
                    tacticalLeft = left;
                else if (spellBp != null && buff.Blueprint == spellBp && left > spellLeft)
                    spellLeft = left;
            }

            if (tacticalLeft > 0)
            {
                output.Add(new CombatHudEntry(
                    CombatHudCategory.PayoffMomentum,
                    TelegraphVisualStyle.Fire,
                    zh ? "洞察破绽" : "Tactical Opening",
                    zh ? $"+{CounterplayPayoffPolicy.TacticalOpeningAttackBonus} 攻击/武器伤 · +{CounterplayPayoffPolicy.TacticalOpeningSpellDamageBonusPercent}% 法伤"
                       : $"+{CounterplayPayoffPolicy.TacticalOpeningAttackBonus} AB/weapon dmg · +{CounterplayPayoffPolicy.TacticalOpeningSpellDamageBonusPercent}% spell dmg",
                    CombatHudPolicy.FormatTimingBadge(false, false, (float)tacticalLeft, zh),
                    (float)tacticalLeft,
                    "#74D7DA"));
            }

            if (spellLeft > 0)
            {
                output.Add(new CombatHudEntry(
                    CombatHudCategory.PayoffMomentum,
                    TelegraphVisualStyle.Arcane,
                    zh ? "施法破口" : "Spell Opening",
                    zh ? $"+{CounterplayPayoffPolicy.SpellOpeningAttackBonus} 攻击 · +{CounterplayPayoffPolicy.SpellOpeningSpellDamageBonusPercent}% 法伤"
                       : $"+{CounterplayPayoffPolicy.SpellOpeningAttackBonus} AB · +{CounterplayPayoffPolicy.SpellOpeningSpellDamageBonusPercent}% spell dmg",
                    CombatHudPolicy.FormatTimingBadge(false, false, (float)spellLeft, zh),
                    (float)spellLeft + 1f,
                    "#74D7DA"));
            }
        }

        internal static void AppendBattleReport(StringBuilder text, bool zh)
        {
            if (!Main.IsEnabled || Main.Settings == null || !Main.Settings.EnableCounterplayPayoffs)
                return;

            double tacticalLeft = 0;
            double spellLeft = 0;
            var tacticalBp = EliteAffixBlueprints.BuffTacticalOpening;
            var spellBp = EliteAffixBlueprints.BuffSpellOpening;

            for (int i = 0; i < s_TrackedBuffs.Count; i++)
            {
                var buff = s_TrackedBuffs[i];
                if (!IsRemovable(buff) || !buff.IsActive || !buff.Owner.Unit.IsPlayerFaction)
                    continue;

                double left = buff.TimeLeft.TotalSeconds;
                if (left <= 0)
                    continue;

                if (tacticalBp != null && buff.Blueprint == tacticalBp && left > tacticalLeft)
                    tacticalLeft = left;
                else if (spellBp != null && buff.Blueprint == spellBp && left > spellLeft)
                    spellLeft = left;
            }

            int total = s_Tracker.TotalTriggered;
            if (total <= 0 && tacticalLeft <= 0 && spellLeft <= 0)
                return;

            if (text.Length > 0)
                text.AppendLine();

            text.AppendLine(zh ? "<b>反制收益</b>" : "<b>Counterplay payoffs</b>");
            text.Append(zh ? $"本战已触发 {total} 次" : $"Triggered {total}x this combat");
            if (s_Tracker.LastTrigger is CounterplayTriggerKind last)
            {
                var (cn, en) = CounterplayPayoffPolicy.GetTriggerLabel(last);
                text.Append(zh ? $" · 最近：{cn}" : $" · Last: {en}");
            }
            text.AppendLine();

            if (tacticalLeft > 0)
            {
                text.AppendLine(zh
                    ? $"<color=#74D7DA>洞察破绽</color> · 剩余 {Math.Ceiling(tacticalLeft):0} 秒（+{CounterplayPayoffPolicy.TacticalOpeningAttackBonus} 攻击/武器伤，+{CounterplayPayoffPolicy.TacticalOpeningSpellDamageBonusPercent}% 法伤）"
                    : $"<color=#74D7DA>Tactical Opening</color> · {Math.Ceiling(tacticalLeft):0}s left (+{CounterplayPayoffPolicy.TacticalOpeningAttackBonus} AB/weapon dmg, +{CounterplayPayoffPolicy.TacticalOpeningSpellDamageBonusPercent}% spell dmg)");
            }

            if (spellLeft > 0)
            {
                text.AppendLine(zh
                    ? $"<color=#74D7DA>施法破口</color> · 剩余 {Math.Ceiling(spellLeft):0} 秒（+{CounterplayPayoffPolicy.SpellOpeningAttackBonus} 攻击，+{CounterplayPayoffPolicy.SpellOpeningSpellDamageBonusPercent}% 法伤）"
                    : $"<color=#74D7DA>Spell Opening</color> · {Math.Ceiling(spellLeft):0}s left (+{CounterplayPayoffPolicy.SpellOpeningAttackBonus} AB, +{CounterplayPayoffPolicy.SpellOpeningSpellDamageBonusPercent}% spell dmg)");
            }
        }

        private static void ApplyPartyBuff(
            BlueprintBuff blueprint,
            float seconds,
            UnitEntityData validActor,
            float? rangeFromActorMeters)
        {
            if (blueprint == null || seconds <= 0f)
                return;

            var recipients = new HashSet<UnitEntityData>();
            if (validActor != null)
                recipients.Add(validActor);

            var party = Game.Instance?.Player?.PartyAndPets;
            if (party != null)
            {
                for (int i = 0; i < party.Count; i++)
                {
                    var member = party[i];
                    if (!IsLivingPlayerUnit(member))
                        continue;

                    if (rangeFromActorMeters.HasValue && validActor != null
                        && member != validActor && member.DistanceTo(validActor) > rangeFromActorMeters.Value)
                        continue;

                    recipients.Add(member);
                }
            }

            foreach (var unit in recipients)
                ApplyTrackedBuff(unit, blueprint, seconds, validActor ?? unit);
        }

        private static Buff ApplyTrackedBuff(UnitEntityData target, BlueprintBuff blueprint, float seconds, UnitEntityData caster)
        {
            if (target == null || target.IsDisposed || target.Buffs == null || blueprint == null || seconds <= 0f)
                return null;

            var existing = target.Buffs.GetBuff(blueprint);
            if (existing != null && existing.IsActive && existing.TimeLeft.TotalSeconds >= seconds)
            {
                if (!s_TrackedBuffs.Contains(existing))
                    s_TrackedBuffs.Add(existing);
                return existing;
            }

            var safeCaster = (caster != null && !caster.IsDisposed) ? caster : target;
            var buff = target.Buffs.AddBuff(blueprint, safeCaster, TimeSpan.FromSeconds(seconds));
            if (buff != null && !s_TrackedBuffs.Contains(buff))
                s_TrackedBuffs.Add(buff);
            return buff;
        }

        private static void EmitFeedback(
            CounterplayTriggerKind trigger,
            CounterplayPayoffDecision decision,
            UnitEntityData source,
            bool sourceAlive,
            UnitEntityData validActor,
            bool hasLivingPartners,
            string detailCn,
            string detailEn)
        {
            var (labelCn, labelEn) = CounterplayPayoffPolicy.GetTriggerLabel(trigger);

            var cnEffects = new List<string>(3);
            var enEffects = new List<string>(3);

            if (decision.ApplyEnemyExposed && sourceAlive)
            {
                cnEffects.Add($"目标反制破防 {decision.EnemyExposedSeconds:0}s");
                enEffects.Add($"target Exposed {decision.EnemyExposedSeconds:0}s");
            }
            else if (decision.ApplyExposedToPartners && hasLivingPartners)
            {
                cnEffects.Add($"余部反制破防 {decision.EnemyExposedSeconds:0}s");
                enEffects.Add($"survivors Exposed {decision.EnemyExposedSeconds:0}s");
            }

            if (decision.ApplyPartyMomentum)
            {
                cnEffects.Add($"全队洞察破绽 {decision.PartyMomentumSeconds:0}s");
                enEffects.Add($"Party Tactical Opening {decision.PartyMomentumSeconds:0}s");
            }

            if (decision.ApplySpellOpening)
            {
                cnEffects.Add($"施法破口 {decision.SpellOpeningSeconds:0}s");
                enEffects.Add($"Spell Opening {decision.SpellOpeningSeconds:0}s");
            }

            string cnSuffix = string.IsNullOrWhiteSpace(detailCn) ? string.Empty : " · " + detailCn;
            string enSuffix = string.IsNullOrWhiteSpace(detailEn) ? string.Empty : " · " + detailEn;

            CombatFeedback.LogBriefing(
                $"[洞察破绽] {labelCn}（{source.CharacterName}）→ {string.Join("，", cnEffects)}{cnSuffix}。",
                $"[Counterplay Payoff] {labelEn} ({source.CharacterName}) -> {string.Join(", ", enEffects)}{enSuffix}.");

            var barkTarget = sourceAlive ? source : validActor;
            if (barkTarget == null && decision.ApplyPartyMomentum && trigger != CounterplayTriggerKind.FormationBroken)
            {
                var player = Game.Instance?.Player;
                var mc = player != null ? player.MainCharacter.Value : null;
                if (mc != null && !mc.IsDisposed && !mc.Descriptor.State.IsDead && mc.Descriptor.HPLeft > 0)
                    barkTarget = mc;
            }
            if (barkTarget != null)
            {
                if (decision.ApplySpellOpening)
                    CombatFeedback.ShowBark(barkTarget, $"【施法破口】法伤 +{CounterplayPayoffPolicy.SpellOpeningSpellDamageBonusPercent}%！", $"Spell Opening! +{CounterplayPayoffPolicy.SpellOpeningSpellDamageBonusPercent}% spell dmg!", 2.5f);
                else if (decision.ApplyEnemyExposed)
                    CombatFeedback.ShowBark(barkTarget, $"【破绽暴露】{labelCn}！", $"Exposed! {labelEn}!", 2.5f);
                else
                    CombatFeedback.ShowBark(barkTarget, $"【洞察破绽】{labelCn}！", $"Tactical Opening! {labelEn}!", 2.5f);
            }
        }
    }
}
