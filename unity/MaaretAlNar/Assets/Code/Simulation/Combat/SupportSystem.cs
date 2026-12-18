using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Core;

namespace MaN.Simulation.Combat
{
    /// <summary>
    /// نظام الدعم الناري — يحوّل نية <c>CallSupport</c> من سطر في سجل إلى قذائف
    /// تنفجر فعلًا.
    ///
    /// **المشكلة التي يحلّها:** في <c>AiDirector</c> كان
    /// <c>case AiIntentKind.CallSupport: Record(unit, intent); break;</c>
    /// أي أن الذكاء كان «يطلب دعمًا» في السجل ولا يحدث شيء أبدًا. وكان
    /// <see cref="ExplosionSystem"/> (123 سطرًا) مكتوبًا ومُختبرًا ولا يُستدعى
    /// من أي مكان.
    ///
    /// **النموذج الواقعي — ثلاث مراحل:**
    ///   1. **طلب** (Request): وحدة تحتاج دعمًا تُنشئ طلبًا لموقع.
    ///   2. **تأخير الرد** (Delay): 30–90 ثانية. لا قصف سحري فوري — الوقت
    ///      يمثّل الاتصال بالقيادة، التحقق، التحضير، وتحميل المدفع.
    ///   3. **وصول** (Impact): عند انقضاء التأخير تنفجر القذائف في
    ///      <see cref="ExplosionSystem.ResolveBlast"/>.
    ///
    /// **الحتمية:** الطلبات تُعالَج بترتيب الإضافة، والعشوائية من
    /// <see cref="DeterministicRandom"/> الممرَّر — لا <c>System.Random</c>.
    /// نفس البذرة ونفس الطلبات ← نفس الانفجارات بالضبط (شرط الـ Replay).
    ///
    /// **لماذا التأخير قابل للضبط؟** لأن الاختبارات تحتاج 0 ثانية للتحقق
    /// الفوري، واللعب يحتاج 30–90 للواقعية. القيمة الافتراضية 45 ث.
    /// </summary>
    public sealed class SupportSystem
    {
        /// <summary>طلب دعم ناري معلّق في انتظار الرد.</summary>
        public readonly struct Request
        {
            /// <summary>الوحدة الطالبة (لتقرير من طلب).</summary>
            public readonly int RequesterId;

            /// <summary>الجانب الطالب.</summary>
            public readonly Affiliation Side;

            /// <summary>موقع الضربة شرقًا (متر).</summary>
            public readonly float EastMeters;

            /// <summary>موقع الضربة شمالًا (متر).</summary>
            public readonly float NorthMeters;

            /// <summary>وقت الطلب (ثواني المحاكاة).</summary>
            public readonly float RequestedAtSeconds;

            /// <summary>وقت الوصول المتوقع (ثواني المحاكاة).</summary>
            public readonly float ImpactAtSeconds;

            /// <summary>عدد القذائف في هذه الضربة.</summary>
            public readonly int ShellCount;

            public Request(int requesterId, Affiliation side, float east, float north,
                float requestedAt, float impactAt, int shellCount)
            {
                RequesterId = requesterId;
                Side = side;
                EastMeters = east;
                NorthMeters = north;
                RequestedAtSeconds = requestedAt;
                ImpactAtSeconds = impactAt;
                ShellCount = shellCount;
            }

            /// <summary>هل حان وقت الضربة؟</summary>
            public bool IsDue(float nowSeconds) => nowSeconds >= ImpactAtSeconds;

            public override string ToString() =>
                $"دعم {Side} → ({EastMeters:F0}E,{NorthMeters:F0}N) · " +
                $"{ShellCount} قذيفة · بعد {Math.Max(0f, ImpactAtSeconds - RequestedAtSeconds):F0}ث";
        }

        /// <summary>نتيجة ضربة واحدة (للتقارير والأحداث).</summary>
        public readonly struct StrikeResult
        {
            /// <summary>هل وقعت الضربة فعلًا؟</summary>
            public readonly bool Resolved;

            /// <summary>مركز الضربة.</summary>
            public readonly float EastMeters;
            public readonly float NorthMeters;

            /// <summary>إجمالي الإصابات الموقَّعة.</summary>
            public readonly int TotalCasualties;

            /// <summary>عدد الوحدات المتأثرة.</summary>
            public readonly int UnitsAffected;

            public StrikeResult(bool resolved, float east, float north,
                int casualties, int unitsAffected)
            {
                Resolved = resolved;
                EastMeters = east;
                NorthMeters = north;
                TotalCasualties = casualties;
                UnitsAffected = unitsAffected;
            }

            /// <summary>ضربة لم تحدث (لا أهداف، أو لا سلاح).</summary>
            public static StrikeResult None => new(false, 0f, 0f, 0, 0);
        }

