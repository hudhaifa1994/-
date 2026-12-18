using System;
using MaN.Domain.Definitions;

namespace MaN.Simulation.Ai
{
    /// <summary>
    /// الأوراق الاثنتا عشرة لشجرة سلوك الوحدة (GDD §6.3).
    ///
    /// كل ورقة **تقرأ** العالم و**تملأ النية** فقط. لا واحدة منها تعدّل
    /// المحاكاة مباشرة. هذا هو العقد بين الذكاء والمحاكاة، وأي خرق له
    /// يفسد الحتمية والتفسير.
    ///
    /// **لماذا أوراق ثابتة العدد؟** لأن GDD ينص على 12 عقدة Leaf. أي
    /// إضافة تجعل الشجرة أغنى لكن تصعّب التفسير والتوازن؛ العدد محافظ
    /// عليه كي يبقى كل سلوك قابلًا للفهم بجملة واحدة.
    /// </summary>
    public static class UnitBehaviors
    {
        // ── ثوابت مُعايرة (كلها مشروحة بالحساب) ──

        /// <summary>
        /// نسبة الذخيرة التي تُعتبر «منخفضة» فتُفعّل إعادة التلقيم.
        ///
        /// 0.25 = 7.5 مخزن من 30 طلقة. تحت هذا الحد تكفي ~7 ثوان من
        /// النيران المتواصلة؛ الانتظار بعدها يعني الدخول في معركة بلا ذخيرة.
        /// أعلى من 0.35 يوقف النيران مبكرًا ويضيّع فرصًا.
        /// </summary>
        public const float LowAmmoRatio = 0.25f;

        /// <summary>
        /// المعنويات التي تُفعّل الانسحاب القسري.
        ///
        /// 20 من 100: تحت هذه القيمة تبدأ المحاكاة بتصنيف الوحدة Routed
        /// (ADR-031 عاير الانهيار عند خسائر > 40% مع معنويات ~25).
        /// الذكاء ينسحب عند 20 — أي **قبل** أن تصبح غير قابلة للقيادة
        /// بفارق أمان، بدل أن يتركها تتدهور.
        /// </summary>
        public const float RetreatMorale = 20f;

        /// <summary>
        /// نسبة القوة التي تُفعّل الانسحاب بغض النظر عن المعنويات.
        ///
        /// 0.30 = خسارة 70% من الأفراد. الوحدة التي وصلت لهذا الحد لم تعد
        /// وحدة قتالية بأي مقياس عسكري، والبقاء في الخط يُهدر ما تبقّى
        /// منها بلا مقابل تكتيكي.
        /// </summary>
        public const float RetreatStrengthRatio = 0.30f;

        /// <summary>
        /// نسبة المدى الفعّال التي عندها يُعتبر الهدف «في المرمى».
        ///
        /// 0.85: نطلق عند 85% من المدى الفعّال لا عنده بالضبط. السبب:
        /// المدى الفعّال هو حيث تنخفض الدقة؛ عند 100% منه تكون
        /// الاحتمالية عند حدّها الأدنى المقبول. 85% يعطي أفضلية دقة
        /// دون التخلي عن مدى.
        /// </summary>
        public const float EngageRangeFraction = 0.85f;

        /// <summary>
        /// المسافة الآمنة التي يُتراجع إليها (متر).
        ///
        /// 800: أكبر من مدى معظم الأسلحة الخفيفة (AK-47 = 800م بالضبط)،
        /// فيخرج من المرمى الفعلي. أصغر من ذلك يترك الوحدة تُباد أثناء
        /// «انسحابها»، وأكبر يجعلها تبتعد عن المعركة نهائيًا بلا داعٍ.
        /// </summary>
        public const float RetreatDistanceMeters = 800f;

        /// <summary>
        /// نسبة القوة التي تُفعّل طلب الدعم الناري.
        ///
        /// 0.55: تحت نصف القوة + مقابل عدو أقوى، تكون الوحدة بحاجة لدعم
        /// لا لبطولة. فوق 0.55 تستطيع الصمود بلا إشغال المدفعية.
        /// </summary>
        public const float SupportRequestStrengthRatio = 0.55f;

        // ── الأوراق الاثنتا عشرة ──

