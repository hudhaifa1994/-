using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Gameplay.Formations;
using MaN.Simulation.Advisor;
using MaN.Simulation.Ai;
using MaN.Simulation.Battle;
using MaN.Simulation.Combat;
using MaN.Simulation.Vision;
using UnityEngine;

namespace MaN.Gameplay.Battle
{
    /// <summary>
    /// **الجسر بين محرك المعركة (MaN.Simulation) واللعبة (MaN.Gameplay).**
    ///
    /// المسؤولية الوحيدة: ترجمة الحالة بين الطرفين كل tick:
    ///   - مواقع <see cref="CombatGroup"/> (Vector3) ← <see cref="BattleUnit.Position"/> (Position3).
    ///   - الحالة القتالية (خسائر/معنويات) ← حجم/لون الرمز في المشهد.
    ///
    /// **لماذا طبقة منفصلة عن <see cref="BattleSceneController"/>؟**
    ///   1. اختبارها ممكن بلا مشهد (بلا MonoBehaviour).
    ///   2. تبقى المحاكاة نظيفة من UnityEngine.
    ///   3. يمكن استبدال التمثيل الرقمي (مكعّبات) بأصول حقيقية بلا لمس منطق القتال.
    ///
    /// **ما لا تفعله هذه الطبقة:** لا تحسب قتالًا. كل الرياضيات في MaN.Simulation.
    /// </summary>
    public sealed class CombatDirector
    {
        private readonly BattleSimulation _battle;
        private readonly List<CombatGroup> _groups;
        private readonly Dictionary<string, BattleUnit> _unitByGroupId = new();

        private float _accumulatedTime;

        /// <summary>
        /// طبقة الذكاء التكتيكي (المرحلة 6). اختيارية: إن كانت <c>null</c>
        /// تعمل المعركة كما في المرحلة 5 (الوحدات تقاتل بلا مناورة).
        /// </summary>
        private AiDirector _ai;

        /// <summary>القائد العملياتي — يُنشأ للجانب المعادي فقط (خصم بشري).</summary>
        private CommanderAi _commander;

        /// <summary>
        /// معرّف سلاح المدفعية المستخدم للدعم الناري. يجب أن يطابق
        /// <c>WeaponSpec.Id</c> في <c>WeaponDatabase</c>.
        /// </summary>
        public const string ArtilleryWeaponId = "d-30";

        /// <summary>
        /// هل عُولجت تهيئة الدعم الناري؟ يمنع تكرار التسجيل عند كل
        /// <c>EnableAi</c> (وهو يُستدعى مرة لكل جانب). التسجيل المكرر
        /// يستبدل النظام ويمحو الطلبات المعلّقة.
        /// </summary>
        private bool _supportConfigured;

        private StrategyType _strategy = StrategyType.FullAssault;

        /// <summary>الزمن المتراكم للمعركة (للقائد والذكاء).</summary>
        private float _battleTime;

        /// <summary>الحدث: مجموعة تغيّرت حالتها (للتحديث البصري).</summary>
        public event Action<CombatGroup, BattleEvent> GroupStateChanged;

        /// <summary>الحدث: المعركة انتهت.</summary>
        public event Action<BattleOutcome, string> BattleEnded;

        public BattleSimulation Battle => _battle;

        /// <summary>منسّق الذكاء (null إن لم يُفعَّل).</summary>
        public AiDirector Ai => _ai;

        /// <summary>القائد المعادي (null إن لم يُنشأ).</summary>
        public CommanderAi Commander => _commander;

        /// <summary>هل الذكاء مفعّل؟</summary>
        public bool IsAiEnabled => _ai != null;

        /// <summary>آخر أمر عملياتي من القائد (للعرض).</summary>
        public string CommanderStatus => _commander == null
            ? "لا قائد"
            : $"استراتيجية: {ArabicStrategy(_strategy)} · آخر أمر: {_commander.LastOrder.Kind}";
        public bool IsFinished => _battle.IsFinished;
        public BattleOutcome Outcome => _battle.Outcome;

