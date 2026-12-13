using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Combat;
using MaN.Simulation.Command;
using MaN.Simulation.Core;
using MaN.Simulation.Logistics;
using MaN.Simulation.Vision;

namespace MaN.Simulation.Battle
{
    /// <summary>
    /// إعدادات المعركة القابلة للضبط (تُقرأ مرة واحدة عند الإنشاء).
    /// كل القيم المُعايرة هنا كأسماء ثوابت — لا «أرقام سحرية» في الحلقة.
    /// </summary>
    public sealed class BattleSettings
    {
        /// <summary>تردد الـ tick (Hz). 20Hz = 50ms.</summary>
        public int TickRateHz { get; init; } = 20;

        /// <summary>فاصل تحديث الكشف الكامل (ث) — LoS لكل خلية مكلف.</summary>
        public float DetectionIntervalSeconds { get; init; } = 0.5f;

        /// <summary>فاصل إعادة تقييم القيادة (ث).</summary>
        public float CommandIntervalSeconds { get; init; } = 2f;

        /// <summary>فاصل مراجعة مخزون الإمداد (ث).</summary>
        public float SupplyIntervalSeconds { get; init; } = 10f;

        /// <summary>فاصل تدهور المعنويات (ث) — لا يحتاج كل tick.</summary>
        public float MoraleIntervalSeconds { get; init; } = 0.5f;

        /// <summary>معامل الرؤية البيئي (1 = صافٍ، 0.3 = عاصفة رملية).</summary>
        public float VisibilityFactor { get; init; } = 1f;

        /// <summary>بذرة العشوائية الحتمية.</summary>
        public ulong Seed { get; init; } = 12345UL;

        /// <summary>هل تُحتسب التعزيزات/الإخلاء؟</summary>
        public bool EnableMedical { get; init; } = true;

        /// <summary>هل يحدث كشف «عبر الجبال»؟ (يُفعّل LoS بالكامل)</summary>
        public bool EnableLineOfSight { get; init; } = true;

        /// <summary>سقف وحدات لكل معركة (حماية من التباطؤ).</summary>
        public int MaxUnits { get; init; } = 2000;

        public BattleSettings() { }

        /// <summary>زمن الـ tick بالمللي ثانية (50 عند 20Hz).</summary>
        public int TickMilliseconds => 1000 / Math.Max(1, TickRateHz);

        /// <summary>زمن الـ tick بالثواني (0.05 عند 20Hz).</summary>
        public float TickSeconds => 1f / Math.Max(1, TickRateHz);
    }

    /// <summary>
    /// **محرك المعركة الرئيسي** — قلب المرحلة 5.
    ///
    /// مسؤولياته:
    ///   1. حلقة 20Hz حتمية بخطوات ثابتة (لا يعتمد على frame rate).
    ///   2. ستة أنظمة مرتبة: كشف ← قيادة ← اشتباك ← خسائر ← إمداد ← معنويات.
    ///   3. كشف النتيجة النهائية (انتصار/انسحاب/شلل) عبر <see cref="BattleOutcome"/>.
    ///   4. لا يعرف شيئًا عن Unity: لا GameObject، لا Vector3، لا Update().
    ///
    /// **لماذا هذا الترتيب؟** الكشف أولًا (يحدد من يرى من)، ثم القيادة (تُعدّل الدقة)،
    /// ثم الاشتباك (يستخدم المخرجات السابقتين)، ثم الخسائر (تُحدّث القوة)، ثم
    /// الإمداد (يُحدّث الذخيرة)، ثم المعنويات (تقرأ كل شيء أعلاه). عكس الترتيب
    /// يخلق «تعليقًا» حيث تقاتل وحدة ميتة.
    /// </summary>
    public sealed class BattleSimulation
    {
        // ── الحالة ──

        private readonly List<BattleUnit> _units = new();
        private readonly BattleSettings _settings;
        private readonly TerrainHeightField _terrain;
        private readonly Dictionary<int, BattleUnit> _unitById = new();
        private readonly List<BattleUnit> _activeScratch = new();

        /// <summary>الحالة القتالية السابقة لكل وحدة (لكشف «سقطت الآن»).</summary>
        private readonly Dictionary<int, CombatState.UnitState> _previousStates = new();

        /// <summary>
        /// تراكم الإصابات الكسرية لكل هدف.
        /// لماذا؟ لأن الإصابات المتوقعة كسرية (0.07 إصابة/tick)؛ تطبيق Ceiling كل tick
        /// سيقتل جيشًا كاملًا في ثوانٍ.
        /// </summary>
        private readonly Dictionary<int, float> _casualtyAccumulator = new();

        /// <summary>الوحدات المقطوعة الإمداد (تُدار من طبقة الجيش/المنطقة).</summary>
        private readonly HashSet<int> _outOfSupply = new();