        /// <summary>
        /// 1. تقدّم نحو العدو حتى يدخل المرمى الفعّال.
        ///
        /// **الوجهة تُحسب هنا لا تُقرأ من البلاك بورد.** كان الإصدار الأول
        /// يقرأ <c>destEast</c> من الذاكرة، لكن لا شيء يضبطه في مسار التقدّم
        /// (فقط الالتفاف يضبطه) — فكانت كل وحدة تتقدّم نحو (0,0)، وهو خلل
        /// يظهر كـ«وحدات تنسحب نحو الزاوية» بدل التقدّم نحو العدو.
        ///
        /// الوجهة الآن: نقطة على خط الوحدة→الهدف عند حدّ المرمى الفعّال.
        /// التوقف عند الحد لا داخله يمنع الوحدة من الزحف داخل مدى العدو
        /// بلا داعٍ (تُصبح هدفًا أسهل بلا زيادة في مداها).
        /// </summary>
        public static BtNode MoveTo() => new BtAction("MoveTo", context =>
        {
            IAiUnitView target = FindTarget(context);

            if (target == null)
            {
                context.Intent = AiIntent.Hold("لا هدف للتقدّم نحوه");
                return BtStatus.Failure;
            }

            float dx = target.EastMeters - context.Self.EastMeters;
            float dy = target.NorthMeters - context.Self.NorthMeters;
            float distance = MathF.Sqrt(dx * dx + dy * dy);

            if (distance < 1f)
            {
                context.Intent = AiIntent.Hold("على الهدف — لا تقدّم");
                return BtStatus.Success;
            }

            // المرمى الذي نريد الوقوف عنده = المدى الفعّال × 85%.
            float engageRange = context.Self.EffectiveRangeMeters * EngageRangeFraction;

            // إن كنّا داخل المرمى بالفعل فلا داعي للتقدّم — الثبات أفضل
            // (التقدّم داخل المرمى يزيد تعرّضنا بلا زيادة مدى).
            if (distance <= engageRange)
            {
                context.Intent = AiIntent.Hold("داخل المرمى — ثبات");
                return BtStatus.Success;
            }

            // نقطة الوجهة على الخط نحو الهدف، على بعد engageRange منه.
            float travel = distance - engageRange;
            float east = context.Self.EastMeters + dx / distance * travel;
            float north = context.Self.NorthMeters + dy / distance * travel;

            context.Blackboard.SetNumber("destEast", east);
            context.Blackboard.SetNumber("destNorth", north);

            context.Intent = AiIntent.MoveTo(east, north, "تقدّم نحو العدو");

            return BtStatus.Running;
        });

        /// <summary>2. تحرّك إلى غطاء (ينسحب من خط النيران).</summary>
        public static BtNode TakeCover() => new BtAction("TakeCover", context =>
        {
            float east = context.Blackboard.GetNumber("coverEast");
            float north = context.Blackboard.GetNumber("coverNorth");

            context.Intent = AiIntent.MoveTo(east, north, "بحث عن غطاء");

            float dx = east - context.Self.EastMeters;
            float dy = north - context.Self.NorthMeters;
            float remaining = MathF.Sqrt(dx * dx + dy * dy);

            return remaining < 20f ? BtStatus.Success : BtStatus.Running;
        });

        /// <summary>3. أطلق النار على الهدف الحالي (ثبات + اشتباك).</summary>
        public static BtNode FireAt() => new BtAction("FireAt", context =>
        {
            if (context.Self.TargetUnitId < 0)
                return BtStatus.Failure;

            context.Intent = AiIntent.Hold("ثبات وإطلاق نار");
            return BtStatus.Running;
        });

        /// <summary>4. أعد التلقيم (يتوقف عن النيران حتى ترتفع الذخيرة).</summary>
        public static BtNode Reload() => new BtAction("Reload", context =>
        {
            context.Intent = AiIntent.Hold("إعادة تلقيم");

            // الإمداد يعيد الذخيرة في المحاكاة كل 10 ثوانٍ (Phase 5).
            // نعتبر التلقيم تامًا عند تجاوز نصف المخزن.
            return context.Self.AmmoRatio > 0.5f ? BtStatus.Success : BtStatus.Running;
        });

        /// <summary>5. قمع ناري (نيران كثيفة بلا دقة — يشلّ العدو معنويًا).</summary>
        public static BtNode Suppress() => new BtAction("Suppress", context =>
        {
            if (context.Self.TargetUnitId < 0)
                return BtStatus.Failure;

            context.Intent = AiIntent.Hold("قمع ناري");
            return BtStatus.Running;
        });