        /// <summary>عدد الأحداث المتراكمة التي لم تُقرأ (يُستخدم للـ HUD).</summary>
        public int PendingEventCount { get; private set; }

        public CombatDirector(IReadOnlyList<CombatGroup> groups, BattleSettings settings,
            Terrain terrain = null)
        {
            if (groups == null) throw new ArgumentNullException(nameof(groups));

            _groups = new List<CombatGroup>(groups);

            TerrainHeightField heightField = BuildHeightField(terrain);
            _battle = new BattleSimulation(settings ?? new BattleSettings(), heightField);

            _battle.EventRaised += OnBattleEvent;

            BindGroups();
        }

        /// <summary>
        /// يحوّل Unity Terrain إلى حقل ارتفاعات بسيط للمحاكاة.
        ///
        /// الدقة: شبكة 129×129 فوق مساحة التضاريس. لماذا 129؟ لأن LoS يحتاج
        /// حلاً أفضل من 1 خلية لكل متر (Terrain قد يكون 8كم)، وفي نفس الوقت
        /// 129×129 = 16,641 نقطة عينة — كافية لحجب الجبال وخفيفة الذاكرة (65KB).
        /// </summary>
        public static TerrainHeightField BuildHeightField(Terrain terrain, int resolution = 129)
        {
            if (terrain == null || terrain.terrainData == null)
                return null;

            TerrainData data = terrain.terrainData;
            Vector3 size = data.size;
            Vector3 origin = terrain.transform.position;

            resolution = Math.Max(2, resolution);

            float[] heights = new float[resolution * resolution];

            for (int z = 0; z < resolution; z++)
            {
                float northFraction = z / (float)(resolution - 1);

                for (int x = 0; x < resolution; x++)
                {
                    float eastFraction = x / (float)(resolution - 1);

                    float worldX = origin.x + eastFraction * size.x;
                    float worldZ = origin.z + northFraction * size.z;

                    heights[z * resolution + x] = terrain.SampleHeight(new Vector3(worldX, 0f, worldZ));
                }
            }

            return TerrainHeightField.FromArray(heights, resolution, resolution, size.x, size.z);
        }

        /// <summary>
        /// يربط كل <see cref="CombatGroup"/> بوحدة محاكاة.
        ///
        /// القوة: من <see cref="CombatGroup.Strength"/> (مجموع أفراد الفصيل).
        /// السلاح: لا توجد أسلحة مربوطة بالوحدات في المرحلة 4، لذا نستخدم
        /// بندقية قياسية إن لم يُمرَّر سلاح — وهذا مقصود: القتال يعمل، والقيم
        /// الحقيقية تأتي من عتاد الجيش في المرحلة 6.
        /// </summary>
        private void BindGroups()
        {
            int nextId = 1;

            foreach (CombatGroup group in _groups)
            {
                WeaponDefinition weapon = ResolveWeapon(group);

                int strength = Math.Max(1, group.Strength);

                var unit = new BattleUnit(
                    id: nextId++,
                    side: group.Side,
                    templateId: group.Id,
                    displayName: group.DisplayName,
                    primaryWeapon: weapon,
                    weaponCount: strength,
                    training: ResolveTraining(group),
                    visualRangeMeters: ResolveVisualRange(group),
                    movementType: group.Movement,
                    strength: strength,
                    morale: ResolveMorale(group),
                    cohesion: 0.9f,
                    armorMm: group.Role is UnitRole.Armor or UnitRole.Mechanized ? 120f : 0f,
                    isCommandElement: group.Echelon is EchelonType.Company or EchelonType.Battalion);

                unit.Position = new Position3(group.Body.Position.x, group.Body.Position.y,
                    group.Body.Position.z);

                _battle.AddUnit(unit);
                _unitByGroupId[group.Id] = unit;
            }
        }

