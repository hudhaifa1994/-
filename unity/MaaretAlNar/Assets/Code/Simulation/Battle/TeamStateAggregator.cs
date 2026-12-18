using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Battle;
using MaN.Simulation.Combat;
using MaN.Simulation.Core;

namespace MaN.Simulation.Battle
{
    /// <summary>
    /// مُجمِّع حالة التشكيل (TeamStateAggregator) — P5 ‏«TeamStateAggregator (فصيل/سرية/كتيبة)».
    ///
    /// الفكرة: اللاعب لا يقرأ 30 شريط صحة؛ بل يقرأ **حالة السرية**: هل هي قادرة
    /// على الهجوم؟ هل تحتاج تدعيمًا؟ هل انهارت؟
    ///
    /// هذه الطبقة تحوّل الحالة الدقيقة (لكل فصيل) إلى قرار تكتيكي (لكل مستوى قيادة)
    /// عبر ثلاث درجات: فصيل ← سرية ← كتيبة.
    ///
    /// القاعدة الذهبية: **لا نستخدم متوسطات فقط**. المتوسط يخفي الانهيار: سرية
    /// من 3 فصائل، اثنان مدمّران وواحد بكامل قوته، لها متوسط 33% لكنها غير قادرة
    /// على القتال. لذلك نحسب أيضًا «أسوأ فصيل» و«عدد الفصائل القادرة».
    /// </summary>
    public static class TeamStateAggregator
    {
        /// <summary>حالة تجميعية لمستوى قيادة.</summary>
        public readonly struct TeamState
        {
            /// <summary>المستوى (فصيل/سرية/كتيبة).</summary>
            public readonly string EchelonName;

            /// <summary>عدد الفصائل الأصلية.</summary>
            public readonly int UnitCount;

            /// <summary>عدد الفصائل القادرة على القتال.</summary>
            public readonly int EffectiveCount;

            /// <summary>مجموع الأفراد الأحياء.</summary>
            public readonly int TotalStrength;

            /// <summary>مجموع الأفراد الأصلي.</summary>
            public readonly int InitialStrength;

            /// <summary>المعنويات المتوسطة (0..100).</summary>
            public readonly float AverageMorale;

            /// <summary>معنويات **أضعف** فصيل (لا يُخفيها المتوسط).</summary>
            public readonly float LowestMorale;

            /// <summary>التماسك المتوسط (0..1).</summary>
            public readonly float AverageCohesion;

            /// <summary>نسبة الذخيرة المتوسطة.</summary>
            public readonly float AverageAmmo;

            /// <summary>نسبة الخسائر (0..1).</summary>
            public readonly float CasualtyRatio;

            /// <summary>هل التشكيل قادر على تنفيذ مهمة هجومية؟</summary>
            public readonly bool CanAttack;

            /// <summary>هل التشكيل منهار (لا يُتوقع منه مواصلة القتال)؟</summary>
            public readonly bool IsBroken;

            public TeamState(string echelon, int unitCount, int effectiveCount,
                int totalStrength, int initialStrength,
                float averageMorale, float lowestMorale, float averageCohesion,
                float averageAmmo, bool canAttack, bool isBroken)
            {
                EchelonName = echelon;
                UnitCount = unitCount;
                EffectiveCount = effectiveCount;
                TotalStrength = totalStrength;
                InitialStrength = initialStrength;
                AverageMorale = averageMorale;
                LowestMorale = lowestMorale;
                AverageCohesion = averageCohesion;
                AverageAmmo = averageAmmo;
                CanAttack = canAttack;
                IsBroken = isBroken;
                CasualtyRatio = initialStrength > 0
                    ? SimMath.Clamp01(1f - (float)totalStrength / initialStrength)
                    : 1f;
            }

            /// <summary>نسبة الفصائل القادرة (0..1).</summary>
            public float EffectiveRatio => UnitCount > 0 ? (float)EffectiveCount / UnitCount : 0f;

            /// <summary>
            /// «قوة قتالية» مجمّعة (0..100) — مقياس واحد للعرض والترتيب.
            ///
            /// الأوزان: القوة البشرية 45%، المعنويات 30%، التماسك 15%، الذخيرة 10%.
            /// السبب: الخسائر البشرية لا تُقاس بالمعنويات — جيش كامل العدد منهار
            /// المعنويات لا يُهاجم، وجيش نصفه ميت بمعنويات عالية ما زال خطرًا.
            /// </summary>
            public float CombatPower =>
                SimMath.Clamp01(
                    0.45f * (InitialStrength > 0 ? (float)TotalStrength / InitialStrength : 0f) +
                    0.30f * (AverageMorale / 100f) +
                    0.15f * AverageCohesion +
                    0.10f * AverageAmmo) * 100f;
        }

