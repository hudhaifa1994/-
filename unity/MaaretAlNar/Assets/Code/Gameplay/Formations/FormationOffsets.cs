using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using UnityEngine;

namespace MaN.Gameplay.Formations
{
    /// <summary>
    /// حسابات التشكيلات (GDD §4.6): عمود، خط، وتد، مائل، ماسة.
    ///
    /// المدخل: مركز التشكيل + الاتجاه + عدد الوحدات + التباعد.
    /// المخرج: قائمة إزاحات **محلية** (نسبية للمركز، غير مُدارة) — يستدعيها
    /// <see cref="FormationPlanner"/> لتحويلها إلى مواقع عالمية.
    ///
    /// لماذا إزاحات محلية؟ لأن التشكيل يجب أن يبقى صحيحًا مهما كان الاتجاه،
    /// ولأن الوحدات تتحرك في التشكيل بينما المركز يزحف — نُعيد حساب المواقع كل فترة،
    /// لا نحرّك كل وحدة يدويًا.
    ///
    /// كل الدوال نقية (بلا Unity API عدا Vector3) → قابلة للاختبار في EditMode.
    /// </summary>
    public static class FormationOffsets
    {
        /// <summary>
        /// يبني إزاحات محلية: x = يمين التشكيل، z = أمام التشكيل.
        /// الترتيب: الوحدة 0 هي **نقطة القيادة** (القائد/الرأس).
        /// </summary>
        public static List<Vector3> Build(FormationType type, int count, float spacingMeters)
        {
            var offsets = new List<Vector3>(Math.Max(count, 0));
            if (count <= 0) return offsets;

            float s = spacingMeters <= 0f ? 1f : spacingMeters;

            switch (type)
            {
                case FormationType.Column:
                    BuildColumn(offsets, count, s);
                    break;

                case FormationType.Line:
                    BuildLine(offsets, count, s);
                    break;

                case FormationType.Wedge:
                    BuildWedge(offsets, count, s);
                    break;

                case FormationType.Echelon:
                    BuildEchelon(offsets, count, s);
                    break;

                case FormationType.Diamond:
                    BuildDiamond(offsets, count, s);
                    break;

                default:
                    BuildColumn(offsets, count, s);
                    break;
            }

            return offsets;
        }

        // ── التشكيلات ──

        /// <summary>عمود: وحدة خلف وحدة. مناسب للطرق الضيقة والتحرك في المدن.</summary>
        private static void BuildColumn(List<Vector3> offsets, int count, float s)
        {
            for (int i = 0; i < count; i++)
                offsets.Add(new Vector3(0f, 0f, -i * s));
        }

        /// <summary>خط: صف أفقي متعامد على اتجاه الحركة. أوسع جبهة نيران.</summary>
        private static void BuildLine(List<Vector3> offsets, int count, float s)
        {
            float half = (count - 1) * 0.5f;
            for (int i = 0; i < count; i++)
                offsets.Add(new Vector3((i - half) * s, 0f, 0f));
        }

        /// <summary>
        /// وتد (Wedge): رأس واحد في المقدمة وصفّان متباعدان خلفه.
        /// الأفضل للهجوم: نيران أمامية ورقابة جانبية في وقت واحد.
        /// </summary>
        private static void BuildWedge(List<Vector3> offsets, int count, float s)
        {
            offsets.Add(Vector3.zero); // الرأس

            int remaining = count - 1;
            int rank = 1;

            while (remaining > 0)
            {
                float back = -rank * s;
                float side = rank * s * 0.75f;

                offsets.Add(new Vector3(-side, 0f, back));
                remaining--;

                if (remaining > 0)
                {
                    offsets.Add(new Vector3(side, 0f, back));
                    remaining--;
                }

                rank++;
            }
        }

        /// <summary>مائل (Echelon): صفوف مُدارة — تحمي جناحًا وتفتح الآخر.</summary>
        private static void BuildEchelon(List<Vector3> offsets, int count, float s)
        {
            for (int i = 0; i < count; i++)
                offsets.Add(new Vector3(i * s, 0f, -i * s * 0.5f));
        }