        /// <summary>
        /// يبحث عن سلاح مناسب للدور في مستودع الأسلحة.
        /// </summary>
        private static WeaponDefinition ResolveWeapon(CombatGroup group)
        {
            // لا يملك CombatGroup سلاحًا في المرحلة 4 → نختار قالبًا حسب الدور
            // من مكتبة أسلحة المحرر (تُنشأ عبر MaN → Phase 2 → Create Weapon Database).
            // إن لم توجد، يعمل القتال بلا سلاح (لا خسائر) — سلوك آمن لا crash.
            string preferredId = group.Role switch
            {
                UnitRole.Armor => "t-72-gun",
                UnitRole.Artillery => "d-30",
                UnitRole.Mechanized => "rpk",
                _ => "ak-47"
            };

            return WeaponLibrary.Find(preferredId) ?? WeaponLibrary.Any();
        }

        private static TrainingLevel ResolveTraining(CombatGroup group)
        {
            // بلا بيانات تدريب في المرحلة 4: المنظم هو الافتراضي
            return group.Role switch
            {
                UnitRole.SpecialForces => TrainingLevel.Elite,
                UnitRole.Armor or UnitRole.Aviation => TrainingLevel.Veteran,
                _ => TrainingLevel.Regular
            };
        }

        private static float ResolveVisualRange(CombatGroup group) => group.Role switch
        {
            UnitRole.Recon => 3000f,
            UnitRole.Sniper => 2200f,
            UnitRole.Armor or UnitRole.Mechanized => 2000f,
            UnitRole.Aviation => 4000f,
            _ => 1500f
        };

        private static float ResolveMorale(CombatGroup group) => group.Role switch
        {
            UnitRole.SpecialForces => 95f,
            UnitRole.Armor => 85f,
            _ => 80f
        };

        // ── الحلقة ──

        /// <summary>
        /// يقدّم المعركة بزمن العالم الحقيقي (مع مضاعف التعجيل).
        /// يُستدعى من <c>Update</c> في المشهد.
        /// </summary>
        public void Advance(float deltaTime, float timeScale = 1f)
        {
            if (IsFinished || deltaTime <= 0f) return;

            _accumulatedTime += deltaTime * Mathf.Max(0f, timeScale);

            float tickSeconds = _battle.Settings.TickSeconds;

            // سقف 5 ticks/إطار (نفس قاعدة MovementSimulation) — يمنع «الموت اللحظي»
            // عند frame drop أو تعجيل عالٍ.
            int maxTicks = 5;

            while (_accumulatedTime >= tickSeconds && maxTicks-- > 0 && !IsFinished)
            {
                _accumulatedTime -= tickSeconds;
                _battleTime += tickSeconds;

                // الذكاء قبل كل tick: النية جاهزة حين يُنفَّذ الاشتباك.
                RunAi(_battleTime);

                _battle.Tick();
                SyncFromBattle();
            }
        }

        /// <summary>ينفّذ tick واحدًا يدويًا (للاختبار والأوامر الفورية).</summary>
        public void TickOnce()
        {
            if (IsFinished) return;

            _battleTime += _battle.Settings.TickSeconds;

            RunAi(_battleTime);

            _battle.Tick();
            SyncFromBattle();
        }

        /// <summary>
        /// يشغّل الذكاء: تتكتيك الوحدات + قرار القائد.
        /// </summary>
        private void RunAi(float timeSeconds)
        {
            if (_ai == null) return;

            _ai.Tick(timeSeconds);

            ApplyAiDestinations();

            RunCommander(timeSeconds);
        }

        /// <summary>
        /// يحوّل النيات الحركية من المحاكاة إلى أوامر حركة للمجموعات.
        ///
        /// هذا هو **الجسر** بين طبقة الذكاء (التي تعمل بالإحداثيات)
        /// وطبقة الحركة (التي تعمل بـ Vector3 و OrderDestination).
        /// </summary>
        private void ApplyAiDestinations()
        {
            for (int i = 0; i < _groups.Count; i++)
            {
                CombatGroup group = _groups[i];

                if (!_unitByGroupId.TryGetValue(group.Id, out BattleUnit unit)) continue;
                if (!_ai.TryGetIntendedDestination(unit.Id, out float east, out float north)) continue;

                // إطارات: شرق→x، شمال→z (نفس تحويل BindGroups العكسي).
                var target = new Vector3(east, group.Body.Position.y, north);

                // هامش 30م يمنع إعادة تعيين الوجهة كل تقييم.
                if ((target - group.OrderDestination).sqrMagnitude < 900f) continue;

                group.OrderDestination = target;
            }
        }

