using System;
using MaN.Domain.Definitions;

namespace MaN.Simulation.Ai
{
    /// <summary>
    /// شجرة سلوك الفصيل — تجميع الأوراق الاثنتي عشرة في أولويات تكتيكية.
    ///
    /// **الفلسفة (GDD §6.3):** شجرة واحدة لكل **فصيل**، لا لكل جندي.
    /// الجنود يشتركون في الشجرة ويختلفون في Utility الفردي. لو كان لكل
    /// جندي شجرة كاملة لاحتجنا 2000 × 12 عقدة = 24,000 عقدة نشطة، وهذا
    /// يستهلك ذاكرة وقدرة حسابية بلا فائدة تكتيكية: الجندي لا يقرر
    /// «ألتف»، الفصيل يقرر.
    ///
    /// **ترتيب الأولويات (من الأعلى إلى الأدنى):**
    /// <code>
    /// 1. انسحاب    ← البقاء قبل أي شيء (معنويات 20 أو قوة 30%)
    /// 2. دعم       ← إن كنا ضعفاء في مواجهة عدو أقوى
    /// 3. تلقيم     ← إن انخفضت الذخيرة
    /// 4. اشتباك    ← إن كان العدو في المرمى
    /// 5. التفاف    ← إن كان العدو بعيدًا ويمكن الالتفاف
    /// 6. تقدّم     ← اقترب حتى تدخل المرمى
    /// 7. مراقبة    ← بلا عدو: استطلاع
    /// </code>
    ///
    /// **لماذا الانسحاب أولًا؟** لأن الشجرة في GDD يجب أن تُنتج سلوكًا
    /// عقلانيًا، ومن أعظم أسباب غباء الذكاء الاصطناعي في الألعاب أن تقاتل
    /// وحدة حتى الموت بدل الانسحاب. الانسحاب في القمة يضمن أنه لا يُحجب
    /// أبدًا بشروط أخرى.
    /// </summary>
    public static class UnitBehaviorTree
    {
        /// <summary>
        /// يبني الشجرة للوحدة.
        /// </summary>
        /// <param name="sideSign">
        /// اتجاه الالتفاف: +1 يمين، −1 يسار. يمرَّر من <see cref="CommanderAi"/>
        /// ليختلف التفاف الكتائب المتجاورة (وإلا لفّت كلها بنفس الاتجاه
        /// واصطدمت ببعضها).
        /// </param>
        public static BtNode Build(float sideSign = 1f)
        {
            return new BtSelector(
                // 1. انسحاب
                new BtSequence(
                    new BtCondition("هل يجب الانسحاب؟", ShouldRetreat),
                    UnitBehaviors.Retreat()),

                // 2. طلب دعم
                new BtSequence(
                    new BtCondition("هل يحتاج دعمًا؟", NeedsSupport),
                    new BtCooldown("support", 15f, UnitBehaviors.CallSupport())),

                // 3. إعادة تلقيم
                new BtSequence(
                    new BtCondition("هل الذخيرة منخفضة؟", NeedsReload),
                    UnitBehaviors.Reload()),

                // 4. اشتباك
                new BtSequence(
                    new BtCondition("هل الهدف في المرمى؟", UnitBehaviors.TargetInEngagementRange),
                    UnitBehaviors.FireAt()),

                // 5. التفاف
                new BtSequence(
                    new BtCondition("هل الالتفاف ممکن؟", CanFlank),
                    new BtCooldown("flank", 20f, UnitBehaviors.Flank(sideSign))),

                // 6. تقدّم
                new BtSequence(
                    new BtCondition("هل يوجد هدف؟", HasTarget),
                    UnitBehaviors.MoveTo()),

                // 7. مراقبة (الافتراضي)
                UnitBehaviors.Observe());
        }

        // ── الشروط ──

        /// <summary>هل يجب الانسحاب؟ (معنويات تحت 20 أو قوة تحت 30%)</summary>
        internal static bool ShouldRetreat(BtContext context)
        {
            IAiUnitView self = context.Self;

            if (self.IsRouted) return true;
            if (self.Morale <= UnitBehaviors.RetreatMorale) return true;

            return self.StrengthRatio > 0f &&
                   self.StrengthRatio <= UnitBehaviors.RetreatStrengthRatio;
        }

        /// <summary>
        /// هل تحتاج الوحدة دعمًا؟ (قوة تحت 55% + عدو أقوى في المرمى)
        ///
        /// الشرطان معًا مقصودان: قوة منخفضة وحدها ليست سببًا لطلب المدفعية
        /// — قد لا يكون هناك عدو أصلًا. ونطلب الدعم فقط خلال عدّاد تهدئة
        /// (15 ث) لتجنّب إغراق القائد بطلبات كل 0.5 ث.
        /// </summary>
        internal static bool NeedsSupport(BtContext context)
        {
            IAiUnitView self = context.Self;

            if (self.StrengthRatio > UnitBehaviors.SupportRequestStrengthRatio) return false;

            IAiUnitView target = UnitBehaviors.FindTarget(context);
            if (target == null) return false;

            // العدو «أقوى» إن كانت فئته أو قوته أعلى بمرتين على الأقل.
            return target.InitialStrength >= self.InitialStrength * 2;
        }

        /// <summary>هل الذخيرة تحت الحد؟</summary>
        internal static bool NeedsReload(BtContext context) =>
            context.Self.AmmoRatio <= UnitBehaviors.LowAmmoRatio;

        /// <summary>
        /// هل الالتفاف ممكن؟ (يوجد هدف، وهو خارج المرمى لكن قريب بما يسمح
        /// بالالتفاف، والوحدة ليست مدفعية أو ثابتة).
        ///
        /// المدفعية لا تلتف — مدى نيرانها غير المباشر يعني أن الموقع غير مهم
        /// بنفس القدر، والتحرك يقلل دقتها.
        /// </summary>
        internal static bool CanFlank(BtContext context)
        {
            IAiUnitView self = context.Self;

            if (self.Role is UnitRole.Artillery or UnitRole.AirDefense or UnitRole.Supply)
                return false;

            IAiUnitView target = UnitBehaviors.FindTarget(context);
            if (target == null) return false;

            float distance = self.DistanceTo(target);
            float engagement = self.EffectiveRangeMeters * UnitBehaviors.EngageRangeFraction;

            // خارج المرمى (وإلا فالاشتباك أولى) وداخل 2.5× المرمى (وإلا فبعيد جدًا).
            return distance > engagement && distance < engagement * 2.5f;
        }

        /// <summary>هل هناك هدف مكتشَف؟</summary>
        internal static bool HasTarget(BtContext context) =>
            context.Self.TargetUnitId >= 0 &&
            UnitBehaviors.FindTarget(context) != null;
    }
}
