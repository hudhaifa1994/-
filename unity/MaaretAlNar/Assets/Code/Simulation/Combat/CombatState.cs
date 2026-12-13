using System;
using MaN.Simulation.Core;

namespace MaN.Simulation.Combat
{
    /// <summary>
    /// حالة قتالية قابلة للتسلسل لوحدة (فصيل) — تُستخدم في المحاكاة والـ Replay.
    ///
    /// لماذا struct وليس class؟
    ///   1. نسخ القيمة رخيص (32B) — مناسب لـ 200-5000 وحدة.
    ///   2. لا تخصيص heap في حلقة الـ tick → لا GC spikes (المرحلة 9 قياس).
    ///   3. حتمية أسهل: لا aliasing.
    ///
    /// الحقول:
    ///   - Strength: الأفراد الأحياء.
    ///   - Suppression: 0..100 (نيران معادية تُثبّت الوحدة).
    ///   - AmmoRatio: 0..1 (ذخيرة السلاح الأساسي).
    ///   - Morale: 0..100 (إرادة القتال).
    ///   - Cohesion: 0..1 (التماسك التنظيمي — ينهار تحت النيران والقائد المفقود).
    ///   - State: التصنيف الحالي (Fighting/Routed).
    /// </summary>
    public struct CombatState : IEquatable<CombatState>
    {
        // ── معدلات تدهور التثبيت (نقطة/ثانية) ──

        /// <summary>تدهور التثبيت بعد انقطاع النيران.</summary>
        public const float SuppressionDecay = 12f;

        /// <summary>
        /// تدهور التثبيت **أثناء** النيران (أبطأ من التدهور بعد انقطاعها).
        /// النيران المستمرة تُبقي الوحدة منبطحة؛ التوقف عنها يسمح لها برفع رأسها بسرعة.
        /// </summary>
        public const float UnderFireSuppressionDecay = 4f;

        public enum UnitState : byte
        {
            /// <summary>جاهز للقتال (معنويات وتماسك فوق العتبات).</summary>
            Fighting = 0,

            /// <summary>يتراجع (معنويات منخفضة — أهدافه تتحول من الهجوم للنجاة).</summary>
            Routed = 1,

            /// <summary>دمّر (أفراد = 0).</summary>
            Destroyed = 2,

            /// <summary>لا يتحرك (انقطاع إمداد/قيادة).</summary>
            Frozen = 3
        }

        /// <summary>الأفراد الأحياء.</summary>
        public int Strength;

        /// <summary>الأفراد في بداية المعركة (لحساب نسبة الخسائر).</summary>
        public int InitialStrength;

        /// <summary>التثبيت بالنيران (0..100). يقلل الدقة والحركة.</summary>
        public float Suppression;

        /// <summary>نسبة الذخيرة (0..1).</summary>
        public float AmmoRatio;

        /// <summary>المعنويات (0..100).</summary>
        public float Morale;

        /// <summary>التماسك التنظيمي (0..1).</summary>
        public float Cohesion;

        /// <summary>التصنيف الحالي.</summary>
        public UnitState State;

        /// <summary>
        /// وقت «الوطأة» المتبقي بعد آخر طلقة (ثانية).
        /// لا يمنع التدهور — يُستخدم فقط لإبطائه في أول ثوانٍ بعد انقطاع النيران
        /// (الوحدة تبقى منبطحة قليلًا قبل أن ترفع رأسها).
        /// </summary>
        public float SuppressionDecayTimer;

        public static CombatState New(int strength, float morale, float cohesion) => new CombatState
        {
            Strength = strength,
            InitialStrength = strength,
            Suppression = 0f,
            AmmoRatio = 1f,
            Morale = SimMath.Clamp(morale, 0f, 100f),
            Cohesion = SimMath.Clamp(cohesion, 0f, 1f),
            State = strength > 0 ? UnitState.Fighting : UnitState.Destroyed
        };

        /// <summary>نسبة الخسائر (0..1).</summary>
        public float CasualtyRatio =>
            InitialStrength > 0
                ? SimMath.Clamp01(1f - (float)Strength / InitialStrength)
                : 1f;

        /// <summary>هل الوحدة قادرة على القتال؟</summary>
        public bool IsCombatEffective => State == UnitState.Fighting && Strength > 0;

        /// <summary>هل خرجت من القتال (تراجع/تدمير)؟</summary>
        public bool IsOutOfFight => State is UnitState.Routed or UnitState.Destroyed;