        /// <summary>
        /// يشغّل القائد العملياتي كل فاصل قرار (45 ث).
        /// </summary>
        private void RunCommander(float timeSeconds)
        {
            if (_commander == null) return;
            if (!_commander.ShouldDecide(timeSeconds)) return;

            OperationalPicture picture = BattleView.BuildFromBattle(
                _battle.Units, Affiliation.Hostile);

            OperationalOrder? order = _commander.Decide(picture, timeSeconds);

            if (order == null) return;

            ApplyOperationalOrder(order.Value);
        }

        /// <summary>يطبّق أمرًا عملياتيًا على مجموعات العدو.</summary>
        private void ApplyOperationalOrder(in OperationalOrder order)
        {
            switch (order.Kind)
            {
                case OrderKind.AttackAxis:
                    // نوجّه العدو نحو مركز قواتنا بزاوية المحور.
                    foreach (CombatGroup group in _groups)
                    {
                        if (group.Side != Affiliation.Hostile) continue;
                        if (group.Echelon != EchelonType.Battalion &&
                            group.Echelon != EchelonType.Company) continue;

                        float rad = order.AxisDegrees * Mathf.Deg2Rad;
                        var delta = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * 1500f;
                        group.OrderDestination = group.Body.Position + delta;
                    }
                    break;

                case OrderKind.MoveTo:
                case OrderKind.CommitReserve:
                    foreach (CombatGroup group in _groups)
                    {
                        if (group.Side != Affiliation.Hostile) continue;
                        if (group.Echelon != EchelonType.Battalion) continue;

                        group.OrderDestination = new Vector3(
                            order.EastMeters, group.Body.Position.y, order.NorthMeters);
                    }
                    break;

                case OrderKind.Withdraw:
                    foreach (CombatGroup group in _groups)
                    {
                        if (group.Side != Affiliation.Hostile) continue;
                        if (group.Echelon != EchelonType.Battalion &&
                            group.Echelon != EchelonType.Company) continue;

                        group.OrderDestination = new Vector3(
                            order.EastMeters, group.Body.Position.y, order.NorthMeters);
                    }
                    break;

                case OrderKind.HoldLine:
                    // الثبات: نُبقي الوجهة الحالية (لا أمر جديد).
                    break;
            }
        }

        /// <summary>
        /// يفعّل الذكاء للأطراف المعادية (الخصم المحوسب).
        /// </summary>
        /// <param name="strategy">استراتيجية العدو.</param>
        /// <param name="seed">بذرة (غير مستخدمة حاليًا — للحتمية المستقبلية).</param>
        public void EnableAi(StrategyType strategy = StrategyType.FullAssault, int seed = 202512)
        {
            EnableAi(strategy, Affiliation.Hostile, seed);
        }

        /// <summary>
        /// يفعّل الذكاء لجانب معيّن.
        /// </summary>
        public void EnableAi(StrategyType strategy, Affiliation side, int seed = 202512)
        {
            if (_ai == null)
                _ai = new AiDirector(_battle);

            _strategy = strategy;
            _commander = new CommanderAi(strategy, _ai.Log);

            // ── الدعم الناري ──
            //    ⚠️ عطل حقيقي اكتُشف بالتدقيق: SupportSystem مكتمل ومُختبَر
            //    (18 اختبارًا) لكن لا شيء في التشغيل يستدعي RegisterSupport.
            //    النتيجة: كل ضربة دعم في اللعبة الفعلية مستحيلة — الدعم
            //    معطّل دائمًا رغم أن النية CallSupport تُصدر وGDD يعِد بها.
            //
            //    هنا نوصله: عند أول تفعيل للذكاء نبحث عن سلاح المدفعية في
            //    مكتبة الأسلحة، ونُسجّل النظام. إن لم يوجد السلاح (مشروع بلا
            //    أصول) نتركه معطّلًا — لا نُخترع مدفعية من العدم.
            if (!_supportConfigured)
            {
                _supportConfigured = true;

                WeaponDefinition artillery = WeaponLibrary.Find(ArtilleryWeaponId);

                if (artillery != null)
                {
                    _battle.RegisterSupport(artillery);
                    Debug.Log($"[Support] الدعم الناري مفعّل — {artillery.DisplayName}");
                }
                else
                {
                    Debug.LogWarning(
                        $"[Support] لا يوجد سلاح '{ArtilleryWeaponId}' في المكتبة — " +
                        "الدعم الناري معطّل لهذه المعركة.");
                }
            }

            Debug.Log($"[AI] مفعّل — استراتيجية {ArabicStrategy(strategy)} · " +
                      $"جانب {side} · بذرة {seed}");
        }

