using MaN.Simulation.Core;

namespace MaN.Simulation.Combat
{
    /// <summary>
    /// نموذج المعنويات والتماسك (GDD §6.4، P5-AC-3).
    ///
    /// الفكرة العسكرية: المعنويات ليست «صحة ثانية». تنهار تحت:
    ///   1. **الخسائر** (كل 10% خسائر ≈ −6 معنويات، متسارعة عند القرب من 40%).
    ///   2. **التثبيت** بالنيران (نيران كثيفة بلا إصابات تهزّ الوحدة).
    ///   3. **فقدان القائد/الاتصال** (انقطاع Comms).
    ///   4. **الليل/الطقس السيئ** (يزيد الانهيار).
    /// وتُستعاد بـ: انخفاض النيران، القرب من قائد، تدريب أعلى.
    ///
    /// القرار المهم: النموذج **بلا عشوائية داخلية** — التقلب يأتي من مُولّد حتمي يمرره
    /// المستدعي. هذا يجعل المعادلات قابلة للاختبار وحساسة للتشغيل المتكرر.
    /// </summary>
    public static class MoraleModel
    {
        /// <summary>سقف/أرضية المعنويات.</summary>
        public const float MinMorale = 0f;
        public const float MaxMorale = 100f;

        /// <summary>معدّل التعافي الأساسي (معنويات/ثانية) بلا نيران.</summary>
        public const float RecoveryRate = 0.9f;

        /// <summary>عتبة الانهيار (معيار P5-AC-3).</summary>
        public const float BreakThreshold = 20f;

        /// <summary>عتبة الخسائر المُوجبة للانسحاب (40%).</summary>
        public const float CasualtyBreakThreshold = 0.40f;

        // ── معاملات المعايرة (تقديرية — ADR-017) ──
        // كلها «معنويات/ثانية» مضروبة في عامل الحالة.

        /// <summary>أثر الخسائر: عند 30% ≈ 0.36/ث، عند 40% ≈ 0.64/ث.</summary>
        public const float CasualtyMoraleCoefficient = 4.0f;

        /// <summary>
        /// أثر التثبيت: عند 60 تثبيت ≈ 0.27/ث فقط.
        ///
        /// **المعايرة الحرجة (P5-AC-3):** يجب أن تصمد المعنويات تحت نيران كاملة
        /// حتى تصل الخسائر إلى 40% — وإلا صار «الانهيار بالتثبيت» يسبق «الانهيار
        /// بالخسائر»، فتكسر الوحدة عند 15% خسائر فقط وهو ما يخالف المعيار.
        /// الحساب: 60 نقطة معنوية ÷ 0.27 ≈ 222 ثانية، بينما الوصول لـ 40% خسائر
        /// يستغرق ~174 ثانية عند معدل 0.23%/ث. أي أن قاعدة الخسائر تفوز دائمًا.
        /// </summary>
        public const float SuppressionMoraleCoefficient = 0.45f;

        /// <summary>أثر فقدان القائد: هبوط بطيء لا انهيار.</summary>
        public const float LeaderlessMoraleCoefficient = 0.55f;

