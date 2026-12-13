using System.Collections.Generic;
using MaN.Domain.Definitions;
using UnityEngine;

namespace MaN.Gameplay.Formations
{
    /// <summary>
    /// مخطّط التشكيلات: يقرّر مكان كل مجموعة داخل التشكيل الأم (السرية).
    ///
    /// نموذج العمل:
    ///   - السرية (أو الكتيبة) لها **مركز تشكيل** واتجاه — يتحركان مع أمر الحركة.
    ///   - كل فصيل تحت السرية له «فتحة» (slot) محسوبة بـ <see cref="FormationOffsets"/>.
    ///   - الفصيل يتحرك نحو فتحته، لا نحو الهدف النهائي مباشرة — هذا ما يجعل التشكيل
    ///     محفوظًا أثناء الحركة (سلوك RTS الصحيح).
    ///
    /// هذا الملف بلا MonoBehaviour: يشتغل في EditMode ويختبر بلا مشهد.
    /// </summary>
    public sealed class FormationPlanner
    {
        /// <summary>تباعد الفصائل في التشكيل (متر) — يحوي عرض الفصيل + هامش أمان.</summary>
        public float SpacingMeters { get; set; } = 60f;

        /// <summary>عرض الممر المتاح (0 = بلا حد). يستخدم لتقليص التباعد.</summary>
        public float CorridorWidthMeters { get; set; }

        /// <summary>
        /// يعيد ترتيب الفتحات لكل المجموعات تحت قائد واحد.
        /// </summary>
        /// <param name="commander">المجموعة القائدة (سرية/كتيبة) — لا تُوضع في التشكيل (تقود فقط).</param>
        /// <param name="members">المجموعات التابعة (فصائل).</param>
        /// <param name="center">مركز التشكيل المطلوب.</param>
        /// <param name="headingDegrees">اتجاه التشكيل.</param>
        /// <param name="formation">نوع التشكيل.</param>
        public void AssignSlots(
            CombatGroup commander,
            IReadOnlyList<CombatGroup> members,
            Vector3 center,
            float headingDegrees,
            FormationType formation)
        {
            if (members == null || members.Count == 0) return;

            var positions = FormationOffsets.BuildWorldPositions(
                formation,
                members.Count,
                center,
                headingDegrees,
                SpacingMeters,
                CorridorWidthMeters);

            for (int i = 0; i < members.Count && i < positions.Count; i++)
            {
                var member = members[i];
                member.FormationSlot = positions[i];
                member.OrderDestination = center;
                member.InParentFormation = true;
            }

            // القائد يقف في مركز التشكيل خلفه قليلًا
            if (commander != null)
            {
                commander.FormationSlot = center;
                commander.OrderDestination = center;
                commander.InParentFormation = false;
            }
        }

        /// <summary>
        /// يوزّع الكتيبة على سراياها: كل سرية تأخذ موقعًا داخل
        /// تشكيل الكتيبة، ثم كل سرية توزّع فصائلها داخليًا (تجنّب التزاحم).
        /// </summary>
        public void AssignNestedSlots(
            CombatGroup battalion,
            Vector3 center,
            float headingDegrees,
            FormationType formation,
            float companySpacingMeters)
        {
            if (battalion == null || battalion.Children.Count == 0) return;

            float previousHint = CorridorWidthMeters;
            CorridorWidthMeters = 0f; // المستوى الأعلى لا يتقلّص تلقائيًا

            var companyPositions = FormationOffsets.BuildWorldPositions(
                formation,
                battalion.Children.Count,
                center,
                headingDegrees,
                companySpacingMeters);

            for (int i = 0; i < battalion.Children.Count && i < companyPositions.Count; i++)
            {
                var company = battalion.Children[i];
                company.FormationSlot = companyPositions[i];

                AssignSlots(company, company.Children, companyPositions[i], headingDegrees, formation);
            }

            battalion.FormationSlot = center;
            battalion.OrderDestination = center;
            CorridorWidthMeters = previousHint;
        }

        /// <summary>
        /// يختار تباعدًا آمنًا حسب نوع الحركة: المدرعات تحتاج مساحة أكبر.
        /// </summary>
        /// <remarks>fallback = الحد الأدنى للتباعد (لا النقطة الابتدائية).</remarks>
        public static float SpacingFor(IReadOnlyList<CombatGroup> groups, float fallback = 60f)
        {
            if (groups == null || groups.Count == 0) return fallback;

            float max = fallback;
            foreach (var group in groups)
            {
                float needed = group.Movement switch
                {
                    MovementType.Tracked => 90f,
                    MovementType.Wheeled => 75f,
                    MovementType.Foot => 50f,
                    MovementType.Air => 120f,
                    _ => fallback
                };

                if (needed > max) max = needed;
            }

            return max;
        }
    }
}