        /// <summary>يعطّل الذكاء (تعود المعركة لسلوك المرحلة 5).</summary>
        public void DisableAi() => _ai = null;

        // ═══════════════════════ المستشار (المرحلة 7) ═══════════════════════

        private AdvisorService _advisor;

        /// <summary>اسم السيناريو المعروض (يُملأ من المشهد عند التهيئة).</summary>
        private string _scenarioName;

        /// <summary>خدمة المستشار (تُنشأ عند أول استشارة).</summary>
        public AdvisorService Advisor => _advisor;

        /// <summary>
        /// يفعّل المستشار المحلي.
        ///
        /// **ماذا لا تفعل هذه الدالة؟** لا تُحرّك وحدة ولا تُصدر أمرًا.
        /// تفعيل المستشار يعني فقط «صار بإمكان اللاعب طلب استشارة».
        /// التوصيات تصل عبر <see cref="LastConsultation"/>، واللاعب هو من
        /// يقرّر (ADR-041).
        /// </summary>
        public void EnableAdvisor(IAdvisorClient client = null)
        {
            // إن لم يُمرَّر مصدر، نستخدم المحلي. نُمرّر سجل القرارات إن
            // كان الذكاء مفعّلًا (فيسجّل المستشار استشاراته فيه مع بقية
            // قرارات المعركة) — دون إنشاء AiDirector من أجله: سجل واحد
            // مشترك أفضل من سجلين لا يقرأ أحدهما الآخر.
            if (client == null)
                client = new LocalAdvisorClient(new LocalAdvisor(_ai?.Log));

            _advisor = new AdvisorService(client);

            Debug.Log($"[Advisor] مفعّل — المصدر: {_advisor.Client.DisplayName}");
        }

        /// <summary>
        /// يُسجّل اسم السيناريو المعروض (يستخدمه المستشار في ملخصه).
        /// يُستدعى من <c>BattleSceneController</c> عند التهيئة.
        /// </summary>
        public void SetScenarioName(string displayName) => _scenarioName = displayName;

        /// <summary>آخر استشارة (null إن لم تُطلب بعد).</summary>
        public AdvisorConsultation LastConsultation { get; private set; }

