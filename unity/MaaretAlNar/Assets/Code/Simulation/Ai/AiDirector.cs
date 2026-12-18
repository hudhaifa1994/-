using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Battle;
using MaN.Simulation.Combat;

namespace MaN.Simulation.Ai
{
    /// <summary>
    /// المنسّق: يشغّل شجرة السلوك لكل وحدة ويُترجم نيّتها إلى أمر قابل للتنفيذ.
    ///
    /// **موقع الطبقة:** بين <see cref="BattleSimulation"/> وأي واجهة.
    /// ثلاثة مقاييس زمنية متداخلة (GDD §6.6):
    /// <code>
    /// القائد       كل 45 ثانية   → أمر عملياتي لتشكيل
    /// الشجرة       كل 0.5 ثانية  → نية لكل وحدة (اقترب / اشتبك / انسحب)
    /// المحاكاة     كل 0.05 ثانية → اشتباك وخسائر ومعنويات
    /// </code>
    ///
    /// **حدّ مهم يجب فهمه:** <see cref="BattleSimulation"/> **لا تحرّك
    /// الوحدات**. الحركة نظام مستقل في طبقة اللعب (المرحلة 4، عبر
    /// <c>MovementSimulation</c>). لذلك الذكاء هنا يُصدر **نية حركة**
    /// (وجهة + نوع) ويحفظها في <see cref="IntendedDestination"/>، وطبقة
    /// الربط (<c>CombatDirector</c>) هي التي تُحوّلها إلى
    /// <c>CombatGroup.OrderDestination</c>.
    ///
    /// هذا الفصل مقصود ولا يمكن تجاوزه: لو حرّك الذكاء الوحدات مباشرة
    /// لكنّا كرّرنا نظام الحركة (مع NavMesh والتشكيلات) داخل المحاكاة
    /// وخسرنا الحتمية والبساطة.
    /// </summary>
    public sealed class AiDirector
    {
        /// <summary>
        /// فاصل تقييم الشجرة لكل وحدة (ثانية).
        ///
        /// 0.5 مأخوذ من GDD §6.2 («يُختار السلوك الأعلى فائدة كل 0.5 ثانية»).
        /// **لماذا لا كل tick؟** لأن الكشف نفسه يعمل كل 0.5 ث والإمداد كل
        /// 10 ث. تقييم الشجرة 20 مرة أكثر من الكشف لا يُنتج معلومة جديدة،
        /// بل يُنتج رفرفة: قرارات تتناوب بلا سبب.
        /// </summary>
        public const float EvaluationIntervalSeconds = 0.5f;

        /// <summary>
        /// سقف الوحدات المُقيَّمة في دورة واحدة.
        ///
        /// 2000 = سقف GDD للمعركة. 2000 × 12 عقدة = 24,000 عقدة كل نصف
        /// ثانية، أي ~48,000 عقدة/ثانية — أقل من 1ms على معالج حديث.
        /// </summary>
        public const int MaxEvaluationsPerCycle = 2000;

        private readonly BattleSimulation _battle;
        private readonly DecisionLog _log;
        /// <summary>
        /// بلاك بورد **لكل وحدة**، لا واحد مشترك.
        ///
        /// **عطل حقيقي اكتُشف بالاختبار:** الإصدار الأول استخدم بلاك بورد
        /// واحدًا لكل الوحدات. النتيجة:
        ///   - عدّاد تهدئة «طلب الدعم» لعدّاد الوحدة #1 يمنع الوحدة #2 من
        ///     طلب الدعم لمدة 15 ثانية (المفتاح مشترك).
        ///   - `destEast`/`destNorth` تُكتب من الوحدة الأخيرة فقط، فتتشارك
        ///     كل الوحدات وجهة واحدة.
        /// الحل: بلاك بورد لكل وحدة. الذاكرة: 2000 × (~12 مفتاح) صغير
        /// جدًا، والمفاتيح تُضاف مرة واحدة فلا تخصيص في المسار الساخن.
        /// </summary>
        private readonly BtBlackboard[] _blackboards;