        /// <summary>
        /// نافذة بقاء «أطلق نارًا حديثًا» بالثواني (2 ثانية = 4 دورات كشف عند 0.5 ث).
        ///
        /// لماذا موجودة؟ لأن <see cref="BattleUnit.IsFiring"/> علم **لحظي** يُصفَّر كل tick،
        /// بينما الكشف يعمل كل 0.5 ث. بلا نافذة زمنية، يقرأ الكشف العلم بعد تصفيره دائمًا
        /// فيرى كل الأهداف صامتة، فيفقد الأثر الصوتي أثره تمامًا (اكتُشف هذا في المراجعة).
        /// </summary>
        private const float FiredRecentlyWindowSeconds = 2f;

        /// <summary>مفاتيح مؤقتة لتحويل الإصابات (تفادي تخصيص في كل tick).</summary>
        private readonly List<int> _casualtyKeysScratch = new();

        private DeterministicRandom _random;

        // ── العدّادات ──

        private float _detectionAccumulator;
        private float _commandAccumulator;
        private float _supplyAccumulator;
        private float _moraleAccumulator;

        private int _friendlyInitial;
        private int _hostileInitial;

        // ── إحصاءات (للـ AAR والتقارير) ──

        /// <summary>إجمالي خسائر قوات الميدان (أفراد).</summary>
        public int TotalFriendlyCasualties { get; private set; }

        /// <summary>إجمالي خسائر العدو (أفراد).</summary>
        public int TotalHostileCasualties { get; private set; }

        /// <summary>عدد وحدات الميدان التي انسحبت.</summary>
        public int FriendlyRouted { get; private set; }

        /// <summary>عدد وحدات العدو التي انسحبت.</summary>
        public int HostileRouted { get; private set; }

        /// <summary>عدد الـ ticks المنفّذة (مقياس تقدّم المحاكاة).</summary>
        public int TicksExecuted { get; private set; }

        /// <summary>الزمن المحاكائي المنقضي بالثواني.</summary>
        public float SimTimeSeconds { get; private set; }

        /// <summary>النتيجة (Null = ما زالت جارية).</summary>
        public BattleOutcome Outcome { get; private set; } = BattleOutcome.InProgress;

        /// <summary>هل انتهت المعركة؟</summary>
        public bool IsFinished => Outcome != BattleOutcome.InProgress;

        /// <summary>سبب الانتهاء بالعربية (للتقارير).</summary>
        public string OutcomeReason { get; private set; } = string.Empty;

        /// <summary>أحداث المعركة (تُستهلك من الواجهة والقارئ).</summary>
        public event Action<BattleEvent> EventRaised;

        /// <summary>كل وحدات المعركة (للقراءة فقط — لا تُعدّل من الخارج).</summary>
        public IReadOnlyList<BattleUnit> Units => _units;

        /// <summary>إعدادات المعركة السارية.</summary>
        public BattleSettings Settings => _settings;

        /// <summary>حقل الارتفاعات المستخدم في الكشف (قد يكون null = مستوى).</summary>
        public TerrainHeightField Terrain => _terrain;

        /// <summary>تسلسل حتمي للـ Replay (يُستخرج عند كل tick).</summary>
        public ulong RandomState => _random.State;

        // ── الإنشاء ──

        /// <summary>
        /// ينشئ محاكاة بلا وحدات (تُضاف بـ <see cref="AddUnit"/>).
        /// </summary>
        public BattleSimulation(BattleSettings settings, TerrainHeightField terrain = null)
        {
            _settings = settings ?? new BattleSettings();
            _terrain = terrain;
            _random = new DeterministicRandom(_settings.Seed);
        }

        /// <summary>يضيف وحدة. يعيد false إذا تجاوز السقف.</summary>
        public bool AddUnit(BattleUnit unit)
        {
            if (unit == null) throw new ArgumentNullException(nameof(unit));

            if (_units.Count >= _settings.MaxUnits) return false;
            if (_unitById.ContainsKey(unit.Id)) return false;

            _units.Add(unit);
            _unitById[unit.Id] = unit;
            _previousStates[unit.Id] = unit.Combat.State;

            if (unit.Side == Affiliation.Friendly) _friendlyInitial += unit.Combat.InitialStrength;
            else if (unit.Side == Affiliation.Hostile) _hostileInitial += unit.Combat.InitialStrength;

            return true;
        }