        /// <summary>
        /// يطلب استشارة من المستشار عن وضع **جيش اللاعب**.
        ///
        /// **ما يُرسَل:** وحدات اللاعب + الأعداء **المرصودون فقط** بخط رؤية
        /// (ADR-039). لا تُرسَل حالة العدو الحقيقية.
        ///
        /// **ما يعود:** بيانات للعرض. **لا تُطبَّق تلقائيًا** — الاختيار
        /// والتأكيد على اللاعب، وهذا جوهر GDD §6.5.
        /// </summary>
        /// <param name="side">جانب اللاعب (Friendly افتراضيًا).</param>
        public AdvisorConsultation RequestAdvice(Affiliation side = Affiliation.Friendly)
        {
            // المستشار متاح حتى بلا تفعيل صريح — ليست هناك تكلفة في إنشاء
            // مستشار قواعدي، ولا سبب لإلزام المشهد باستدعاء EnableAdvisor.
            _advisor ??= new AdvisorService(new LocalAdvisorClient(new LocalAdvisor(_ai?.Log)));

            // نُهيّئ المُهايئات على شكل قائمة واجهة — نفس مصدر الذكاء،
            // فلا يرى المستشار ما لا يراه القائد الآلي.
            var units = new List<IAiUnitView>(_battle.Units.Count);

            for (int i = 0; i < _battle.Units.Count; i++)
                units.Add(new BattleUnitAdapter(_battle.Units[i]));

            // ملاحظة: المحاكاة لا تحمل مرجعًا إلى تعريف السيناريو؛
            // فتُستخدم تسمية ثابتة + استراتيجية العدو لوصف الموقف. عند
            // إضافة مرجع السيناريو إلى BattleSimulation (المرحلة 8+)
            // يُمرَّر هنا مباشرة — نقطة تغيير واحدة.
            AdvisorRequest request = AdvisorSnapshotBuilder.Build(
                units, side,
                "battle",
                string.IsNullOrEmpty(_scenarioName) ? "معركة" : _scenarioName,
                _battle.SimTimeSeconds);

            AdvisorConsultation result = _advisor.Consult(
                request, AdvisorSnapshotBuilder.UnitIdsOf(units, side));

            LastConsultation = result;

            if (!result.IsValid)
            {
                Debug.LogWarning($"[Advisor] استشارة مرفوضة: {result.FailureReason}");
                return result;
            }

            Debug.Log($"[Advisor] {result.Response.Summary}");

            return result;
        }

        /// <summary>الاسم العربي للاستراتيجية (للعرض).</summary>
        public static string ArabicStrategy(StrategyType strategy) => strategy switch
        {
            StrategyType.FullAssault => "هجوم شامل",
            StrategyType.DefenseInDepth => "دفاع متعمق",
            StrategyType.Envelopment => "تطويق",
            StrategyType.Pincer => "كمّاشة",
            StrategyType.Attrition => "استنزاف",
            StrategyType.Ambush => "كمين",
            StrategyType.CenterBreakthrough => "اختراق المركز",
            StrategyType.ElasticDefense => "دفاع مرن",
            _ => strategy.ToString()
        };

        /// <summary>
        /// ينقل الحالة من المحاكاة إلى الكائنات المرئية.
        /// </summary>
        private void SyncFromBattle()
        {
            for (int i = 0; i < _groups.Count; i++)
            {
                CombatGroup group = _groups[i];

                if (!_unitByGroupId.TryGetValue(group.Id, out BattleUnit unit)) continue;

                // المحاكاة لا تُحرّك الوحدات في هذه المرحلة (الحركة نظام منفصل)،
                // لذا نُحدّث الاتجاه المعاكس: موقع المجموعة → المحاكاة.
                Vector3 position = group.Body.Position;
                unit.Position = new Position3(position.x, position.y, position.z);
                unit.IsMoving = group.IsMoving;
            }
        }

        private void OnBattleEvent(BattleEvent e)
        {
            PendingEventCount++;

            if (e.Kind == BattleEventKind.BattleEnded)
                BattleEnded?.Invoke((BattleOutcome)(int)e.Value, _battle.OutcomeReason);

            if (e.UnitId < 0) return;

            foreach (CombatGroup group in _groups)
            {
                if (!_unitByGroupId.TryGetValue(group.Id, out BattleUnit unit)) continue;
                if (unit.Id != e.UnitId) continue;

                GroupStateChanged?.Invoke(group, e);
                break;
            }
        }

        /// <summary>حالة الوحدة المرتبطة بمجموعة (أو null).</summary>
        public BattleUnit UnitOf(CombatGroup group)
        {
            return group != null && _unitByGroupId.TryGetValue(group.Id, out BattleUnit unit)
                ? unit
                : null;
        }

        /// <summary>ملخص المعركة لـ HUD.</summary>
        public BattleSummary Summary => _battle.Summarize();

        /// <summary>سطر عربي موجز للـ HUD.</summary>
        public string StatusLine => _battle.SummarizeArabic();

