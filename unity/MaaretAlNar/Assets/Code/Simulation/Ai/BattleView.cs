using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Battle;

namespace MaN.Simulation.Ai
{
    /// <summary>
    /// يبني الصورة العملياتية من قائمة الوحدات — تحليل الوضع الذي يقرأه القائد.
    ///
    /// **لماذا منفصل عن <see cref="CommanderAi"/>؟** لأن بناء الصورة عملية
    /// **قياسية** (إحصاء) لا **قرارية**. فصلها يعني أن اختبار القائد يمكنه
    /// تمرير صورة مُلفَّقة (جناح مكشوف، قوة 40%) ويختبر الاستجابة بلا بناء
    /// 200 وحدة وتشغيلها 40 ثانية. هذا يقلل زمن الاختبار من دقائق إلى
    /// أجزاء من الثانية ويزيل العشوائية من نتائج الاختبار.
    /// </summary>
    public static class BattleView
    {
        /// <summary>
        /// عتبة «جناح مكشوف»: كم يجب أن يكون الفرق حتى يُعتبر الجناح بلا حماية.
        ///
        /// 0.35 يعني أن أحد الطرفين يحتاج أن يكون أقل من 35% من قوة الطرف
        /// الآخر في تلك الناحية. أقل من ذلك = فرق طبيعي في التوزيع لا ثغرة.
        /// </summary>
        public const float FlankImbalanceThreshold = 0.35f;

        /// <summary>
        /// نصف عرض التشكيل المُفترض (متر) لفصل «الجناح الشمالي» عن «الجنوبي».
        ///
        /// 1200 = ضعف عرض كتيبة (الكتيبة ~600م جبهة، اللواء ~1500م).
        /// تحته يصبح كل تشكيل مهما صغر «جناحًا»، وفوقه يصبح الجناح مفهومًا
        /// نظريًا فقط لأن الوحدتين لا تريان بعضهما.
        /// </summary>
        public const float FlankBandMeters = 1200f;

