using System;
using MaN.Domain.Definitions;

namespace MaN.Setup.Services
{
    /// <summary>
    /// وصف العقيدة لكل استراتيجية من الثماني (GDD §5) — النص الذي تراه الواجهة،
    /// والقيم التعبوية التي تُهيّئ الانتشار والذكاء الاصطناعي.
    ///
    /// هذه هي **المرجع الوحيد** لمعنى الاستراتيجية في المشروع: لا تكتب نصًا للاستراتيجية
    /// في مكان آخر؛ استدعِ <see cref="Describe"/>.
    /// </summary>
    public static class StrategyDoctrine
    {
        public sealed class Doctrine
        {
            public StrategyType Strategy;
            public string DisplayName;
            public string Summary;
            public string[] KeyPoints;

            /// <summary>نسبة القوة في الهجوم (0..1).</summary>
            public float OffensiveRatio;

            /// <summary>نسبة القوة في الاحتياط (0..0.4).</summary>
            public float ReserveRatio;

            /// <summary>عمق القتال المطلوب (متر) — الدفاع المتعمق يحتاج عمقًا أكبر.</summary>
            public float RequiredDepthMeters;

            /// <summary>تفضيل الانتشار على الجناحين (pincer/envelopment).</summary>
            public bool FavorsFlanks;

            /// <summary>الاستراتيجية البديلة الموصى بها عند الفشل.</summary>
            public StrategyType RecommendedFallback;

            public string[] BestTerrain;
        }