        /// <summary>السلاح المتفجر المستخدم (مدفعية). null = لا دعم متاح.</summary>
        private readonly WeaponDefinition _weapon;

        /// <summary>تأخير الرد بالثواني (واقعي: 30–90). صفر = فوري (اختبارات).</summary>
        private readonly float _responseDelaySeconds;

        /// <summary>انحراف التصويب بالأمتار (ريح، تمركز غير دقيق).</summary>
        private readonly float _dispersionMeters;

        /// <summary>الحد الأقصى للطلبات المعلّقة (حماية من الإغراق).</summary>
        private readonly int _maxPending;

        private readonly List<Request> _pending = new();

        /// <summary>آخر نتائج الضربات (دائري — لا ينمو بلا حد).</summary>
        private readonly List<StrikeResult> _recentStrikes = new();

        private const int MaxRecentStrikes = 32;

        /// <summary>عدد الطلبات المعلّقة (للـ HUD).</summary>
        public int PendingCount => _pending.Count;

        /// <summary>
        /// الطلبات المعلّقة (للقراءة فقط) — يقرأها الـ HUD لعدّاد تنازلي
        /// «القصف بعد 42 ث». لا نُطلق حدثًا من نوع Suppressed/Casualties
        /// عند الطلب لأن لكل قيمة حدث معنى قتاليًا محددًا.
        /// </summary>
        public IReadOnlyList<Request> PendingStrikes => _pending;

        /// <summary>آخر الضربات (للـ HUD والتقارير).</summary>
        public IReadOnlyList<StrikeResult> RecentStrikes => _recentStrikes;

        /// <summary>هل الدعم متاح؟ (بلا سلاح مدفعية = لا دعم)</summary>
        public bool IsAvailable => _weapon != null;

        /// <param name="weapon">سلاح مدفعية (يُفضّل <see cref="WeaponCategory.Artillery"/> أو Mortar).</param>
        /// <param name="responseDelaySeconds">تأخير الرد (30–90 واقعي، 0 للاختبار).</param>
        /// <param name="dispersionMeters">انحراف التصويب بالأمتار.</param>
        /// <param name="maxPending">سقف الطلبات المعلّقة.</param>
        public SupportSystem(WeaponDefinition weapon,
            float responseDelaySeconds = 45f,
            float dispersionMeters = 40f,
            int maxPending = 8)
        {
            _weapon = weapon;
            _responseDelaySeconds = Math.Max(0f, responseDelaySeconds);
            _dispersionMeters = Math.Max(0f, dispersionMeters);
            _maxPending = Math.Max(1, maxPending);
        }

        /// <summary>
        /// يطلب ضربة على موقع. يعيد false إن كان الدعم غير متاح أو السجل ممتلئًا.
        ///
        /// **لا يتحقق من الرؤية:** من حق القائد أن يطلب قصف إحداثيات يعرفها
        /// (حتى لو فقد الرؤية عليها الآن) — هذا سلوك واقعي ومقصود. منع القصف
        /// «الأعمى» يلغي أثر الاستطلاع السابق.
        /// </summary>
        public bool Request(int requesterId, Affiliation side,
            float eastMeters, float northMeters, float nowSeconds, int shellCount = 4)
        {
            if (_weapon == null) return false;
            if (_pending.Count >= _maxPending) return false;

            _pending.Add(new Request(
                requesterId, side,
                eastMeters, northMeters,
                nowSeconds,
                nowSeconds + _responseDelaySeconds,
                Math.Max(1, shellCount)));

            return true;
        }

        /// <summary>
        /// يُعالج الطلبات المستحقة. يُستدعى كل tick من المحاكاة.
        ///
        /// <paramref name="targets"/> = كل الوحدات الحيّة في الميدان (بأي جانب).
        /// الإصابات تُطبَّق عبر callback لأن <see cref="SupportSystem"/> لا يملك
        /// الوحدات — يفصل المنطق عن التمثيل.
        /// </summary>
        /// <param name="random">
        /// <b>بالـ ref لا بالقيمة:</b> <see cref="DeterministicRandom"/> هو struct،
        /// وتمريره بالقيمة يعني أن تقدم حالته الداخلية يضيع عند العودة — فيتكرر
        /// نفس الانحراف في كل ضربة، وتنكسر الحتمية بين تشغيلين لهما نفس البذرة.
        /// </param>
        /// <param name="applyCasualties">يُستدعى لكل (فهرس الهدف، الإصابات).</param>
        /// <returns>عدد الضربات التي وقعت هذا الاستدعاء.</returns>
        public int ResolveDue(
            float nowSeconds,
            IReadOnlyList<BattleUnitView> targets,
            ref DeterministicRandom random,
            Action<int, int> applyCasualties)
        {
            if (_weapon == null || _pending.Count == 0) return 0;

            int strikes = 0;

            // المرور من النهاية للبداية: الحذف آمن، والترتيب محفوظ.
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (!_pending[i].IsDue(nowSeconds)) continue;

                Request request = _pending[i];
                _pending.RemoveAt(i);

                StrikeResult result = ResolveOne(request, targets, ref random, applyCasualties);
                strikes++;

                _recentStrikes.Add(result);
                if (_recentStrikes.Count > MaxRecentStrikes)
                    _recentStrikes.RemoveAt(0);
            }