        /// <summary>ماسة (Diamond): دفاع دائري متعدد الاتجاهات.</summary>
        private static void BuildDiamond(List<Vector3> offsets, int count, float s)
        {
            offsets.Add(Vector3.zero); // المركز

            if (count == 1) return;

            // حلقة أولى: 4 اتجاهات
            Vector3[] ring =
            {
                new Vector3(0f, 0f, s),
                new Vector3(s, 0f, 0f),
                new Vector3(0f, 0f, -s),
                new Vector3(-s, 0f, 0f)
            };

            for (int i = 0; i < ring.Length && offsets.Count < count; i++)
                offsets.Add(ring[i]);

            // حلقات إضافية (مثلثات متوسعة) حتى نبلغ العدد
            int ringIndex = 1;
            while (offsets.Count < count)
            {
                float radius = s * (1f + ringIndex * 0.8f);
                int segments = 4 + ringIndex * 2;

                for (int i = 0; i < segments && offsets.Count < count; i++)
                {
                    float angle = (float)(i * 2.0 * Math.PI / segments);
                    offsets.Add(new Vector3(
                        (float)Math.Sin(angle) * radius,
                        0f,
                        (float)Math.Cos(angle) * radius));
                }

                ringIndex++;
            }
        }

        // ── توجيه الإزاحات في العالم ──

        /// <summary>
        /// يحوّل إزاحة محلية (x يمين، z أمام) إلى موضع عالمي حول مركز باتجاه heading.
        /// </summary>
        public static Vector3 ToWorld(Vector3 localOffset, Vector3 center, float headingDegrees)
        {
            float rad = headingDegrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);

            // أمام = (sin, 0, cos) ، يمين = (cos, 0, -sin)
            return new Vector3(
                center.x + localOffset.z * sin + localOffset.x * cos,
                center.y,
                center.z + localOffset.z * cos - localOffset.x * sin);
        }

        /// <summary>
        /// يوزّع <paramref name="count"/> وحدة حول مركز بتشكيل معيّن.
        /// التباعد يُضبط تلقائيًا ليبقى التشكيل داخل عرض محدود (مهم للممرات الضيقة).
        /// </summary>
        public static List<Vector3> BuildWorldPositions(
            FormationType type,
            int count,
            Vector3 center,
            float headingDegrees,
            float spacingMeters,
            float maxWidthMeters = 0f)
        {
            float spacing = spacingMeters;

            if (maxWidthMeters > 0f && count > 1)
            {
                float needed = EstimatedWidth(type, count, spacing);
                if (needed > maxWidthMeters)
                    spacing *= maxWidthMeters / needed;
            }

            var local = Build(type, count, spacing);
            var world = new List<Vector3>(local.Count);

            foreach (var offset in local)
                world.Add(ToWorld(offset, center, headingDegrees));

            return world;
        }

        /// <summary>العرض التقريبي للتشكيل (لغرض ضبط التباعد في الممرات).</summary>
        public static float EstimatedWidth(FormationType type, int count, float spacing)
        {
            if (count <= 1) return spacing;

            switch (type)
            {
                case FormationType.Line:
                    return (count - 1) * spacing;

                case FormationType.Column:
                    return spacing;

                case FormationType.Wedge:
                {
                    // الرأس + صفوف جانبية 0.75·s لكل مستوى
                    int ranks = (int)Math.Ceiling((count - 1) / 2.0);
                    return 2f * ranks * spacing * 0.75f;
                }

                case FormationType.Echelon:
                    return (count - 1) * spacing;

                case FormationType.Diamond:
                    return 2f * spacing * (1f + (float)Math.Ceiling(count / 8.0) * 0.8f);

                default:
                    return spacing;
            }
        }

        /// <summary>التشكيل المناسب لنوع الحركة والوظيفة (قاعدة عقيدية مبسطة).</summary>
        public static FormationType Recommend(UnitRole role, bool moving, bool narrowTerrain)
        {
            if (narrowTerrain) return FormationType.Column;

            if (!moving)
            {
                // دفاع: خط للمشاة، ماسة للأسلحة الثقيلة
                return role == UnitRole.Armor || role == UnitRole.Artillery
                    ? FormationType.Diamond
                    : FormationType.Line;
            }

            switch (role)
            {
                case UnitRole.Recon:
                    return FormationType.Wedge;

                case UnitRole.Armor:
                    return FormationType.Wedge;

                case UnitRole.Infantry:
                    // مشاة في الهجوم: خط ممدود (أوسع جبهة نيران) — الوتد للاستطلاع/المدرعات
                    return FormationType.Line;

                case UnitRole.Artillery:
                case UnitRole.Supply:
                case UnitRole.Medical:
                    return FormationType.Column;

                default:
                    return FormationType.Column;
            }
        }

        /// <summary>وصف عربي للعرض في الواجهة.</summary>
        public static string Describe(FormationType type) => type switch
        {
            FormationType.Column => "عمود",
            FormationType.Line => "خط",
            FormationType.Wedge => "وتد",
            FormationType.Echelon => "مائل",
            FormationType.Diamond => "ماسة",
            _ => type.ToString()
        };
    }
}