        private readonly IAiUnitView[] _adapters;
        private readonly BtContext _context;

        /// <summary>
        /// الوجهات المقصودة لكل وحدة (id → شرق، شمال).
        ///
        /// الشجرة لا تحرّك الوحدات، والحركة في طبقة أخرى. هذا الجدول هو
        /// **العقد** بينهما: الذكاء يكتب، والربط يقرأ.
        /// </summary>
        private readonly Dictionary<int, (float East, float North)> _destinations = new(64);

        private BtNode[] _trees;
        private int _treeCount;

        private float _lastEvaluationTime = -1f;
        private int _changesThisCycle;
        private int _evaluatedThisCycle;
        private int _stateHash;

        /// <summary>سجل القرارات (للعرض والتحليل).</summary>
        public DecisionLog Log => _log;

        /// <summary>هل الطبقة مفعّلة؟ (مفتاح اللعب من الـ Inspector).</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>عدد الوحدات التي غيّرت حالتها في آخر دورة.</summary>
        public int ChangesThisCycle => _changesThisCycle;

        /// <summary>عدد الوحدات المُقيَّمة في آخر دورة.</summary>
        public int EvaluatedThisCycle => _evaluatedThisCycle;

        /// <summary>
        /// بصمة حالة الذكاء: تُغيّر عند تبدّل قرارات. تُستخدم للتشخيص
        /// (هل الذكاء نشط؟) وفي اختبارات الحتمية.
        /// </summary>
        public int StateHash => _stateHash;

        /// <summary>ينشئ منسّقًا.</summary>
        public AiDirector(BattleSimulation battle, int logCapacity = 512)
        {
            _battle = battle ?? throw new ArgumentNullException(nameof(battle));
            _log = new DecisionLog(logCapacity);

            int count = Math.Max(1, battle.Units.Count);

            _adapters = new IAiUnitView[count];
            _blackboards = new BtBlackboard[count];

            for (int i = 0; i < count; i++)
                _blackboards[i] = new BtBlackboard();

            _context = new BtContext(default, _adapters, _blackboards[0]);
        }

        /// <summary>
        /// يقدّم الذكاء خطوة. يُستدعى من <c>CombatDirector.Advance</c>
        /// **قبل** كل tick — فتكون النيات جاهزة عند الاشتباك.
        /// </summary>
        public void Tick(float timeSeconds)
        {
            if (!Enabled || _battle.IsFinished) return;

            if (timeSeconds - _lastEvaluationTime < EvaluationIntervalSeconds) return;

            _lastEvaluationTime = timeSeconds;
            _changesThisCycle = 0;
            _evaluatedThisCycle = 0;

            IReadOnlyList<BattleUnit> units = _battle.Units;
            int count = Math.Min(units.Count, MaxEvaluationsPerCycle);

            EnsureTrees(count);

            // تحديث قائمة المُهايئات مرة واحدة (تُقرأ من الشجرة عبر AllUnits)
            // مُهايِئات قيمية (struct) تُكتب في مصفوفة الواجهة — صندوقة مرة
            // واحدة لكل وحدة لكل دورة، لا تخصيص صفوف. بديل: واجهة على الوحدة
            // مباشرة، لكن ذلك يُدخل UnityEngine في المحاكاة.
            for (int i = 0; i < count; i++)
                _adapters[i] = new BattleUnitAdapter(units[i]);

            // تقييم كل وحدة
            for (int i = 0; i < count; i++)
            {
                BattleUnit unit = units[i];

                if (unit.Combat.State == UnitState.Destroyed) continue;

                EvaluateUnit(unit, i, timeSeconds);
            }
        }