        /// <summary>
        /// ينشئ وحدة من قالب تصميم (المسار الشائع: قارئ السيناريو → محاكاة).
        /// </summary>
        public BattleUnit CreateUnitFromTemplate(
            int id, Affiliation side, UnitTemplate template,
            float eastMeters, float northMeters, int strengthOverride = -1)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));

            WeaponLoad primary = ChoosePrimaryWeapon(template);
            int strength = strengthOverride > 0 ? strengthOverride : EstimateStrength(template, primary);
            int weaponCount = primary != null
                ? Math.Max(1, (int)Math.Round(primary.EffectiveCount))
                : 0;

            var unit = new BattleUnit(
                id,
                side,
                template.Id,
                template.DisplayName,
                primary?.Weapon,
                weaponCount,
                template.Training,
                template.VisualRangeMeters,
                template.MovementType,
                strength,
                template.BaseMorale,
                template.BaseCohesion,
                armorMm: 0f,
                isCommandElement: template.Id != null && template.Id.Contains("command"));

            unit.Position = new Position3(eastMeters, 0f, northMeters);

            if (primary != null)
            {
                unit.Combat.AmmoRatio = primary.AmmoRatio;
            }

            AddUnit(unit);
            return unit;
        }

        private static WeaponLoad ChoosePrimaryWeapon(UnitTemplate template)
        {
            if (template.Weapons == null || template.Weapons.Count == 0) return null;

            // «الأساسي» = أعلى حاصل ضرر × عدد (يحدد ناتج القتل الفعلي)
            WeaponLoad best = null;
            float bestScore = -1f;

            for (int i = 0; i < template.Weapons.Count; i++)
            {
                WeaponLoad load = template.Weapons[i];

                if (load?.Weapon == null || load.Count <= 0) continue;

                float score = load.Weapon.BaseDamage * load.EffectiveCount
                              * Math.Max(0.1f, load.Weapon.BaseHitProbability);

                if (score > bestScore) { bestScore = score; best = load; }
            }

            return best;
        }

        private static int EstimateStrength(UnitTemplate template, WeaponLoad primary)
        {
            // المشاة: عدد الأسلحة فردية. المركبات: طاقم ~3.
            if (primary == null) return 12;

            int crew = template.MovementType is MovementType.Foot ? 1 : 3;
            return Math.Max(4, (int)Math.Round(primary.EffectiveCount) * crew);
        }

        // ── الحلقة ──

        /// <summary>
        /// ينفّذ tick واحدًا. الوقت **ثابت** — لا يُمرر deltaTime من الخارج
        /// (هذا شرط الحتمية: 1000 tick يجب أن تُنتج نفس النتيجة على أي جهاز).
        /// </summary>
        public void Tick()
        {
            if (IsFinished) return;

            float dt = _settings.TickSeconds;
            SimTimeSeconds += dt;
            TicksExecuted++;

            _detectionAccumulator += dt;
            _commandAccumulator += dt;
            _supplyAccumulator += dt;
            _moraleAccumulator += dt;

            bool runDetection = _detectionAccumulator >= _settings.DetectionIntervalSeconds;
            bool runCommand = _commandAccumulator >= _settings.CommandIntervalSeconds;
            bool runSupply = _supplyAccumulator >= _settings.SupplyIntervalSeconds;
            bool runMorale = _moraleAccumulator >= _settings.MoraleIntervalSeconds;

            if (runDetection) _detectionAccumulator = 0f;
            if (runCommand) _commandAccumulator = 0f;
            if (runSupply) _supplyAccumulator = 0f;
            if (runMorale) _moraleAccumulator = 0f;

            // ── 1. الكشف ──
            if (runDetection)
                RunDetection();

            // ── 2. الاشتباك (كل tick — النيران مستمرة) ──
            RunEngagements(dt);

            // ── 3. الخسائر والتصنيف ──
            RunCasualtyResolution();

            // ── 4. الإمداد ──
            if (runSupply)
                RunSupply(dt);

            // ── 5. المعنويات ──
            if (runMorale)
                RunMorale(dt);

            // ── 6. تقييم النتيجة ──
            EvaluateOutcome();
        }

        /// <summary>ينفّذ عدة ticks (للتسريع الزمني في الواجهة).</summary>
        public void TickMany(int ticks)
        {
            for (int i = 0; i < ticks && !IsFinished; i++)
                Tick();
        }

        // ── النظام 1: الكشف ──

        private void RunDetection()
        {
            _activeScratch.Clear();

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];
                if (unit.IsActive) _activeScratch.Add(unit);
                unit.HasLineOfSightToTarget = false;
                unit.TargetConfidence = 0f;
            }

            for (int i = 0; i < _activeScratch.Count; i++)
            {
                BattleUnit observer = _activeScratch[i];
                float range = DetectionSystem.EffectiveRange(observer.VisualRangeMeters, _settings.VisibilityFactor);
                float bestScore = -1f;
                BattleUnit bestTarget = null;
                float bestConfidence = 0f;

                for (int j = 0; j < _activeScratch.Count; j++)
                {
                    BattleUnit candidate = _activeScratch[j];

                    if (candidate.Side == observer.Side || candidate.Id == observer.Id) continue;

                    // الوحدة المنسحبة لم تعد تهديدًا ولا هدفًا (المطاردة قرار لاحق، ليس ملاحقة قتل)
                    if (!candidate.IsActive) continue;

                    float distance = observer.DistanceTo(candidate);

                    // «يُطلق نارًا» = أطلق خلال النافذة الصوتية، لا في هذه الـ tick بالذات
                    bool firing = candidate.FiredRecentlySeconds > 0f || candidate.IsFiring;

                    if (distance > range && !firing) continue;

                    bool hasLos = true;

                    if (_settings.EnableLineOfSight && _terrain != null && !_terrain.IsEmpty)
                    {
                        hasLos = LineOfSight.IsVisible(_terrain,
                            observer.EastMeters, observer.NorthMeters, 1.7f,
                            candidate.EastMeters, candidate.NorthMeters, 1.2f);
                    }

                    float confidence = DetectionSystem.EvaluateDetection(
                        distance, range, hasLos, firing, candidate.IsCamouflaged);

                    if (confidence <= 0f) continue;

                    // الأولوية: الأقرب والأعلى ثقة والأخطر
                    float threat = ThreatScore(candidate);
                    float score = confidence * 1000f / Math.Max(1f, distance) + threat * 0.01f;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestTarget = candidate;
                        bestConfidence = confidence;
                    }
                }

                if (bestTarget != null)
                {
                    observer.TargetUnitId = bestTarget.Id;
                    observer.HasLineOfSightToTarget = true;
                    observer.TargetConfidence = bestConfidence;
                }
                else
                {
                    observer.TargetUnitId = -1;
                    observer.TargetConfidence = 0f;
                }
            }
        }

        /// <summary>درجة خطورة هدف (يفضّل أسلحة ثقيلة/قريبة).</summary>
        private static float ThreatScore(BattleUnit unit)
        {
            float weapon = unit.PrimaryWeapon != null
                ? unit.PrimaryWeapon.BaseDamage * unit.PrimaryWeapon.RoundsPerMinute
                : 1f;

            return weapon * (unit.Combat.Strength / 100f);
        }

        // ── النظام 2: الاشتباك ──

        /// <summary>
        /// **الاشتباكات — بمرحلتين.**
        ///
        /// لماذا مرحلتان؟ لأن التطبيق التسلسلي المباشر يعطي **ميزة الضربة الأولى**:
        /// الجانب الذي تُعالَج وحداته أولًا يقتل قبل أن يردّ الخصم، فيفوز دائمًا
        /// حتى في اشتباك متساوٍ تمامًا. (اكتُشف هذا في محاكاة التحقق: 10 ضد 10
        /// متساويين انتهت بجانب واحد صفر خسائر.)
        ///
        /// الحل: نحسب كل نيران الـ tick ضد **صورة لحظية** من القوة، ثم نُطبّق
        /// النتائج مجتمعة. هذا يجعل الـ tick متماثلًا (symmetric) وحتميًا.
        /// </summary>
        private void RunEngagements(float dt)
        {
            _engagementBuffer.Clear();

            // ── المرحلة أ: حساب النيران ضد الصورة اللحظية ──
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit attacker = _units[i];

                attacker.IsFiring = false;

                if (!attacker.IsActive || attacker.PrimaryWeapon == null) continue;
                if (attacker.TargetUnitId < 0) continue;
                if (!_unitById.TryGetValue(attacker.TargetUnitId, out BattleUnit target)) continue;
                if (!target.IsActive) continue;

                float distance = attacker.DistanceTo(target);

                if (distance > attacker.PrimaryWeapon.MaximumRangeMeters) continue;

                Engagement.ResolveResult result = Engagement.ResolveTick(
                    attacker.PrimaryWeapon,
                    attacker.WeaponCount,
                    distance,
                    attacker.Combat,
                    target.Combat,
                    attacker.Training,
                    ComputeAccuracyMultiplier(attacker),
                    target.IsMoving,
                    target.ArmorMm,
                    dt);

                if (!result.InRange || result.RoundsUsed <= 0f) continue;

                attacker.IsFiring = true;

                // أثر صوتي مستمر: يُقرأ في دورة الكشف التالية (التي تسبق الاشتباك في الـ tick).
                // بلا هذا العلم كان الإطلاق لا يُكشف أبدًا صوتيًا: RunEngagements يصفّر
                // IsFiring في بداية كل tick، فبحلول tick الكشف التالي يكون قد عاد false.
                attacker.FiredRecentlySeconds = FiredRecentlyWindowSeconds;

                _engagementBuffer.Add(new PendingFire(attacker, target, result));

                // استهلاك الذخيرة يجري فورًا: لا يعتمد على نتيجة الخصم
                float capacity = attacker.PrimaryWeapon.MagazineSize
                                 * Math.Max(1, attacker.WeaponCount)
                                 * Engagement.MagazinesCarriedPerRifle;

                attacker.Combat.AmmoRatio = SupplyModel.ConsumeAmmo(
                    attacker.Combat.AmmoRatio, result.RoundsUsed, capacity);
            }

            // ── المرحلة ب: تطبيق النتائج مجتمعة ──
            for (int i = 0; i < _engagementBuffer.Count; i++)
            {
                PendingFire fire = _engagementBuffer[i];

                AccumulateAttrition(fire.Target, fire.Result.ExpectedCasualties);

                if (fire.Result.SuppressionApplied > 0f)
                {
                    fire.Target.Combat.AddSuppression(fire.Result.SuppressionApplied);
                    _underFireThisTick.Add(fire.Target.Id);
                    RaiseEvent(BattleEventKind.Suppressed, fire.Target, fire.Result.SuppressionApplied);
                }
            }

            _engagementBuffer.Clear();

            // ── المرحلة ج: تحويل الإصابات المتراكمة إلى أعداد صحيحة ──
            //    لماذا في مرحلة منفصلة؟ لأن التنفيذ داخل حلقة المرحلة (ب) كان يمنح
            //    الجانب المُعالَج أولًا أسبقية في تجاوز عتبة «إصابة كاملة» — انحياز
            //    تراكمي صغير لكنه يقلب اشتباكًا متساويًا. الآن يتحقق الجميع في نفس اللحظة.
            RealizeCasualties();

            // ── المرحلة د: تدهور التثبيت + نافذة الأثر الصوتي — كل tick لكل الوحدات ──
            //    كان هذا غائبًا في المسودة الأولى، فظل التثبيت يتصاعد بلا سقف
            //    حتى وصل كل شيء إلى 100 وانهارت كل وحدة بالتثبيت وحدها.
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];

                if (unit.Combat.State == CombatState.UnitState.Destroyed) continue;

                bool receivingFire = unit.Combat.Suppression > 0f && _underFireThisTick.Contains(unit.Id);
                unit.Combat.Decay(dt, receivingFire);

                // نافذة «أطلق نارًا حديثًا» لصالح الكشف الصوتي (انظر FiredRecentlySeconds)
                if (unit.FiredRecentlySeconds > 0f)
                {
                    unit.FiredRecentlySeconds -= dt;

                    if (unit.FiredRecentlySeconds <= 0f)
                    {
                        unit.FiredRecentlySeconds = 0f;
                        unit.IsFiring = false;
                    }
                }
            }

            _underFireThisTick.Clear();
        }

        /// <summary>نيران مُعلَّقة في المرحلة الأولى من الـ tick.</summary>
        private readonly struct PendingFire
        {
            public readonly BattleUnit Attacker;
            public readonly BattleUnit Target;
            /// <summary>نتيجة الاشتباك المحسوبة في المرحلة الأولى.</summary>
            public readonly Engagement.ResolveResult Result;

            /// <summary>ينشئ نيرانًا مُعلّقة.</summary>
            public PendingFire(BattleUnit attacker, BattleUnit target, Engagement.ResolveResult result)
            {
                Attacker = attacker;
                Target = target;
                Result = result;
            }
        }

        private readonly List<PendingFire> _engagementBuffer = new();

        /// <summary>من تلقّى نيرانًا هذا الـ tick (لتغذية تدهور التثبيت).</summary>
        private readonly HashSet<int> _underFireThisTick = new();

        /// <summary>
        /// يضيف الإصابات المتوقعة إلى متراكم الهدف (بلا تطبيق).
        /// انظر <see cref="RealizeCasualties"/> لسبب الفصل.
        /// </summary>
        private void AccumulateAttrition(BattleUnit target, float expectedCasualties)
        {
            if (expectedCasualties <= 0f) return;

            _casualtyAccumulator.TryGetValue(target.Id, out float accumulated);
            _casualtyAccumulator[target.Id] = accumulated + expectedCasualties;
        }

        /// <summary>
        /// يحوّل كل متراكم ≥ 1 إلى إصابات فعلية، ويُبقي الكسر للـ tick التالي.
        ///
        /// **لماذا التراكم أصلًا؟** الإصابات المتوقعة كسرية (0.004 إصابة/tick).
        /// تطبيق Ceiling كل tick سيقتل جيشًا كاملًا في ثوانٍ، والتقريب لأسفل
        /// سيُلغي أي خسارة نهائيًا. التراكم هو الحل الصحيح الوحيد.
        ///
        /// **ولماذا مرحلة منفصلة عن الحساب؟** لتفادي انحياز ترتيب التنفيذ
        /// (انظر تعليق المرحلة ج في <see cref="RunEngagements"/>).
        /// </summary>
        private void RealizeCasualties()
        {
            if (_casualtyAccumulator.Count == 0) return;

            // نسخة من المفاتيح: نعدّل قيم القاموس أثناء المرور (لا يجوز تعديله مباشرة
            // داخل foreach — يرمي InvalidOperationException).
            _casualtyKeysScratch.Clear();

            foreach (KeyValuePair<int, float> entry in _casualtyAccumulator)
            {
                if (entry.Value >= 1f) _casualtyKeysScratch.Add(entry.Key);
            }

            for (int i = 0; i < _casualtyKeysScratch.Count; i++)
            {
                int targetId = _casualtyKeysScratch[i];
                float accumulated = _casualtyAccumulator[targetId];

                if (!_unitById.TryGetValue(targetId, out BattleUnit target)) continue;

                int whole = (int)accumulated;
                _casualtyAccumulator[targetId] = accumulated - whole;

                int lost = target.Combat.ApplyCasualties(whole);

                if (lost <= 0) continue;

                if (target.Side == Affiliation.Friendly) TotalFriendlyCasualties += lost;
                else if (target.Side == Affiliation.Hostile) TotalHostileCasualties += lost;

                RaiseEvent(BattleEventKind.Casualties, target, lost);
            }
        }

        /// <summary>
        /// معامل دقة شامل: القيادة × البيئة × الذخيرة.
        /// (المعنويات تُمرّر داخل Ballistics عبر trainingFactor × MoraleModel).
        /// </summary>
        private float ComputeAccuracyMultiplier(BattleUnit attacker)
        {
            float ammunition = SupplyModel.AmmoEffectiveness(attacker.Combat.AmmoRatio);
            if (ammunition <= 0f) return 0f;

            return _settings.VisibilityFactor * ammunition;
        }

        // ── النظام 3: الخسائر والانهيار ──

        private void RunCasualtyResolution()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];
                CombatState.UnitState before = _previousStates[unit.Id];

                unit.Combat.EvaluateState();

                CombatState.UnitState after = unit.Combat.State;

                if (before == after) continue;

                _previousStates[unit.Id] = after;

                if (after == CombatState.UnitState.Routed)
                {
                    if (unit.Side == Affiliation.Friendly) FriendlyRouted++;
                    else if (unit.Side == Affiliation.Hostile) HostileRouted++;

                    RaiseEvent(BattleEventKind.Routed, unit, 0f);
                }
                else if (after == CombatState.UnitState.Destroyed)
                {
                    RaiseEvent(BattleEventKind.Destroyed, unit, 0f);
                }
            }
        }

        // ── النظام 4: الإمداد ──

        /// <summary>
        /// النظام 4: الإمداد — إعادة التزويد البطيئة، والتجميد عند نفاد الذخيرة.
        ///
        /// لماذا إعادة التزويد هنا وليس في <see cref="RunMorale"/>؟ لأن الإمداد
        /// يحدث كل 10 ثوانٍ (أبطأ من المعنويات) — ووضعه في نظامه الخاص يوضح
        /// أن «تعبئة المخزون» ليست حدثًا نفسيًا بل لوجستيًا.
        ///
        /// الربط بـ <see cref="SupplyNode"/> الكامل يحدث في المرحلة 6 (الجيش/المنطقة):
        /// هنا الحالة الوحيدة هي «مُمدَّد» أو «منقطع» عبر <see cref="SetOutOfSupply"/>.
        /// </summary>
        private void RunSupply(float dt)
        {
            // هذه الدورة تعمل كل SupplyIntervalSeconds، فزمنها الفعلي هو الفاصل — لا الـ tick
            float effectiveDt = _settings.SupplyIntervalSeconds;

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];

                if (unit.Combat.State == CombatState.UnitState.Destroyed) continue;

                bool resupplied = !_outOfSupply.Contains(unit.Id);

                unit.Combat.AmmoRatio = SupplyModel.RefillAmmo(
                    unit.Combat.AmmoRatio, resupplied, effectiveDt);

                // التجميد: وحدة بلا ذخيرة تتوقف عن القتال حتى تُزوَّد
                if (resupplied &&
                    unit.Combat.AmmoRatio > SupplyModel.LowAmmoThreshold &&
                    unit.Combat.State == CombatState.UnitState.Frozen)
                {
                    unit.Combat.EvaluateState();
                    _previousStates[unit.Id] = unit.Combat.State;
                    RaiseEvent(BattleEventKind.Supplied, unit, unit.Combat.AmmoRatio);
                }
                else if (!resupplied &&
                         unit.Combat.AmmoRatio <= SupplyModel.FreezeAmmoThreshold &&
                         unit.Combat.State == CombatState.UnitState.Fighting)
                {
                    unit.Combat.State = CombatState.UnitState.Frozen;
                    _previousStates[unit.Id] = CombatState.UnitState.Frozen;
                    RaiseEvent(BattleEventKind.Frozen, unit, 0f);
                }
            }
        }

        /// <summary>
        /// يقطع الإمداد عن وحدة (من طبقة الجيش/المنطقة). هذا هو مدخل اختبار P5-AC-4
        /// ولعبة «حصار الميناء».
        /// </summary>
        public void SetOutOfSupply(int unitId, bool cutOff)
        {
            if (cutOff) _outOfSupply.Add(unitId);
            else _outOfSupply.Remove(unitId);

            if (_unitById.TryGetValue(unitId, out BattleUnit unit))
            {
                RaiseEvent(BattleEventKind.SupplyCut, unit, cutOff ? 1f : 0f);
            }
        }

        /// <summary>هل الوحدة منقطعة الإمداد؟</summary>
        public bool IsOutOfSupply(int unitId) => _outOfSupply.Contains(unitId);

        // ── النظام 5: المعنويات ──

        private void RunMorale(float dt)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];

                if (unit.Combat.State == CombatState.UnitState.Destroyed) continue;

                bool underFire = unit.IsFiring || IsBeingEngaged(unit);
                bool hasCommander = HasNearbyCommander(unit);

                // منقطع الإمداد يزيد الانحراف المعنوي
                float supplyDrift = _outOfSupply.Contains(unit.Id) ? -0.09f : 0f;

                MoraleModel.Apply(
                    ref unit.Combat,
                    dt,
                    underFire,
                    hasCommander,
                    Ballistics.TrainingFactor(unit.Training),
                    environmentDrift: supplyDrift,
                    cohesionTarget: 0.85f);

            }
        }

        private bool IsBeingEngaged(BattleUnit unit) =>
            _previousStates.TryGetValue(unit.Id, out _) && unit.Combat.Suppression > 0f;

        private bool HasNearbyCommander(BattleUnit unit)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit other = _units[i];

                if (other.Id == unit.Id) continue;
                if (other.Side != unit.Side) continue;
                if (!other.IsCommandElement) continue;
                if (!other.IsActive) continue;

                if (unit.DistanceTo(other) <= CommsSystem.RadioRangeMeters)
                    return true;
            }

            return false;
        }

        // ── النظام 6: النتيجة ──

        private void EvaluateOutcome()
        {
            int friendlyActive = 0, hostileActive = 0;
            float friendlyMoraleSum = 0f, hostileMoraleSum = 0f;

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];

                if (unit.Side == Affiliation.Friendly)
                {
                    if (unit.IsActive) { friendlyActive++; friendlyMoraleSum += unit.Combat.Morale; }
                }
                else if (unit.Side == Affiliation.Hostile)
                {
                    if (unit.IsActive) { hostileActive++; hostileMoraleSum += unit.Combat.Morale; }
                }
            }

            // خسارة كل الوحدات الفعّالة
            if (friendlyActive == 0 && hostileActive == 0) { Finish(BattleOutcome.Draw, "فناء الطرفين"); return; }
            if (friendlyActive == 0) { Finish(BattleOutcome.HostileVictory, "انهيار قوات الميدان بأكملها"); return; }
            if (hostileActive == 0) { Finish(BattleOutcome.FriendlyVictory, "انهيار قوات العدو بأكملها"); return; }

            // ── سيادة ميدانية: من بقي معه ≥ 90% من الوحدات الفعّالة الأخرى؟
            //    سبب وجودها: مع 10 وحدات لكل جانب، «آخر وحدة صامدة» ليست انتصارًا —
            //    وحدة واحدة معزولة محاطة بعشرة أعداء لا تُعطّل النتيجة؛ لكن 10 ضد 1 تُعطّلها
            //    لأن الطرف المهيمن يستطيع نظريًا الإجهاز على الآخر.
            //    العتبة 90% تستبعد «آخر وحدة تقاوم في زاوية».
            const float DominationRatio = 0.90f;

            bool friendlyDominant = hostileActive <= Math.Max(1f, friendlyActive * (1f - DominationRatio));
            bool hostileDominant = friendlyActive <= Math.Max(1f, hostileActive * (1f - DominationRatio));

            if (friendlyDominant && !hostileDominant)
            { Finish(BattleOutcome.FriendlyVictory, $"انهيار العدو ({hostileActive} وحدة فعّالة متبقية)"); return; }

            if (hostileDominant && !friendlyDominant)
            { Finish(BattleOutcome.HostileVictory, $"انهيار قوات الميدان ({friendlyActive} وحدة فعّالة متبقية)"); return; }

            // ── انهيار معنوي جماعي ──
            float friendlyCohesion = friendlyActive > 0 ? friendlyMoraleSum / friendlyActive : 0f;
            float hostileCohesion = hostileActive > 0 ? hostileMoraleSum / hostileActive : 0f;

            if (friendlyCohesion <= MoraleModel.BreakThreshold && hostileCohesion > MoraleModel.BreakThreshold)
            { Finish(BattleOutcome.HostileVictory, "سقوط معنويات قوات الميدان"); return; }

            if (hostileCohesion <= MoraleModel.BreakThreshold && friendlyCohesion > MoraleModel.BreakThreshold)
            { Finish(BattleOutcome.FriendlyVictory, "سقوط معنويات العدو"); return; }

            // سقوط كل قائد: C2 منهار (المرحلة 3+)
            bool friendlyC2 = HasLivingCommander(Affiliation.Friendly);
            bool hostileC2 = HasLivingCommander(Affiliation.Hostile);

            if (!friendlyC2 && hostileC2) { Finish(BattleOutcome.HostileVictory, "سقوط قيادة الميدان"); return; }
            if (!hostileC2 && friendlyC2) { Finish(BattleOutcome.FriendlyVictory, "سقوط قيادة العدو"); }
        }

        private bool HasLivingCommander(Affiliation side)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];
                if (unit.Side == side && unit.IsCommandElement && unit.IsActive) return true;
            }

            return false;
        }

        private void Finish(BattleOutcome outcome, string reason)
        {
            Outcome = outcome;
            OutcomeReason = reason;
            RaiseEvent(BattleEventKind.BattleEnded, null, (float)outcome);
        }

        private void RaiseEvent(BattleEventKind kind, BattleUnit unit, float value)
        {
            EventRaised?.Invoke(new BattleEvent(kind, unit?.Id ?? -1, unit?.Side ?? Affiliation.Unknown, value, SimTimeSeconds));
        }

        // ── مراقبة (للـ HUD والتقارير) ──

        /// <summary>ملخص القوة الحية لكل جانب.</summary>
        public BattleSummary Summarize()
        {
            int friendlyStrength = 0, hostileStrength = 0;
            int friendlyUnits = 0, hostileUnits = 0;
            float friendlyMorale = 0f, hostileMorale = 0f;

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];
                if (!unit.IsActive) continue;

                if (unit.Side == Affiliation.Friendly)
                {
                    friendlyStrength += unit.Combat.Strength;
                    friendlyUnits++;
                    friendlyMorale += unit.Combat.Morale;
                }
                else if (unit.Side == Affiliation.Hostile)
                {
                    hostileStrength += unit.Combat.Strength;
                    hostileUnits++;
                    hostileMorale += unit.Combat.Morale;
                }
            }

            return new BattleSummary(
                friendlyStrength, hostileStrength,
                friendlyUnits, hostileUnits,
                friendlyUnits > 0 ? friendlyMorale / friendlyUnits : 0f,
                hostileUnits > 0 ? hostileMorale / hostileUnits : 0f,
                TotalFriendlyCasualties, TotalHostileCasualties);
        }

        /// <summary>ملخص عربي للمعركة (سطر واحد للواجهة).</summary>
        public string SummarizeArabic()
        {
            BattleSummary s = Summarize();

            if (IsFinished)
                return $"انتهت: {OutcomeArabic(Outcome)} — {OutcomeReason}";

            return $"الميدان {s.FriendlyStrength} · العدو {s.HostileStrength} · " +
                   $"معنويات {s.FriendlyMorale:F0}/{s.HostileMorale:F0}";
        }

        /// <summary>ترجمة عربية لنتيجة المعركة.</summary>
        public static string OutcomeArabic(BattleOutcome outcome) => outcome switch
        {
            BattleOutcome.FriendlyVictory => "انتصار قوات الميدان",
            BattleOutcome.HostileVictory => "انتصار العدو",
            BattleOutcome.Draw => "تعادل",
            _ => "قيد القتال"
        };
    }

    /// <summary>نتيجة المعركة.</summary>
    public enum BattleOutcome
    {
        InProgress = 0,
        FriendlyVictory = 1,
        HostileVictory = 2,
        Draw = 3
    }

    /// <summary>أنواع أحداث المعركة (للواجهة والتقارير).</summary>
    public enum BattleEventKind
    {
        Casualties = 0,
        Suppressed = 1,
        Routed = 2,
        Destroyed = 3,
        SupplyCut = 4,
        Frozen = 5,
        BattleEnded = 6,

        /// <summary>استئناف الإمداد بعد انقطاع.</summary>
        Supplied = 7
    }

    /// <summary>حدث معركة قابل للعرض.</summary>
    public readonly struct BattleEvent
    {
        public readonly BattleEventKind Kind;
        public readonly int UnitId;
        /// <summary>الجانب المرتبط بالحدث (Unknown للأحداث العامة).</summary>
        public readonly Affiliation Side;

        /// <summary>قيمة مساعدة تعتمد على نوع الحدث (خسائر/تثبيت/نتيجة).</summary>
        public readonly float Value;

        /// <summary>لحظة الحدث بالثواني المحاكائية.</summary>
        public readonly float SimTimeSeconds;

        public BattleEvent(BattleEventKind kind, int unitId, Affiliation side, float value, float time)
        {
            Kind = kind;
            UnitId = unitId;
            Side = side;
            Value = value;
            SimTimeSeconds = time;
        }

        /// <summary>وصف عربي مختصر.</summary>
        public string DescribeArabic() => Kind switch
        {
            BattleEventKind.Casualties => $"خسائر {Value:F0} في وحدة #{UnitId}",
            BattleEventKind.Suppressed => $"تثبيت وحدة #{UnitId}",
            BattleEventKind.Routed => $"انسحاب وحدة #{UnitId}",
            BattleEventKind.Destroyed => $"تدمير وحدة #{UnitId}",
            BattleEventKind.SupplyCut => Value > 0f ? $"قطع إمداد #{UnitId}" : $"استئناف إمداد #{UnitId}",
            BattleEventKind.Frozen => $"تجميد #{UnitId} (بلا ذخيرة)",
            BattleEventKind.Supplied => $"استئناف تزويد #{UnitId} ({Value:P0})",
            BattleEventKind.BattleEnded => $"انتهاء المعركة: {BattleSimulation.OutcomeArabic((BattleOutcome)(int)Value)}",
            _ => $"حدث #{UnitId}"
        };
    }

    /// <summary>ملخص رقمي للمعركة.</summary>
    public readonly struct BattleSummary
    {
        public readonly int FriendlyStrength;
        public readonly int HostileStrength;
        /// <summary>عدد الوحدات الفعّالة للميدان.</summary>
        public readonly int FriendlyUnits;

        /// <summary>عدد وحدات العدو الفعّالة.</summary>
        public readonly int HostileUnits;

        /// <summary>متوسط معنويات الميدان (0..100).</summary>
        public readonly float FriendlyMorale;

        /// <summary>متوسط معنويات العدو (0..100).</summary>
        public readonly float HostileMorale;

        /// <summary>إجمالي خسائر الميدان.</summary>
        public readonly int FriendlyCasualties;

        /// <summary>إجمالي خسائر العدو.</summary>
        public readonly int HostileCasualties;

        public BattleSummary(int friendlyStrength, int hostileStrength,
            int friendlyUnits, int hostileUnits, float friendlyMorale,
            float hostileMorale, int friendlyCasualties, int hostileCasualties)
        {
            FriendlyStrength = friendlyStrength;
            HostileStrength = hostileStrength;
            FriendlyUnits = friendlyUnits;
            HostileUnits = hostileUnits;
            FriendlyMorale = friendlyMorale;
            HostileMorale = hostileMorale;
            FriendlyCasualties = friendlyCasualties;
            HostileCasualties = hostileCasualties;
        }
    }
}