        /// <summary>معامل الدقة الناتج عن التثبيت (1 = لا تثبيت، 0.3 = مثبت تمامًا).</summary>
        public float SuppressionAccuracyFactor =>
            SimMath.Lerp(1f, 0.3f, SimMath.Clamp01(Suppression / 100f));

        /// <summary>معامل سرعة الحركة الناتج عن التثبيت.</summary>
        public float SuppressionMovementFactor =>
            SimMath.Lerp(1f, 0.35f, SimMath.Clamp01(Suppression / 100f));

        /// <summary>
        /// تطبيق إصابات: يقلل الأفراد، ويُحدّث التصنيف عند الصفر.
        /// </summary>
        public int ApplyCasualties(float casualties)
        {
            if (casualties <= 0f) return 0;

            int loss = Math.Min(Strength, (int)Math.Ceiling(casualties));
            Strength -= loss;

            if (Strength <= 0)
            {
                Strength = 0;
                State = UnitState.Destroyed;
            }

            return loss;
        }

        /// <summary>يضيف تثبيتًا (سقف 100).</summary>
        public void AddSuppression(float amount)
        {
            if (amount <= 0f) return;
            Suppression = SimMath.Clamp(Suppression + amount, 0f, 100f);
            SuppressionDecayTimer = 3f; // يبقى الوطأة 3 ثوانٍ بعد آخر طلقة
        }

        /// <summary>
        /// تدهور زمني (كل tick): يفكّ التثبيت، ويستعيد التماسك تدريجيًا.
        /// </summary>
        /// <param name="deltaTime">زمن الـ tick (ثانية).</param>
        /// <param name="underFire">هل الوحدة تحت نيران الآن؟ (يمنع الاستعادة).</param>
        public void Decay(float deltaTime, bool underFire)
        {
            if (deltaTime <= 0f) return;

            // التدهور **يعمل دائمًا** — حتى تحت النيران، لكن بسرعة أقل.
            //
            // لماذا غير محجوب بمؤقّت؟ لأن الحجب الكامل جعل كل نيران جماعية تُشبِع التثبيت
            // إلى 100 خلال ثانية. الآن: نيران فصيل واحد (7.2 نقطة/ث عند 300م) لا تتغلب
            // على التدهور (12/ث)، أي **التثبيت يحتاج نيران مركّزة** — وهو السلوك المطلوب.
            float decayRate = underFire ? UnderFireSuppressionDecay : SuppressionDecay;

            if (SuppressionDecayTimer > 0f)
                SuppressionDecayTimer -= deltaTime;

            Suppression = Math.Max(0f, Suppression - decayRate * deltaTime);

            if (!underFire)
                Cohesion = SimMath.Clamp01(Cohesion + 0.03f * deltaTime);
        }

        /// <summary>
        /// يقيّم تصنيف الوحدة بعد أي تغيير (خسائر، معنويات).
        ///
        /// القاعدة: الانهيار عند معنويات ≤ 20 **أو** خسائر ≥ 40% — مطابقة لمعيار P5-AC-3.
        /// </summary>
        public UnitState EvaluateState(float moraleBreakThreshold = 20f,
            float casualtyBreakThreshold = 0.40f)
        {
            if (Strength <= 0) return State = UnitState.Destroyed;

            if (Morale <= moraleBreakThreshold || CasualtyRatio >= casualtyBreakThreshold)
                return State = UnitState.Routed;

            return State = UnitState.Fighting;
        }

        /// <summary>مقارنة الحالات القتالية بتفاوت 1e-3 في الأعداد الكسرية.</summary>
        public bool Equals(CombatState other) =>
            Strength == other.Strength &&
            InitialStrength == other.InitialStrength &&
            Math.Abs(Suppression - other.Suppression) < 1e-3f &&
            Math.Abs(AmmoRatio - other.AmmoRatio) < 1e-3f &&
            Math.Abs(Morale - other.Morale) < 1e-3f &&
            Math.Abs(Cohesion - other.Cohesion) < 1e-3f &&
            State == other.State;

        public override bool Equals(object obj) => obj is CombatState other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(Strength, InitialStrength, Morale, Cohesion, (byte)State);

        public override string ToString() =>
            $"{Strength}/{InitialStrength} · معنويات {Morale:F0} · تثبيت {Suppression:F0} · {State}";
    }
}