        /// <summary>يقيّم وحدة واحدة ويطبّق نتيجة الشجرة.</summary>
        private void EvaluateUnit(BattleUnit unit, int index, float timeSeconds)
        {
            _context.Prepare(_adapters[index], timeSeconds, EvaluationIntervalSeconds);

            // البلاك بورد الخاص بهذه الوحدة — لا مشترك مع غيرها.
            _context.UseBlackboard(_blackboards[index]);

            BtNode tree = _trees[index];

            BtStatus status = tree.Tick(_context);

            AiIntent intent = _context.Intent;

            if (intent.IsNone) return;

            _evaluatedThisCycle++;

            ApplyIntent(unit, intent, status);
        }

        /// <summary>
        /// يطبّق النية. كل مسار هنا إما يسجّل قرارًا (تغيّر حقيقي) أو لا يفعل
        /// شيئًا. **لا نسجّل كل نية**: 2000 وحدة × 2 قرار/ث = 4000 سطر/ث
        /// تُغرق السجل في ثوانٍ. نسجّل التغيّرات فقط.
        /// </summary>
        private void ApplyIntent(BattleUnit unit, in AiIntent intent, BtStatus status)
        {
            switch (intent.Kind)
            {
                case AiIntentKind.SetTarget:
                    if (unit.TargetUnitId != intent.TargetUnitId)
                    {
                        unit.TargetUnitId = intent.TargetUnitId;
                        Record(unit, intent);
                    }
                    break;

                case AiIntentKind.Hold:
                    // أوقف الحركة: امسح الوجهة المقصودة.
                    if (_destinations.Remove(unit.Id) || unit.IsMoving)
                    {
                        unit.IsMoving = false;
                        Record(unit, intent);
                    }
                    break;

                case AiIntentKind.Move:
                case AiIntentKind.AttackMove:
                case AiIntentKind.Retreat:
                {
                    var destination = (intent.DestinationEast, intent.DestinationNorth);

                    bool changed = !_destinations.TryGetValue(unit.Id, out var existing)
                                   || MathF.Abs(existing.East - destination.Item1) > 25f
                                   || MathF.Abs(existing.North - destination.Item2) > 25f;

                    _destinations[unit.Id] = destination;

                    if (changed)
                    {
                        unit.IsMoving = true;
                        Record(unit, intent);
                    }

                    break;
                }

                case AiIntentKind.CallSupport:
                    // يُسجّل دائمًا لكنه مقيَّد بعدّاد تهدئة في الشجرة (15 ث)
                    // فلا يُغرق السجل.
                    Record(unit, intent);

                    // ⚠️ كان هذا `break` وحده: النية تُكتب في السجل ولا تصل
                    //    إلى SupportSystem. النتيجة: الميزة معلنة في GDD
                    //    وموجودة في SupportSystem، لكن لا شيء يستدعيها في
                    //    التشغيل الفعلي — اختبارات SupportSystem تنجح لأنها
                    //    تستدعي RequestSupport مباشرة.
                    //
                    //    الآن: تُترجم النية إلى طلب قصف على موقع الهدف إن كان
                    //    الدعم مسجّلًا وكان الهدف معلومًا وحاضرًا في الميدان.
                    //    الطلب يمرّ بقيد _maxPending وبتأخير الاستجابة
                    //    فعليًا — لا نُنشئ مسارًا موازيًا.
                    TryExecuteSupport(unit, intent);
                    break;
            }

            _stateHash = (_stateHash * 397) ^ (int)intent.Kind ^ unit.Id;
        }

        /// <summary>يسجّل قرارًا ويحدّث البصمة.</summary>
        private void Record(BattleUnit unit, in AiIntent intent)
        {
            _changesThisCycle++;
            _log.Add(_context.TimeSeconds, unit.Id, unit.DisplayName,
                intent.Kind, intent.Reason);
        }