            return strikes;
        }

        private StrikeResult ResolveOne(
            in Request request,
            IReadOnlyList<BattleUnitView> targets,
            ref DeterministicRandom random,
            Action<int, int> applyCasualties)
        {
            // انحراف التصويب: كل قذيفة تخطئ قليلًا (دائرة حول المركز).
            // الانحراف من المولّد الحتمي ← إعادة التشغيل تعطي نفس الانفجارات.
            float angle = (float)(random.NextDouble() * Math.PI * 2.0);
            float radius = (float)random.NextDouble() * _dispersionMeters;

            float blastEast = request.EastMeters + (float)Math.Cos(angle) * radius;
            float blastNorth = request.NorthMeters + (float)Math.Sin(angle) * radius;

            int affected = 0;
            int totalCasualties = 0;

            for (int i = 0; i < targets.Count; i++)
            {
                BattleUnitView target = targets[i];
                if (target.Strength <= 0) continue;

                if (!ExplosionSystem.CoversPoint(
                        _weapon, blastEast, blastNorth,
                        target.EastMeters, target.NorthMeters,
                        target.BehindHardCover))
                    continue;

                float distance = Distance(blastEast, blastNorth,
                    target.EastMeters, target.NorthMeters);

                float casualties = Engagement.ArtilleryCasualties(
                    _weapon, distance, target.ArmorMm, target.Strength);

                // القذائف المتعددة: كل قذيفة تُحسب منفصلة بموقع منحرف.
                // تقريب: نضرب في الجذر التربيعي لعدد القذائف (تغطية لا تراكم خطي)
                // — القذائف الأربع لا تُصيب نفس الشخص أربع مرات.
                int shells = Math.Max(1, request.ShellCount);
                casualties *= (float)Math.Sqrt(shells);

                int whole = (int)Math.Round(casualties);
                if (whole <= 0) continue;

                whole = Math.Min(whole, target.Strength);

                applyCasualties(i, whole);

                affected++;
                totalCasualties += whole;
            }

            return new StrikeResult(true, blastEast, blastNorth, totalCasualties, affected);
        }

        /// <summary>يلغي كل الطلبات المعلّقة (نهاية معركة/إعادة تهيئة).</summary>
        public void Clear()
        {
            _pending.Clear();
            _recentStrikes.Clear();
        }

        private static float Distance(float e1, float n1, float e2, float n2)
        {
            double de = e2 - e1;
            double dn = n2 - n1;
            return (float)Math.Sqrt(de * de + dn * dn);
        }

        /// <summary>
        /// صورة للقراءة فقط عن وحدة — تُجنّب <see cref="SupportSystem"/> الاعتماد
        /// على <c>BattleUnit</c> (دائرة اعتماد: Battle ← Combat ← Battle).
        ///
        /// هذا هو نفس نمط <c>IAiUnitView</c> المستخدم بنجاح في طبقة الذكاء.
        /// </summary>
        public readonly struct BattleUnitView
        {
            /// <summary>شرق الوحدة (متر).</summary>
            public readonly float EastMeters;

            /// <summary>شمال الوحدة (متر).</summary>
            public readonly float NorthMeters;

            /// <summary>سماكة الدرع (مم). صفر = مشاة بلا درع.</summary>
            public readonly float ArmorMm;

            /// <summary>القوة الحالية (أفراد).</summary>
            public readonly int Strength;

            /// <summary>هل خلف ساتر صلب؟ (مبنى)</summary>
            public readonly bool BehindHardCover;

            public BattleUnitView(float east, float north, float armorMm,
                int strength, bool behindHardCover = false)
            {
                EastMeters = east;
                NorthMeters = north;
                ArmorMm = armorMm;
                Strength = strength;
                BehindHardCover = behindHardCover;
            }
        }
    }
}
