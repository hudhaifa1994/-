using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// يبني <see cref="AdvisorRequest"/> من وحدات المعركة الحقيقية.
    ///
    /// **المصدر الوحيد المسموح:** واجهة <see cref="IAiUnitView"/> — نفس
    /// الواجهة التي يقرأ منها القائد الآلي والمحاكاة. لا نخترع قيمة ولا
    /// نقرأ حقلًا داخليًا. ما لا تكشفه الواجهة لا يُرسَل.
    ///
    /// **قاعدة عدم الغش (GDD §6.5):** المستشار يرى:
    ///   • وحداتنا كاملة (نحن نعرف جيشنا).
    ///   • العدو **فقط** إذا رصدته وحدة صديقة ولها خط رؤية
    ///     (<see cref="IAiUnitView.TargetUnitId"/> و
    ///     <see cref="IAiUnitView.HasLineOfSightToTarget"/>).
    ///
    /// لا نمرّر قوة العدو الحقيقية أبدًا. حتى المرصود منها يمرّ بثقة =
    /// <see cref="IAiUnitView.TargetConfidence"/> لا 1.0. هذا يعني أن
    /// المستشار قد يُخطئ في تقدير العدو — **وهذا هو الصواب**: مستشار
    /// يعرف بالضبط ما لا يعرفه اللاعب يصنع قرارًا فوق طاقة اللاعب.
    /// </summary>
    public static class AdvisorSnapshotBuilder
    {
        /// <summary>
        /// يبني لقطة من الوحدات.
        /// </summary>
        /// <param name="units">كل وحدات المعركة (الجانبان).</param>
        /// <param name="side">جانب اللاعب.</param>
        /// <param name="scenarioId">معرّف السيناريو.</param>
        /// <param name="scenarioName">اسم السيناريو المعروض.</param>
        /// <param name="elapsedSeconds">زمن المعركة.</param>
        public static AdvisorRequest Build(
            IReadOnlyList<IAiUnitView> units,
            Affiliation side,
            string scenarioId,
            string scenarioName,
            float elapsedSeconds)
        {
            if (units == null) throw new ArgumentNullException(nameof(units));

            var request = new AdvisorRequest
            {
                Side = side,
                ScenarioId = scenarioId ?? "scenario",
                ScenarioName = scenarioName ?? "معركة",
                ElapsedSeconds = elapsedSeconds,
                AllowedActions = AdvisorRequest.DefaultAllowedActions()
            };

            // ── وحداتنا ──
            for (int i = 0; i < units.Count; i++)
            {
                IAiUnitView unit = units[i];

                if (unit == null || unit.Side != side) continue;

                request.Units.Add(new AdvisorUnitSnapshot
                {
                    Id = UnitId(unit),
                    Name = unit.DisplayName,
                    Role = unit.Role,
                    EastMeters = unit.EastMeters,
                    NorthMeters = unit.NorthMeters,
                    Strength = unit.Strength,
                    InitialStrength = unit.InitialStrength,
                    Morale = unit.Morale,
                    Cohesion = unit.Cohesion,
                    AmmoRatio = unit.AmmoRatio,
                    UnderFire = unit.IsFiring || unit.Suppression > 0.5f,
                    IsRouted = unit.IsRouted,
                    IsCommandElement = unit.IsCommandElement
                });
            }

            // ── الأعداء المرصودون فقط ──
            var reported = new HashSet<int>();

            for (int i = 0; i < units.Count; i++)
            {
                IAiUnitView observer = units[i];

                if (observer == null || observer.Side != side) continue;
                if (observer.TargetUnitId <= 0) continue;

                // لا خط رؤية = لا معلومة. لا نُرسل «أظنه هناك».
                if (!observer.HasLineOfSightToTarget) continue;

                if (!reported.Add(observer.TargetUnitId)) continue;

                IAiUnitView enemy = Find(units, observer.TargetUnitId);

                if (enemy == null || enemy.Side == side) continue;

                request.DetectedEnemies.Add(new AdvisorContactSnapshot
                {
                    Id = UnitId(enemy),
                    EastMeters = enemy.EastMeters,
                    NorthMeters = enemy.NorthMeters,
                    Confidence = Math.Clamp(observer.TargetConfidence, 0f, 1f),
                    EstimatedStrength = enemy.Strength,
                    IsStale = false
                });
            }

            return request;
        }

        /// <summary>
        /// معرّف نصي ثابت للوحدة.
        ///
        /// **لماذا لا نستخدم الاسم؟** لأن الأسماء قد تتكرر («سرية 1» لكل
        /// كتيبة)، ولأن المدقّق يرفض توصية تشير إلى معرّف غير موجود.
        /// المعرّف الرقمي من المحاكاة فريد، لكن المخطط يطلب نصًا —
        /// فنبني نصًا مشتقًا منه: <c>U-&lt;id&gt;</c>.
        /// </summary>
        public static string UnitId(IAiUnitView unit) => $"U-{unit.Id}";

        private static IAiUnitView Find(IReadOnlyList<IAiUnitView> units, int id)
        {
            for (int i = 0; i < units.Count; i++)
                if (units[i] != null && units[i].Id == id)
                    return units[i];

            return null;
        }

        /// <summary>
        /// يستخرج معرّفات الوحدات الصديقة (للتحقق من التوصيات).
        /// </summary>
        public static IReadOnlyCollection<string> UnitIdsOf(
            IReadOnlyList<IAiUnitView> units, Affiliation side)
        {
            if (units == null) return Array.Empty<string>();

            var ids = new List<string>(units.Count);

            for (int i = 0; i < units.Count; i++)
                if (units[i] != null && units[i].Side == side)
                    ids.Add(UnitId(units[i]));

            return ids;
        }
    }
}