        /// <summary>
        /// يُترجم نية <see cref="AiIntentKind.CallSupport"/> إلى طلب قصف فعلي
        /// على موقع الهدف المحدد.
        ///
        /// **لماذا هنا؟** لأن <see cref="AiDirector"/> هو الطبقة الوحيدة التي
        /// تملك الوحدة (مع جانبها وموقعها) وتملك <see cref="BattleSimulation"/>
        /// (مالكة <see cref="SupportSystem"/>). إضفاء المنطق في الشجرة مستحيل:
        /// الشجرة لا ترى سوى <see cref="IAiUnitView"/> ولا تعرف إحداثيات العدو
        /// إلا عبر <c>TargetUnitId</c>.
        ///
        /// **شروط الصحة** (كلها لازمة، وإلا فالنية تبقى سطرًا في السجل):
        ///   1. الدعم مسجّل (سلاح مدفعية موجود) — وإلا <c>RequestSupport</c> تعيد false.
        ///   2. للوحدة هدف صالح (<c>TargetUnitId &gt; 0</c>).
        ///   3. الهدف ما زال حيًّا وحاضرًا في <see cref="BattleSimulation.Units"/>
        ///      — لا نقصف وحدة دُمِّرت بين دورتي تقييم.
        ///   4. الهدف من جانب معادٍ — حماية من خطأ في الشجرة يقصف الأصدقاء.
        ///
        /// **لا نتحقق من الرؤية:** مقصود (انظر <see cref="SupportSystem.Request"/>):
        /// القائد يقصف إحداثيات يعرفها ولو فقد الرؤية الآن.
        /// </summary>
        /// <returns>true إن قُبل الطلب.</returns>
        private bool TryExecuteSupport(BattleUnit unit, in AiIntent intent)
        {
            int targetId = intent.TargetUnitId;

            if (targetId <= 0) return false;

            BattleUnit target = null;

            IReadOnlyList<BattleUnit> all = _battle.Units;

            for (int i = 0; i < all.Count; i++)
            {
                BattleUnit candidate = all[i];

                if (candidate.Id != targetId) continue;

                target = candidate;
                break;
            }

            // الهدف مات أو خرج من الميدان بين التقييم والتنفيذ.
            if (target == null || target.Combat.Strength <= 0) return false;

            // لا نقصف الأصدقاء — حماية صريحة، لا اعتماد على صحة الشجرة.
            if (target.Side == unit.Side) return false;

            return _battle.RequestSupport(
                unit.Id, unit.Side, target.EastMeters, target.NorthMeters);
        }

        /// <summary>
        /// يقرأ الوجهة المقصودة لوحدة (لتستهلكها طبقة الربط).
        /// </summary>
        public bool TryGetIntendedDestination(int unitId, out float east, out float north)
        {
            if (_destinations.TryGetValue(unitId, out var destination))
            {
                east = destination.East;
                north = destination.North;
                return true;
            }

            east = 0f;
            north = 0f;
            return false;
        }

        /// <summary>يبني شجرة لكل وحدة (نصف يمين ونصف يسار للالتفاف).</summary>
        private void EnsureTrees(int count)
        {
            if (_trees != null && _treeCount >= count) return;

            _trees = new BtNode[count];
            _treeCount = count;


            for (int i = 0; i < count; i++)
            {
                // تبديل اتجاه الالتفاف حسب فهرس الوحدة يمنع اصطدام
                // الأجنحة ببعضها عند التفاف عدة وحدات في نفس الوقت.
                _trees[i] = UnitBehaviorTree.Build((i & 1) == 0 ? 1f : -1f);
            }
        }

        /// <summary>يعيد ضبط الطبقة بين المعارك.</summary>
        public void Reset()
        {
            _log.Clear();

            for (int i = 0; i < _blackboards.Length; i++)
                _blackboards[i].Clear();

            _destinations.Clear();
            _trees = null;
            _treeCount = 0;
            _lastEvaluationTime = -1f;
            _stateHash = 0;
            _changesThisCycle = 0;
        }

        /// <summary>تقرير نصي لسجل القرارات (للعرض والـ AAR).</summary>
        public string BuildReport(int maxLines = 20) => _log.BuildReport(maxLines);
    }
}