        private static readonly Doctrine[] All =
        {
            new Doctrine
            {
                Strategy = StrategyType.FullAssault,
                DisplayName = "الهجوم الشامل",
                Summary = "دفع كامل القوة للأمام لكسر دفاع العدو قبل أن يتمكن من التنظيم. لا احتياطي يُذكر.",
                KeyPoints = new[]
                {
                    "تركيز النار والحركة على محور واحد.",
                    "زمن حسم قصير، واستهلاك سريع للذخيرة.",
                    "ينجح ضد دفاع هش أو قوة أقل عددًا.",
                    "يفشل إذا فشل الاختراق الأول (لا احتياطي لتطويره)."
                },
                OffensiveRatio = 0.90f,
                ReserveRatio = 0.10f,
                RequiredDepthMeters = 1500f,
                FavorsFlanks = false,
                RecommendedFallback = StrategyType.Attrition,
                BestTerrain = new[] { "desert", "coastal" }
            },
            new Doctrine
            {
                Strategy = StrategyType.DefenseInDepth,
                DisplayName = "الدفاع المتعمق",
                Summary = "ثلاثة خطوط دفاعية متتالية: كل خط يُضعف المهاجم ويستهلك زخمه قبل الخط التالي.",
                KeyPoints = new[]
                {
                    "الخط الأول يحمي الأهداف الحيوية ويُكسب الوقت.",
                    "الخط الثاني يوقف الاختراق، والثالث احتياطي مضاد للهجوم.",
                    "يفضّل الأهداف خلف عقبات طبيعية (نهر، مرتفع).",
                    "يستهلك الاحتياطي ببطء — مناسب للمعارك الطويلة."
                },
                OffensiveRatio = 0.20f,
                ReserveRatio = 0.30f,
                RequiredDepthMeters = 3000f,
                FavorsFlanks = false,
                RecommendedFallback = StrategyType.ElasticDefense,
                BestTerrain = new[] { "mountainous", "coastal" }
            },
            new Doctrine
            {
                Strategy = StrategyType.Envelopment,
                DisplayName = "الالتفاف",
                Summary = "ضرب جناح العدو أو مؤخرته بدل جبهته، حيث يكون الأضعف والتحصين أقل.",
                KeyPoints = new[]
                {
                    "يتطلب ممرًا مفتوحًا على الجناح (وادٍ/طريق).",
                    "القوة الرئيسية تُثبّت الجبهة، وقوة مناورة تلتف.",
                    "الأخطر إذا انقطعت خطوط الإمداد في العمق.",
                    "يُستفاد من الأفضلية في الحركة (مدرعات)."
                },
                OffensiveRatio = 0.75f,
                ReserveRatio = 0.15f,
                RequiredDepthMeters = 2500f,
                FavorsFlanks = true,
                RecommendedFallback = StrategyType.Pincer,
                BestTerrain = new[] { "desert" }
            },
            new Doctrine
            {
                Strategy = StrategyType.Pincer,
                DisplayName = "الكمّاشة",
                Summary = "هجوم من جناحين متقابلين لطوق العدو في جيب ثم تدميره بالكامل.",
                KeyPoints = new[]
                {
                    "يتطلب تفوقًا في القوة أو انقطاع اتصال العدو.",
                    "الجناحان يجب أن يلتقيا في توقيت متزامن.",
                    "أفضل نتيجة: تطويق كامل دون قتال شوارع.",
                    "خطر: تشتت القوة إذا لم ينجح الالتقاء."
                },
                OffensiveRatio = 0.85f,
                ReserveRatio = 0.10f,
                RequiredDepthMeters = 2500f,
                FavorsFlanks = true,
                RecommendedFallback = StrategyType.Envelopment,
                BestTerrain = new[] { "desert", "coastal" }
            },
            new Doctrine
            {
                Strategy = StrategyType.Attrition,
                DisplayName = "الاستنزاف",
                Summary = "قتال محدود الأهداف، عالي الاحتياطي: نُجبر العدو على استنزاف قوته وذخيرته قبل الحسم.",
                KeyPoints = new[]
                {
                    "احتياطي كبير يُدخل في اللحظة الحاسمة فقط.",
                    "أهداف قصيرة المدى (خطوط 100–500 م).",
                    "يناسب التفوق في الإمداد والمدفعية.",
                    "بطيء — يحتاج صبرًا وقدرة على تحمل الخسائر."
                },
                OffensiveRatio = 0.45f,
                ReserveRatio = 0.30f,
                RequiredDepthMeters = 2000f,
                FavorsFlanks = false,
                RecommendedFallback = StrategyType.DefenseInDepth,
                BestTerrain = new[] { "coastal", "mountainous" }
            },
            new Doctrine
            {
                Strategy = StrategyType.Ambush,
                DisplayName = "الكمائن",
                Summary = "التخفي والانتظار ثم ضربة مركزة على قوة معزولة، ثم الانسحاب قبل الرد.",
                KeyPoints = new[]
                {
                    "أفضل انتشار: مرتفعات ومضايق، لا قتال من الجبهة.",
                    "يعتمد على الاستطلاع ومعرفة الطريق.",
                    "أعلى فاعلية ضد قوافل الإمداد والدوريات.",
                    "لا يصلح للسيطرة على أهداف (لا يستمر في المكان)."
                },
                OffensiveRatio = 0.35f,
                ReserveRatio = 0.35f,
                RequiredDepthMeters = 1500f,
                FavorsFlanks = true,
                RecommendedFallback = StrategyType.Attrition,
                BestTerrain = new[] { "mountainous" }
            },
            new Doctrine
            {
                Strategy = StrategyType.CenterBreakthrough,
                DisplayName = "الاختراق المركزي",
                Summary = "تركيز النار في نقطة واحدة (Schwerpunkt) لاختراق الجبهة ثم التوسع من الداخل.",
                KeyPoints = new[]
                {
                    "قوة رئيسية في ممر ضيق على محور واحد.",
                    "يتطلب قوة مدرعة وقدرة على استغلال الاختراق.",
                    "يستهدف أضعف نقطة بعد الاستطلاع.",
                    "خطر: التطويق من الجناحين بعد الاختراق."
                },
                OffensiveRatio = 0.80f,
                ReserveRatio = 0.12f,
                RequiredDepthMeters = 1800f,
                FavorsFlanks = false,
                RecommendedFallback = StrategyType.Envelopment,
                BestTerrain = new[] { "desert", "coastal" }
            },
            new Doctrine
            {
                Strategy = StrategyType.ElasticDefense,
                DisplayName = "الدفاع المرن",
                Summary = "التنازل عن الأرض لإغراء المهاجم ثم ضربه في جيبه بقوة الاحتياط المضاد.",
                KeyPoints = new[]
                {
                    "الخطوط تتحرك للخلف ثم تُثبّت في لحظة الانكشاف.",
                    "الاحتياطي هو أداة الحسم، لا الخطوط.",
                    "يتطلب عمقًا أرضيًا وتغطية استطلاع.",
                    "يناسب القوات الأقل عددًا والأكثر تدريبًا."
                },
                OffensiveRatio = 0.25f,
                ReserveRatio = 0.30f,
                RequiredDepthMeters = 2500f,
                FavorsFlanks = false,
                RecommendedFallback = StrategyType.Ambush,
                BestTerrain = new[] { "mountainous", "desert" }
            }
        };

        public static Doctrine Get(StrategyType strategy) => All[(int)strategy];

        public static string Describe(StrategyType strategy)
        {
            var doctrine = Get(strategy);
            return $"{doctrine.DisplayName}: {doctrine.Summary}";
        }

        public static string DisplayName(StrategyType strategy) => Get(strategy).DisplayName;

        /// <summary>هل هذه الاستراتيجية مناسبة لهذا التضاريس؟ (لتوصية الواجهة).</summary>
        public static bool IsRecommendedFor(StrategyType strategy, string terrainKind)
        {
            if (string.IsNullOrEmpty(terrainKind)) return false;
            var doctrine = Get(strategy);
            if (doctrine.BestTerrain == null) return false;

            foreach (string terrain in doctrine.BestTerrain)
                if (string.Equals(terrain, terrainKind, StringComparison.OrdinalIgnoreCase))
                    return true;

            return false;
        }

        /// <summary>أفضل استراتيجية للتضاريس — تُستخدم في التوصية التلقائية.</summary>
        public static StrategyType RecommendForTerrain(string terrainKind)
        {
            foreach (var doctrine in All)
            {
                if (doctrine.OffensiveRatio > 0.5f &&
                    IsRecommendedFor(doctrine.Strategy, terrainKind))
                    return doctrine.Strategy;
            }

            return StrategyType.DefenseInDepth;
        }
    }
}