        /// <summary>
        /// تغيّر المعنويات خلال tick نتيجة الخسائر والتثبيت والقيادة.
        /// </summary>
        /// <param name="state">حالة الوحدة (تُقرأ قيمها).</param>
        /// <param name="deltaTime">زمن tick.</param>
        /// <param name="underFire">هل تحت نيران؟</param>
        /// <param name="hasCommander">هل القائد متصل؟</param>
        /// <param name="trainingFactor">معامل التدريب (1 = منظم، 1.15 = نخبة).</param>
        /// <param name="environmentDrift">انحراف البيئة في الساعة (سالب = ينخفض).</param>
        /// <returns>المعنويات الجديدة.</returns>
        public static float Update(
            in CombatState state,
            float deltaTime,
            bool underFire,
            bool hasCommander,
            float trainingFactor,
            float environmentDrift)
        {
            if (deltaTime <= 0f) return state.Morale;
            if (state.State == CombatState.UnitState.Destroyed) return 0f;

            float morale = state.Morale;

            // ── 1. الخسائر: تدهور متسارع (تربيعي) ──
            //    المعايرة: 30% خسائر + نيران كثيفة تُنهي الوحدة في ~60 ثانية.
            //    هذا مقصود: «معركة تنتهي في دقيقة من الاشتباك العنيف» سلوك واقعي.
            float casualtyRatio = state.CasualtyRatio;
            if (casualtyRatio > 0f)
            {
                float pressure = casualtyRatio * casualtyRatio * CasualtyMoraleCoefficient;
                morale -= pressure * deltaTime;
            }

            // ── 2. التثبيت بالنيران ──
            if (state.Suppression > 0f)
            {
                float suppressionPressure = (state.Suppression / 100f) * SuppressionMoraleCoefficient;
                morale -= suppressionPressure * deltaTime;
            }

            // ── 3. القيادة ──
            if (!hasCommander)
                morale -= LeaderlessMoraleCoefficient * deltaTime;

            // ── 4. البيئة (ليل/عاصفة يزيد الانهيار) ──
            morale += environmentDrift * deltaTime;

            // ── 5. التعافي ──
            if (!underFire && state.Suppression < 20f)
            {
                float recovery = RecoveryRate * trainingFactor * (hasCommander ? 1.25f : 0.8f);
                morale += recovery * deltaTime;
            }

            return SimMath.Clamp(morale, MinMorale, MaxMorale);
        }

        /// <summary>
        /// يطبّق تغيّر الحالة الكاملة (معنويات + تماسك + تصنيف) على الوحدة.
        /// دالة واحدة تُستدعى من نظام المعنويات — لا نسخ منطق في أماكن متعددة.
        /// </summary>
        public static void Apply(
            ref CombatState state,
            float deltaTime,
            bool underFire,
            bool hasCommander,
            float trainingFactor,
            float environmentDrift,
            float cohesionTarget = 0.85f)
        {
            state.Morale = Update(state, deltaTime, underFire, hasCommander,
                trainingFactor, environmentDrift);

            // التماسك يتحرك نحو الهدف (أبطأ من المعنويات)
            float cohesionRate = 0.12f * deltaTime;
            state.Cohesion = SimMath.Clamp01(
                state.Cohesion + (cohesionTarget - state.Cohesion) * cohesionRate);

            // النيران تُنقص التماسك مباشرة
            if (underFire)
                state.Cohesion = SimMath.Clamp01(state.Cohesion - 0.02f * deltaTime);

            state.EvaluateState(BreakThreshold, CasualtyBreakThreshold);
        }

        /// <summary>
        /// تأثير المعنويات على الدقة (وحدة مكسورة تُطلق سيئًا).
        /// </summary>
        public static float AccuracyFactor(in CombatState state)
        {
            // 0.4 عند الانهيار، 1.0 عند معنويات 70+
            return SimMath.Lerp(0.4f, 1f, SimMath.Clamp01(state.Morale / 70f));
        }

        /// <summary>
        /// تأثير المعنويات على سرعة الحركة (التراجع أسرع، الهجوم البطيء متردد).
        /// </summary>
        public static float MovementFactor(in CombatState state)
        {
            if (state.State == CombatState.UnitState.Routed) return 1.35f; // هرب أسرع
            return SimMath.Lerp(0.75f, 1f, SimMath.Clamp01(state.Morale / 80f));
        }

        /// <summary>وصف عربي للحالة (للواجهة والتقارير).</summary>
        public static string Describe(in CombatState state)
        {
            string mood = state.Morale switch
            {
                >= 80f => "معنويات عالية",
                >= 60f => "متماسكة",
                >= 40f => "متزعزعة",
                >= BreakThreshold => "مضطربة",
                _ => "منهارة"
            };

            return state.State switch
            {
                CombatState.UnitState.Destroyed => "مدمّرة",
                CombatState.UnitState.Routed => $"منسحبة — {mood}",
                CombatState.UnitState.Frozen => $"متجمدة — {mood}",
                _ => mood
            };
        }
    }
}