        /// <summary>
        /// يبني الصورة العملياتية.
        /// </summary>
        /// <param name="units">كل الوحدات (مُهايَأة).</param>
        /// <param name="us">جانب القائد الذي يبني الصورة.</param>
        public static OperationalPicture Build(IReadOnlyList<IAiUnitView> units, Affiliation us)
        {
            if (units == null) throw new ArgumentNullException(nameof(units));

            Affiliation them = us == Affiliation.Friendly ? Affiliation.Hostile : Affiliation.Friendly;

            // ── تجميع الأساسيات ──
            float ourStrength = 0f, theirStrength = 0f;
            float ourMorale = 0f, theirMorale = 0f;
            int ourCount = 0, theirCount = 0;
            int ourEffective = 0, theirEffective = 0;
            int ourRouted = 0;
            float ourEast = 0f, ourNorth = 0f, theirEast = 0f, theirNorth = 0f;

            for (int i = 0; i < units.Count; i++)
            {
                IAiUnitView unit = units[i];

                if (unit.Side == us)
                {
                    ourStrength += unit.Strength;
                    ourMorale += unit.Morale;
                    ourCount++;
                    ourEast += unit.EastMeters;
                    ourNorth += unit.NorthMeters;

                    if (unit.IsCombatEffective) ourEffective++;
                    if (unit.IsRouted) ourRouted++;
                }
                else if (unit.Side == them)
                {
                    theirStrength += unit.Strength;
                    theirMorale += unit.Morale;
                    theirCount++;
                    theirEast += unit.EastMeters;
                    theirNorth += unit.NorthMeters;

                    if (unit.IsCombatEffective) theirEffective++;
                }
            }

            float ourCenterEast = ourCount > 0 ? ourEast / ourCount : 0f;
            float ourCenterNorth = ourCount > 0 ? ourNorth / ourCount : 0f;
            float theirCenterEast = theirCount > 0 ? theirEast / theirCount : 0f;
            float theirCenterNorth = theirCount > 0 ? theirNorth / theirCount : 0f;

            // ── تحليل الأجنحة ──
            // نُقسم الفضاء إلى شريطين حول المركز العمودي (شمال/جنوب)، ونقارن
            // القوة في كل شريط. الجناح «مكشوف» إن كانت قوتنا فيه ضعف قوتهم
            // (أي فرصة للالتفاف)، أو إن كانت قوتهم ضعيفة (فرصة لنا).
            float midNorth = (ourCenterNorth + theirCenterNorth) * 0.5f;

            // لا نُقسِّم الأجنحة إن كان التشكيلان أقرب من عرض فرقة واحدة:
            // عندها «شمال» و«جنوب» بلا معنى عسكري — الوحدتان في نفس النقطة
            // تقريبًا، وأي «جناح مكشوف» يكون أثرًا إحصائيًا لا ثغرة حقيقية.
            bool splitMeaningful =
                MathF.Abs(ourCenterNorth - theirCenterNorth) >= FlankBandMeters * 0.5f;

            float ourNorthStrength = 0f, theirNorthStrength = 0f;
            float ourSouthStrength = 0f, theirSouthStrength = 0f;
            int ourNorthCount = 0, ourSouthCount = 0;

            for (int i = 0; i < units.Count; i++)
            {
                IAiUnitView unit = units[i];
                if (unit.IsOutOfFight) continue;

                bool north = unit.NorthMeters >= midNorth;

                if (unit.Side == us)
                {
                    if (north) { ourNorthStrength += unit.Strength; ourNorthCount++; }
                    else { ourSouthStrength += unit.Strength; ourSouthCount++; }
                }
                else if (unit.Side == them)
                {
                    if (north) theirNorthStrength += unit.Strength;
                    else theirSouthStrength += unit.Strength;
                }
            }

            // الجناح مكشوف لنا إن كانت قوتنا فيه تتجاوز 1/0.35 ≈ 2.86× قوتهم.
            // (نستخدم نسبة معاكسة لأن «الانكشاف» يعني أننا نستطيع الالتفاف).
            bool northExposed = splitMeaningful &&
                IsExploitable(ourNorthStrength, theirNorthStrength, ourNorthCount);

            bool southExposed = splitMeaningful &&
                IsExploitable(ourSouthStrength, theirSouthStrength, ourSouthCount);

            return new OperationalPicture(
                ourStrength, theirStrength,
                ourCount > 0 ? ourMorale / ourCount : 0f,
                theirCount > 0 ? theirMorale / theirCount : 0f,
                ourEffective, theirEffective,
                ourCenterEast, ourCenterNorth,
                theirCenterEast, theirCenterNorth,
                northExposed, southExposed, ourRouted);
        }

        /// <summary>
        /// هل الجناح قابل للاستغلال؟
        ///
        /// الشروط الثلاثة معًا: لدينا وحدات هناك، ولديهم قوة أقل بكثير
        /// (نسبة أقل من الحد)، ولا قوة معادية تذكر أصلًا.
        /// </summary>
        private static bool IsExploitable(float ourStrength, float theirStrength, int ourCount)
        {
            if (ourCount < 1) return false;
            if (ourStrength < 50f) return false;   // لا نُرسل وحدة واحدة للمهمة

            if (theirStrength < 1f) return true;   // لا دفاع إطلاقًا

            return ourStrength / theirStrength >= 1f / FlankImbalanceThreshold;
        }

        /// <summary>يبني الصورة لجانب معيّن من قائمة وحدات المحاكاة.</summary>
        public static OperationalPicture BuildFromBattle(
            IReadOnlyList<BattleUnit> units, Affiliation us)
        {
            var adapters = new BattleUnitAdapter[units.Count];

            for (int i = 0; i < units.Count; i++)
                adapters[i] = new BattleUnitAdapter(units[i]);

            return Build(adapters, us);
        }
    }
}