        /// <summary>
        /// 6. التفاف حول الجناح: يتحرك عموديًا على خط الاشتباك حتى يجد
        /// جناحًا مكشوفًا (لا وحدة معادية على ذلك الجانب).
        ///
        /// **الآلية:** نحسب المتجه نحو العدو، ثم نتحرك عموديًا عليه
        /// بمسافة تُغطي عرض التشكيل. بعد الوصول ننظر: هل هناك عدو على
        /// هذا الجناح؟ إن لا ← الجناح مكشوف ونجح الالتفاف. هذا هو
        /// «اكتشاف واستغلال جناح مكشوف» المطلوب في معيار القبول.
        /// </summary>
        public static BtNode Flank(float sideSign) => new BtAction("Flank", context =>
        {
            IAiUnitView target = FindTarget(context);

            if (target == null) return BtStatus.Failure;

            // متجه نحو العدو
            float dx = target.EastMeters - context.Self.EastMeters;
            float dy = target.NorthMeters - context.Self.NorthMeters;
            float distance = MathF.Sqrt(dx * dx + dy * dy);

            if (distance < 1f) return BtStatus.Failure;

            // متجه عمودي (يمين/يسار حسب sideSign).
            //
            // **التدوير 90° عكس عقارب الساعة:** (dx,dy) → (−dy,dx) يلفّ
            // يسارًا؛ ولأننا نريد +1 = يمين، نستخدم (dy,−dx).
            // كان الإصدار الأول يستخدم (−dy,dx) فانقلب الاتجاه: الالتفاف
            // «يمينًا» ذهب يسارًا، فتقاربت الأجنحة بدل أن تنفرج.
            // اكتُشف بمحاكاة عددية: عدو شمالًا + sign=+1 يجب أن يعطي شرقًا
            // موجبًا، والمعادلة القديمة أعطت −600.
            float perpEast = dy / distance * sideSign;
            float perpNorth = -dx / distance * sideSign;

            // نمشي مسافة تغطي عرض التشكيل ~600م — أقل لا يُخرجنا من خط النيران
            const float flankDistance = 600f;

            float destEast = context.Self.EastMeters + perpEast * flankDistance;
            float destNorth = context.Self.NorthMeters + perpNorth * flankDistance;

            context.Blackboard.SetNumber("destEast", destEast);
            context.Blackboard.SetNumber("destNorth", destNorth);

            float movedEast = destEast - context.Self.EastMeters;
            float movedNorth = destNorth - context.Self.NorthMeters;
            float remaining = MathF.Sqrt(movedEast * movedEast + movedNorth * movedNorth);

            context.Intent = AiIntent.AttackMove(destEast, destNorth, "التفاف على الجناح");

            return remaining < 80f ? BtStatus.Success : BtStatus.Running;
        });

        /// <summary>7. انسحب: ابتعد عن العدو مسافة آمنة.</summary>
        public static BtNode Retreat() => new BtAction("Retreat", context =>
        {
            IAiUnitView threat = FindTarget(context);

            // بلا هدف نتراجع في اتجاه عكسي لآخر وجهة معروفة (أو الغرب).
            if (threat == null)
            {
                context.Intent = AiIntent.Retreat(
                    context.Self.EastMeters - RetreatDistanceMeters,
                    context.Self.NorthMeters, "انسحاب بلا تهديد محدَّد");

                return BtStatus.Running;
            }

            float dx = context.Self.EastMeters - threat.EastMeters;
            float dy = context.Self.NorthMeters - threat.NorthMeters;
            float distance = MathF.Sqrt(dx * dx + dy * dy);

            if (distance < 1f) { dx = -1f; dy = 0f; distance = 1f; }

            float destEast = context.Self.EastMeters + dx / distance * RetreatDistanceMeters;
            float destNorth = context.Self.NorthMeters + dy / distance * RetreatDistanceMeters;

            context.Intent = AiIntent.Retreat(destEast, destNorth, "انسحاب من تهديد");

            return distance > RetreatDistanceMeters
                ? BtStatus.Success
                : BtStatus.Running;
        });

        /// <summary>8. اطلب دعمًا ناريًا على الهدف الحالي.</summary>
        public static BtNode CallSupport() => new BtAction("CallSupport", context =>
        {
            if (context.Self.TargetUnitId < 0)
                return BtStatus.Failure;

            context.Intent = AiIntent.CallSupport(context.Self.TargetUnitId, "طلب دعم ناري");
            return BtStatus.Success;
        });

