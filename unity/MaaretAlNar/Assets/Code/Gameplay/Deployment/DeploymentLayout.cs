using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using UnityEngine;

namespace MaN.Gameplay.Deployment
{
    /// <summary>
    /// يحوّل خطة الانتشار المحلية (متر) من السيناريو إلى مواقع فعلية للوحدات.
    ///
    /// مراحل العمل:
    ///   1. توزيع الوحدات داخل منطقة التجمّع (AssemblyArea) بشبكة منتظمة.
    ///   2. حسب الاستراتيجية: الوحدات المتقدّمة على خط التقدم، والاحتياطي في الخلف.
    ///   3. إرجاع مواقع **محلية** (نفس فضاء WorldRoot) + موضع خط التقدم.
    ///
    /// لا يلمس Unity Engine (عدا Vector3) → اختبار كامل في EditMode.
    /// الارتفاع (y) يملؤه المستدعي من Terrain.SampleHeight — هنا y = 0.
    /// </summary>
    public static class DeploymentLayout
    {
        /// <summary>
        /// يوزّع <paramref name="count"/> مواقع داخل مستطيل موجّه.
        /// الترتيب: صفوف من الأمام للخلف بالنسبة للجانب (الزرقاء تبدأ من الشمال).
        /// </summary>
        public static List<Vector3> FillArea(
            ScenarioFieldRect area,
            int count,
            Affiliation side,
            float gapMeters = 45f)
        {
            var results = new List<Vector3>(Math.Max(count, 0));
            if (area == null || count <= 0) return results;

            float width = Mathf.Max(area.WidthMeters, 1f);
            float depth = Mathf.Max(area.DepthMeters, 1f);
            float gap = Mathf.Max(gapMeters, 1f);

            // عدد الأعمدة الذي يتسع للعرض، مع هامش نصف تباعد على كل جانب
            int perRow = Mathf.Max(1, Mathf.FloorToInt(width / gap));

            // لو الأعمدة لا تكفي للعمق المطلوب، نقلّص التباعد
            int rowsNeeded = Mathf.CeilToInt(count / (float)perRow);
            if (rowsNeeded > 1 && (rowsNeeded - 1) * gap > depth - gap)
            {
                gap = Mathf.Max(1f, (depth - gap) / Mathf.Max(1, rowsNeeded - 1));
                perRow = Mathf.Max(1, Mathf.FloorToInt(width / gap));
            }

            for (int i = 0; i < count; i++)
            {
                int row = i / perRow;
                int col = i % perRow;

                int columnsInRow = Mathf.Min(perRow, count - row * perRow);
                float rowWidth = (columnsInRow - 1) * gap;

                float east = -rowWidth * 0.5f + col * gap;
                float north = -depth * 0.5f + gap * 0.5f + row * gap;

                // الحمراء تدخل من الحافة الشمالية (تُعكس الصفوف)
                if (side == Affiliation.Hostile)
                    north = -north;

                results.Add(ToWorld(new Vector2(east, north), area));
            }

            return results;
        }

        /// <summary>يحوّل إحداثي محلي داخل المستطيل إلى إحداثي ميدان (مع الدوران).</summary>
        public static Vector3 ToWorld(Vector2 localOffset, ScenarioFieldRect area)
        {
            float rad = area.RotationDegrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);

            // دوران clockwise حول مركز المستطيل (اتجاه شمال +Z)
            float east = area.CenterEastMeters + localOffset.x * cos + localOffset.y * sin;
            float north = area.CenterNorthMeters - localOffset.x * sin + localOffset.y * cos;

            return new Vector3(east, 0f, north);
        }

        /// <summary>
        /// يُعيد مواقع الوحدات حسب الانتشار والاستراتيجية.
        ///
        /// القاعدة:
        ///   - 60% الأخيرة من القائمة (المجموعات المُتأخرة) = قوة رئيسية على خط التقدم.
        ///   - حصة <c>ReserveRatio</c> تبقى في منطقة التجمّع (احتياطي).
        ///   - الباقي بينهما (كتلة متوسطة).
        /// </summary>
        public static List<Vector3> Distribute(
            ScenarioDeployment plan,
            int count,
            ScenarioFieldRect assemblyFallback = null,
            float gapMeters = 45f)
        {
            var positions = new List<Vector3>(Math.Max(count, 0));
            if (count <= 0) return positions;

            if (plan == null)
            {
                if (assemblyFallback != null)
                    return FillArea(assemblyFallback, count, Affiliation.Friendly, gapMeters);
                return positions;
            }

            var assembly = plan.AssemblyArea ?? assemblyFallback;
            if (assembly == null) return positions;

            int reserveCount = Mathf.Clamp(
                Mathf.RoundToInt(count * Mathf.Clamp01(plan.ReserveRatio)), 0, count);

            int forwardCount = count - reserveCount;

            // القوة الرئيسية: على خط التقدم (نقطتان → خط)
            var forwardPositions = FillLine(
                new Vector3(plan.DepartureFromEast, 0f, plan.DepartureFromNorth),
                new Vector3(plan.DepartureToEast, 0f, plan.DepartureToNorth),
                forwardCount,
                gapMeters);

            positions.AddRange(forwardPositions);

            // الاحتياطي: في منطقة التجمّع
            if (reserveCount > 0)
            {
                var reservePositions = FillArea(assembly, reserveCount, plan.Side, gapMeters);
                positions.AddRange(reservePositions);
            }

            return positions;
        }

        /// <summary>يوزّع مواقع بالتساوي على خط (بين نقطتين).</summary>
        public static List<Vector3> FillLine(Vector3 from, Vector3 to, int count, float gapMeters = 45f)
        {
            var results = new List<Vector3>(Math.Max(count, 0));
            if (count <= 0) return results;
            if (count == 1) { results.Add(from); return results; }

            Vector3 direction = to - from;
            float length = direction.magnitude;

            // لو الخط أقصر من التباعد المطلوب، نوسّعه على الأقل
            float minLength = (count - 1) * gapMeters;
            if (length < minLength && length > 0.001f)
                to = from + direction.normalized * minLength;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                results.Add(Vector3.Lerp(from, to, t));
            }

            return results;
        }

        /// <summary>هل الموقع داخل مربع الميدان؟</summary>
        public static bool IsInsideField(Vector3 localPosition, float fieldWidth, float fieldDepth)
        {
            return Mathf.Abs(localPosition.x) <= fieldWidth * 0.5f + 1f &&
                   Mathf.Abs(localPosition.z) <= fieldDepth * 0.5f + 1f;
        }

        /// <summary>يقصّ موقعًا إلى داخل الميدان (بهامش).</summary>
        public static Vector3 ClampToField(Vector3 position, float fieldWidth, float fieldDepth, float margin = 50f)
        {
            float halfW = Mathf.Max(0f, fieldWidth * 0.5f - margin);
            float halfD = Mathf.Max(0f, fieldDepth * 0.5f - margin);

            return new Vector3(
                Mathf.Clamp(position.x, -halfW, halfW),
                position.y,
                Mathf.Clamp(position.z, -halfD, halfD));
        }
    }
}