        /// <summary>
        /// يقطع الإمداد عن مجموعة (من واجهة اللاعب أو حدث سيناريو).
        /// </summary>
        public void SetGroupSupply(CombatGroup group, bool cutOff)
        {
            if (group == null) return;
            if (!_unitByGroupId.TryGetValue(group.Id, out BattleUnit unit)) return;

            _battle.SetOutOfSupply(unit.Id, cutOff);
        }

        /// <summary>هل المجموعة منقطعة الإمداد؟</summary>
        public bool IsGroupOutOfSupply(CombatGroup group) =>
            group != null && _unitByGroupId.TryGetValue(group.Id, out BattleUnit unit) &&
            _battle.IsOutOfSupply(unit.Id);

        // ── تجميع التشكيلات (فصيل ← سرية ← كتيبة) ──

        /// <summary>
        /// حالة تشكيل بجانب معيّن ومستوى قيادي.
        ///
        /// **الافتراضي `Brigade` = كل المستويات** لأن المجموعات المولَّدة في المشهد
        /// هي فصائل (`CombatGroup.Echelon == Platoon`) وليس لها آباء كاملون في
        /// الوقت الراهن؛ طلب `Company` كان سيُرجع قائمة فارغة. مرّر مستوى أدق
        /// عند توفر الشجرة الكاملة (المرحلة 6).
        /// </summary>
        public TeamStateAggregator.TeamState AggregateSide(Affiliation side,
            EchelonType echelon = EchelonType.Brigade)
        {
            var units = new List<BattleUnit>();

            for (int i = 0; i < _groups.Count; i++)
            {
                CombatGroup group = _groups[i];

                if (group.Side != side) continue;

                // Brigade = «كل المستويات» (تجميع كلي)؛ ما دونه = فلترة دقيقة على المستوى
                if (echelon != EchelonType.Brigade && group.Echelon != echelon) continue;
                if (!_unitByGroupId.TryGetValue(group.Id, out BattleUnit unit)) continue;

                units.Add(unit);
            }

            string name = (side, echelon) switch
            {
                (Affiliation.Friendly, EchelonType.Brigade) => "قوات الميدان",
                (Affiliation.Hostile, EchelonType.Brigade) => "قوات العدو",
                (Affiliation.Friendly, _) => "سرايا/كتيبة الميدان",
                (Affiliation.Hostile, _) => "سرايا/كتيبة العدو",
                _ => "تشكيل"
            };

            return TeamStateAggregator.Aggregate(units, name);
        }

        /// <summary>
        /// حالة تشكيل مجموعة فرعية (مثلاً سرية محددة: كل فصائلها).
        /// </summary>
        public TeamStateAggregator.TeamState AggregateGroup(CombatGroup parent)
        {
            if (parent == null)
                return TeamStateAggregator.Aggregate(new List<BattleUnit>(), "بلا تشكيل");

            var units = new List<BattleUnit>();

            if (_unitByGroupId.TryGetValue(parent.Id, out BattleUnit parentUnit))
                units.Add(parentUnit);

            foreach (CombatGroup child in parent.Children)
            {
                if (_unitByGroupId.TryGetValue(child.Id, out BattleUnit childUnit))
                    units.Add(childUnit);
            }

            return TeamStateAggregator.Aggregate(units, parent.DisplayName);
        }

        /// <summary>
        /// تقرير عربي كامل عن الميدان (للتقارير و AAR).
        /// </summary>
        public string BuildFieldReport()
        {
            var sb = new System.Text.StringBuilder(512);

            sb.AppendLine($"الميدان — {_battle.SimTimeSeconds:F0} ثانية محاكاة، {_battle.TicksExecuted} tick");
            sb.AppendLine(TeamStateAggregator.BuildReport(AggregateSide(Affiliation.Friendly)));
            sb.AppendLine(TeamStateAggregator.BuildReport(AggregateSide(Affiliation.Hostile)));
            sb.Append($"الحصيلة: {_battle.OutcomeReason}");

            return sb.ToString();
        }
    }
}