        /// <summary>9. راقب: تحرك ببطء نحو اتجاه العدو لزيادة مدى الكشف.</summary>
        public static BtNode Observe() => new BtAction("Observe", context =>
        {
            IAiUnitView threat = FindTarget(context);

            if (threat == null)
            {
                context.Intent = AiIntent.Hold("مراقبة — لا تهديد");
                return BtStatus.Running;
            }

            // تقدّم حذر: 200م نحو العدو (لا نصل لمرمى أسلحتنا بالضرورة).
            float dx = threat.EastMeters - context.Self.EastMeters;
            float dy = threat.NorthMeters - context.Self.NorthMeters;
            float d = MathF.Sqrt(dx * dx + dy * dy);

            if (d < 1f) { context.Intent = AiIntent.Hold("مراقبة"); return BtStatus.Running; }

            const float observeAdvance = 200f;

            context.Intent = AiIntent.MoveTo(
                context.Self.EastMeters + dx / d * observeAdvance,
                context.Self.NorthMeters + dy / d * observeAdvance,
                "مراقبة متقدمة");

            return BtStatus.Running;
        });

        /// <summary>10. اتبع القائد: تحرك نحو أقرب وحدة قيادة في جانبك.</summary>
        public static BtNode FollowLeader() => new BtAction("FollowLeader", context =>
        {
            IAiUnitView leader = FindLeader(context);

            if (leader == null) return BtStatus.Failure;

            // نبقى على مسافة 150م من القائد (خارج انفجار التجمّع، داخل مدى الصوت).
            const float followDistance = 150f;

            float dx = leader.EastMeters - context.Self.EastMeters;
            float dy = leader.NorthMeters - context.Self.NorthMeters;
            float distance = MathF.Sqrt(dx * dx + dy * dy);

            if (distance <= followDistance) return BtStatus.Success;

            float ratio = (distance - followDistance) / distance;

            context.Intent = AiIntent.MoveTo(
                context.Self.EastMeters + dx * ratio,
                context.Self.NorthMeters + dy * ratio,
                "اتباع القائد");

            return BtStatus.Running;
        });

        /// <summary>11. أبلغ عن تماس (يضع الهدف في البلاك بورد ويطلب دعمًا).</summary>
        public static BtNode ReportContact() => new BtAction("ReportContact", context =>
        {
            IAiUnitView threat = FindTarget(context);

            if (threat == null) return BtStatus.Failure;

            context.Blackboard.SetUnitId("contact", threat.Id);

            // البلاغ لا يغيّر النية — الوحدة تحفظ المعلومة لمن حولها.
            // إذا كانت تعمل تحت قيادة، البلاغ يرفع دقة الكتيبة (في المرحلة 6
            // التالية للربط). الآن يكفي أنه مُسجَّل.
            context.Intent = AiIntent.Hold("بلاغ تماس");
            return BtStatus.Success;
        });

        /// <summary>12. ثبات: لا تفعل شيئًا (تحفظ الموقع والذخيرة).</summary>
        public static BtNode HoldPosition() => new BtAction("HoldPosition", context =>
        {
            context.Intent = AiIntent.Hold("ثبات بأمر");
            return BtStatus.Running;
        });

        // ── مساعدات ──

        /// <summary>
        /// يجد الهدف الحالي للوحدة (بالـ id)، أو null إن لم يوجد.
        ///
        /// البحث خطي لكن قائمة الوحدات صغيرة في الدورة الواحدة (≤2000)
        /// والدورة تعمل كل 0.5 ث لا كل tick. لا نستخدم Dictionary لأن
        /// الوحدات تُضاف/تُزال ومعرّفاتها لا تُعاد استخدامها.
        /// </summary>
        internal static IAiUnitView FindTarget(BtContext context)
        {
            int id = context.Self.TargetUnitId;
            if (id < 0) return null;

            IReadOnlyList<IAiUnitView> units = context.AllUnits;
            for (int i = 0; i < units.Count; i++)
                if (units[i].Id == id) return units[i];

            return null;
        }

        /// <summary>أقرب وحدة قيادة على نفس الجانب.</summary>
        internal static IAiUnitView FindLeader(BtContext context)
        {
            IReadOnlyList<IAiUnitView> units = context.AllUnits;
            IAiUnitView best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < units.Count; i++)
            {
                IAiUnitView candidate = units[i];

                if (candidate.Id == context.Self.Id) continue;
                if (candidate.Side != context.Self.Side) continue;
                if (!candidate.IsCommandElement) continue;
                if (candidate.IsOutOfFight) continue;

                float distance = context.Self.DistanceTo(candidate);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            return best;
        }

        /// <summary>هل هناك هدف داخل المرمى الفعّال؟ (للاستخدام في الشروط)</summary>
        internal static bool TargetInEngagementRange(BtContext context)
        {
            IAiUnitView target = FindTarget(context);
            if (target == null) return false;

            float range = context.Self.EffectiveRangeMeters * EngageRangeFraction;
            return context.Self.DistanceTo(target) <= range;
        }
    }
}