        /// <summary>
        /// يجمع مجموعة وحدات في حالة تشكيل.
        /// </summary>
        /// <param name="units">الوحدات (يمكن تمرير مجموعة فرعية من المعركة).</param>
        /// <param name="echelonName">اسم المستوى بالعربية (فصيل/سرية/كتيبة).</param>
        public static TeamState Aggregate(IReadOnlyList<BattleUnit> units, string echelonName = "تشكيل")
        {
            if (units == null || units.Count == 0)
                return new TeamState(echelonName, 0, 0, 0, 0, 0f, 0f, 0f, 0f, false, true);

            int effective = 0;
            int strength = 0;
            int initial = 0;
            float moraleSum = 0f;
            float lowestMorale = float.MaxValue;
            float cohesionSum = 0f;
            float ammoMin = 1f;

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                CombatState combat = unit.Combat;

                if (unit.IsActive) effective++;

                strength += combat.Strength;
                initial += combat.InitialStrength;
                moraleSum += combat.Morale;
                cohesionSum += combat.Cohesion;

                if (combat.Morale < lowestMorale) lowestMorale = combat.Morale;

                // الذخيرة: نأخذ **الأدنى** لا المتوسط — فصيل واحد بلا ذخيرة يُعطّل المهمة
                if (combat.AmmoRatio < ammoMin) ammoMin = combat.AmmoRatio;
            }

            float averageMorale = moraleSum / units.Count;
            float averageCohesion = cohesionSum / units.Count;

            if (lowestMorale == float.MaxValue) lowestMorale = 0f;

            // ── القرارات التكتيكية ──
            //   الهجوم يحتاج: ≥ 60% فصائل قادرة + معنويات ≥ 45 + خسائر < 35%
            float effectiveRatio = (float)effective / units.Count;
            float casualtyRatio = initial > 0 ? 1f - (float)strength / initial : 1f;

            bool canAttack = effectiveRatio >= 0.6f
                             && averageMorale >= 45f
                             && casualtyRatio < 0.35f
                             && ammoMin > 0.2f;

            //   الانهيار: كل الفصائل غير قادرة، أو معنويات متوسطة عند العتبة
            bool isBroken = effective == 0
                            || averageMorale <= MoraleModel.BreakThreshold
                            || casualtyRatio >= 0.6f;

            return new TeamState(
                echelonName, units.Count, effective, strength, initial,
                averageMorale, lowestMorale, averageCohesion, ammoMin,
                canAttack, isBroken);
        }

        /// <summary>تجميع بالجانب (كل قوات Friendly أو Hostile في المعركة).</summary>
        public static TeamState AggregateBySide(BattleSimulation simulation, Affiliation side)
        {
            if (simulation == null) throw new ArgumentNullException(nameof(simulation));

            var filtered = new List<BattleUnit>();

            IReadOnlyList<BattleUnit> units = simulation.Units;

            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].Side == side) filtered.Add(units[i]);
            }

            string name = side switch
            {
                Affiliation.Friendly => "قوات الميدان",
                Affiliation.Hostile => "قوات العدو",
                _ => "طرف ثالث"
            };

            return Aggregate(filtered, name);
        }

        /// <summary>
        /// تقرير عربي متعدد الأسطر عن التشكيل (للـ AAR والـ HUD).
        /// </summary>
        public static string BuildReport(in TeamState state)
        {
            string verdict = state.IsBroken
                ? "منهار — يحتاج انسحابًا أو إعادة تشكيل"
                : state.CanAttack
                    ? "قادر على الهجوم"
                    : "قدرة محدودة — دعم مطلوب";

            return
                $"{state.EchelonName}: {verdict}\n" +
                $"  القوة: {state.TotalStrength}/{state.InitialStrength} " +
                $"(خسائر {state.CasualtyRatio:P0})\n" +
                $"  الفصائل القادرة: {state.EffectiveCount}/{state.UnitCount} " +
                $"({state.EffectiveRatio:P0})\n" +
                $"  المعنويات: متوسط {state.AverageMorale:F0} · أدنى {state.LowestMorale:F0}\n" +
                $"  التماسك: {state.AverageCohesion:P0} · الذخيرة (أدنى فصيل): {state.AverageAmmo:P0}\n" +
                $"  القوة القتالية المجمّعة: {state.CombatPower:F0}/100";
        }

        /// <summary>
        /// «مستوى الجاهزية» كرمز واحد للخريطة (المرحلة 8): 0 = منهار، 3 = جاهز.
        /// </summary>
        public static int ReadinessLevel(in TeamState state)
        {
            if (state.IsBroken) return 0;
            if (state.CanAttack) return 3;
            if (state.AverageMorale >= 40f) return 2;
            return 1;
        }

        /// <summary>وصف عربي لمستوى الجاهزية.</summary>
        public static string ReadinessArabic(int level) => level switch
        {
            3 => "جاهز",
            2 => "محدود",
            1 => "مضطرب",
            _ => "منهار"
        };
    }
}
