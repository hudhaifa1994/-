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

        /// <summary>
        /// معامل دقة إضافي من البيئة (رطوبة، حرارة، غبار) — 1 = بلا تأثير.
        ///
        /// **لماذا منفصل عن <see cref="VisibilityFactor"/>؟** الأول يخص **الكشف**
        /// (هل ترى العدو؟)، وهذا يخص **الإصابة** بعد الرؤية. كان
        /// <c>BattleEnvironment.AccuracyMultiplier</c> يُحسب ولا يُقرأ أبدًا —
        /// هذا الحقل يوصله.
        /// </summary>
        public float AccuracyFactor { get; init; } = 1f;

        /// <summary>معامل حركة بيئي (رمل/طين/ثلج يبطئ) — 1 = بلا تأثير.</summary>
        public float MovementFactor { get; init; } = 1f;

        /// <summary>
        /// انحراف المدفعية البيئي (ريح) — 1 = بلا انحراف إضافي.
        /// يضاعف نصف قطر التشتت في <see cref="ExplosionSystem"/>.
        /// </summary>
        public float ArtilleryDispersionFactor { get; init; } = 1f;

        /// <summary>
        /// انجراف المعنويات بالساعة من البيئة (حرارة/برد/عاصفة) — 0 = محايد.
        /// سالب = ينهك، موجب = ظروف محفزة. يُضاف إلى انحراف الإمداد.
        /// </summary>
        public float MoraleDriftPerHour { get; init; } = 0f;

        /// <summary>
        /// سرعة الريح (م/ث) — تؤثر على انحراف المدفعية وعلى انجراف الدخان.
        /// </summary>
        public float WindSpeedMps { get; init; } = 0f;

        /// <summary>اتجاه الريح (درجات، 0 = شمال).</summary>
        public float WindDirectionDeg { get; init; } = 0f;

        /// <summary>بذرة العشوائية الحتمية.</summary>
        public ulong Seed { get; init; } = 12345UL;

        /// <summary>هل تُحتسب التعزيزات/الإخلاء؟</summary>
        public bool EnableMedical { get; init; } = true;

        /// <summary>هل يحدث كشف «عبر الجبال»؟ (يُفعّل LoS بالكامل)</summary>
        public bool EnableLineOfSight { get; init; } = true;

        /// <summary>سقف وحدات لكل معركة (حماية من التباطؤ).</summary>
        public int MaxUnits { get; init; } = 2000;

        /// <summary>
        /// أبعاد ميدان ضباب الحرب (متر). صفر = تعطيل الضباب.
        ///
        /// **لماذا إعداد وليس قيمة داخلية؟** لأن المحاكاة لا تعرف أبعاد الخريطة
        /// (لا Unity هنا)؛ الطبقة الأعلى (<c>BattleSceneController</c>) هي التي
        /// تعرف امتداد DEM فتمرّره. التعطيل (0) يُبقي الاختبارات القائمة تعمل
        /// بلا تغيير سلوك.
        /// </summary>
        public float FieldWidthMeters { get; init; } = 0f;

        /// <summary>عمق ميدان ضباب الحرب (متر). صفر = مُشتق من العرض.</summary>
        public float FieldDepthMeters { get; init; } = 0f;

        /// <summary>مقاس خلية الضباب (متر). 50م = 256×256 خلية على 12 كم — 8KB/جانب.</summary>
        public float FogCellSizeMeters { get; init; } = 50f;

        /// <summary>هل ضباب الحرب مُفعّل؟ (يتطلب أبعاد ميدان صالحة)</summary>
        public bool FogEnabled => FieldWidthMeters > 0f;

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

        /// <summary>
        /// شبكة ضباب الحرب لكل جانب (انظر <see cref="Vision.FogOfWarGrid"/>).
        ///
        /// **لماذا كانت غائبة؟** كانت الشبكة مكتوبة ومُختبرة (10 اختبارات في
        /// VisionTests) لكن المحاكاة لم تُنشئها أبدًا — فلا ضباب حرب في اللعبة،
        /// واللاعب يرى كل الأعداء. هذا الربط يُشغّل النظام كاملًا.
        ///
        /// **بلا تضاريس** لا يمكن مسح الضباب بالنقاط (SweepFog يحتاج
        /// TerrainHeightField) — نستخدم دائرة كاملة حول كل وحدة بدلًا من ذلك.
        /// </summary>
        private FogOfWarGrid _fogFriendly;
        private FogOfWarGrid _fogHostile;

        /// <summary>نطاق المسح الافتراضي عندما لا تتوفر تضاريس (متر).</summary>
        private const float FogFallbackRangeMeters = 800f;

        /// <summary>
        /// نظام الدعم الناري (null = لا مدفعية مسجّلة، فلا دعم).
        ///
        /// **لماذا اختياري؟** لأن كثيرًا من الاختبارات تبني معارك مشاة بلا
        /// مدفعية؛ إجبار نظام دعم عليها يُغيّر نتائجها القائمة.
        /// </summary>
        private SupportSystem _support;

        /// <summary>صور الوحدات لتمريرها لنظام الدعم (تُبنى عند الحاجة فقط).</summary>
        private readonly List<SupportSystem.BattleUnitView> _supportTargetsScratch = new();

        /// <summary>فهارس الوحدات المطابقة لصور الدعم (للإصابة الصحيحة).</summary>
        private readonly List<int> _supportUnitIndices = new();

        private DeterministicRandom _random;

        /// <summary>
        /// مستوى القيادة المحسوب لكل وحدة (id → CommandLevel).
        ///
        /// **لماذا مخزَّن؟** لأن تقييم القيادة يعمل كل <c>CommandIntervalSeconds</c>
        /// (2ث) بينما القراءة تحدث كل tick (الاشتباك يحتاج AccuracyFactor).
        /// إعادة حسابه كل tick تُهدر جهدًا بلا فائدة — المواقع لا تتغير بسرعة
        /// تُبرّر ذلك، و2ث توازن كافٍ.
        ///
        /// ⚠️ عطل حقيقي: كان هذا الجدول غير موجود إطلاقًا. نظام القيادة كله
        /// (Evaluate / AccuracyFactor / MoraleDriftPerSecond / ResponseDelayFactor)
        /// دوالّ مُختبَرة لكن **لا شيء يستدعيها** — القيادة كانت تختزل إلى
        /// <c>bool hasCommander</c> داخل RunMorale فقط. هذا يُحيي النظام.
        /// </summary>
        private readonly Dictionary<int, CommsSystem.CommandLevel> _commandLevels = new();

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

        // ── ضباب الحرب ──

        /// <summary>شبكة ضباب حرب الجانب الصديق (null إن كان الضباب معطّلًا).</summary>
        public FogOfWarGrid FogFor(Affiliation side) =>
            side == Affiliation.Hostile ? _fogHostile : _fogFriendly;

        /// <summary>هل يرى هذا الجانب الموقع الآن؟ (true إن كان الضباب معطّلًا).</summary>
        public bool IsVisibleTo(Affiliation side, float eastMeters, float northMeters)
        {
            FogOfWarGrid fog = FogFor(side);
            return fog == null || fog.IsVisibleAt(eastMeters, northMeters);
        }

        /// <summary>هل استُكشف هذا الموقع يومًا من هذا الجانب؟</summary>
        public bool HasBeenSeenBy(Affiliation side, float eastMeters, float northMeters)
        {
            FogOfWarGrid fog = FogFor(side);
            return fog == null || fog.HasBeenSeenAt(eastMeters, northMeters);
        }

        // ── الدعم الناري ──

        /// <summary>نظام الدعم الناري (null = غير مسجّل).</summary>
        public SupportSystem Support => _support;

        /// <summary>هل الدعم الناري متاح؟</summary>
        public bool HasSupport => _support != null && _support.IsAvailable;

        /// <summary>
        /// يسجّل سلاح مدفعية يمنح اللاعب/الذكاء القدرة على طلب دعم.
        /// يُستدعى من طبقة الإعداد بعد بناء الجيش (يختار مدفعية من الوحدات).
        ///
        /// <paramref name="responseDelaySeconds"/> = 45 ث افتراضيًا (واقعي).
        /// الطلب الفوري (0) مفيد للاختبارات فقط.
        /// </summary>
        public void RegisterSupport(
            WeaponDefinition artilleryWeapon,
            float responseDelaySeconds = 45f,
            float dispersionMeters = 40f)
        {
            if (artilleryWeapon == null)
            {
                _support = null;
                return;
            }

            // الانحراف البيئي يضاعف التشتت — هذا أول أثر فعلي للريح على القتال.
            float dispersion = dispersionMeters *
                               Math.Max(0.1f, _settings.ArtilleryDispersionFactor);

            _support = new SupportSystem(
                artilleryWeapon, responseDelaySeconds, dispersion);
        }

        /// <summary>
        /// يطلب دعمًا ناريًا على موقع. يعيد false إن لم يكن الدعم مسجّلًا.
        /// هذا ما كان ينقص <c>AiIntentKind.CallSupport</c>: نية بلا تنفيذ.
        /// </summary>
        public bool RequestSupport(int requesterId, Affiliation side,
            float eastMeters, float northMeters, int shellCount = 4)
        {
            if (_support == null) return false;

            bool accepted = _support.Request(
                requesterId, side, eastMeters, northMeters, SimTimeSeconds, shellCount);

            // ⚠️ لا نُطلق حدثًا من هنا. كل قيم BattleEventKind الموجودة
            // (Suppressed/Casualties/Supplied) لها معنى قتالي/لوجستي محدد،
            // وإعادة استخدامها لـ«طلب قصف» يضلّل الـ HUD (وحدة طالبة دعم
            // تظهر «مثبَّتة» أو «أُعيد تزويدها»).
            //
            // بدلًا من ذلك: SupportSystem.PendingStrikes يحوي الطلبات المعلّقة
            // مع أوقات وصولها — يقرأها الـ HUD مباشرة لعدّاد تنازلي.
            return accepted;
        }

        /// <summary>
        /// يُعالج الضربات المستحقة ويطبّق إصاباتها.
        ///
        /// **الترتيب:** بعد الاشتباك وقبل تقييم النتيجة — الضربة التي تقتل آخر
        /// وحدة يجب أن تُنهي المعركة في نفس الـ tick لا في التالي.
        /// </summary>
        private void ResolveSupportStrikes()
        {
            if (_support == null || _support.PendingCount == 0) return;

            _supportTargetsScratch.Clear();
            _supportUnitIndices.Clear();

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];

                // نستهدف الحيّ فقط — لا نُهدر حسابًا على مدمَّر.
                if (unit.Combat.Strength <= 0) continue;

                _supportTargetsScratch.Add(new SupportSystem.BattleUnitView(
                    unit.EastMeters, unit.NorthMeters,
                    unit.ArmorMm, unit.Combat.Strength));

                _supportUnitIndices.Add(i);
            }

            if (_supportTargetsScratch.Count == 0) return;

            _support.ResolveDue(
                SimTimeSeconds,
                _supportTargetsScratch,
                ref _random,
                ApplySupportCasualties);
        }

        /// <summary>callback من نظام الدعم: إصابة وحدة بفهرسها في نافذة الدعم.</summary>
        private void ApplySupportCasualties(int supportIndex, int casualties)
        {
            if (supportIndex < 0 || supportIndex >= _supportUnitIndices.Count) return;
            if (casualties <= 0) return;

            int unitIndex = _supportUnitIndices[supportIndex];
            if (unitIndex < 0 || unitIndex >= _units.Count) return;

            BattleUnit unit = _units[unitIndex];

            // نمرّ عبر التراكم نفسه المستخدم للنيران — نضمن مسارًا واحدًا
            // لقيد الخسائر ولا نُكرّر منطق السقف والتقريب.
            //
            // ⚠️ لا نُطلق BattleEventKind.Casualties هنا: RealizeCasualties()
            // تُطلقه عندما تُصرّف المتراكم إلى أعداد صحيحة (سطر ~901). إطلاقه
            // في المكانين يُنتج حدثين لكل ضربة فيضاعف عدّادات HUD.
            AccumulateAttrition(unit, casualties);
        }

        // ── الإنشاء ──

        /// <summary>
        /// ينشئ محاكاة بلا وحدات (تُضاف بـ <see cref="AddUnit"/>).
        /// </summary>
        public BattleSimulation(BattleSettings settings, TerrainHeightField terrain = null)
        {
            _settings = settings ?? new BattleSettings();
            _terrain = terrain;
            _random = new DeterministicRandom(_settings.Seed);

            InitFog();
        }

        /// <summary>
        /// ينشئ شبكتي الضباب إن كانت الأبعاد صالحة. يُستدعى من البانية فقط.
        ///
        /// لماذا جانب واحد لكل شبكة؟ لأن المعلومات ليست مشتركة: ما يراه الصديق
        /// ليس ما يراه العدو. شبكة واحدة تشترك بينهما تُلغي فكرة «استطلاع».
        /// </summary>
        private void InitFog()
        {
            if (!_settings.FogEnabled)
            {
                _fogFriendly = null;
                _fogHostile = null;
                return;
            }

            float width = _settings.FieldWidthMeters;
            float depth = _settings.FieldDepthMeters > 0f
                ? _settings.FieldDepthMeters
                : width;

            _fogFriendly = new FogOfWarGrid(width, depth, _settings.FogCellSizeMeters);
            _fogHostile = new FogOfWarGrid(width, depth, _settings.FogCellSizeMeters);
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

            // ⚠️ الزمن الفعلي المنقضي لكل نظام بطيء — **قبل** التصفير.
            //
            // العطل الذي أُصلح: كان `RunMorale(dt)` يُمرَّر dt = 0.05ث (زمن tick
            // واحد) بينما الدالة تُنادى كل 0.5ث. فكل ما يضربه MoraleModel في
            // deltaTime (الخسائر، التثبيت، انعدام القائد، الانجراف البيئي،
            // التعافي) كان يعمل بعُشر السرعة المقصودة — أي أن المعنويات لا
            // تنهار إلا بعد 10× الزمن. المعايرة المعلنة في MoraleModel
            // («30% خسائر تُنهي الوحدة في ~60 ثانية») كانت تتحقق في ~600 ثانية.
            float moraleElapsed = _moraleAccumulator;

            if (runDetection) _detectionAccumulator = 0f;
            if (runCommand) _commandAccumulator = 0f;
            if (runSupply) _supplyAccumulator = 0f;
            if (runMorale) _moraleAccumulator = 0f;

            // ── 1. الكشف ──
            if (runDetection)
            {
                // ⚠️ الترتيب **حاسم** واكتُشف عطل حقيقي في التدقيق:
                //    كان SweepFogForAll() يُستدعى في **نهاية** RunDetection،
                //    أي بعد حلقة الاستهداف. النتيجة: الاستهداف كان يقرأ شبكات
                //    الضباب من الدورة السابقة (tick أقدم بـ 0.5ث)، والضباب
                //    يستشير مواضع ما قبل الحركة — وحدة تحرّكت هذا الـ tick لم
                //    تُرَ في موضعها الجديد قط. اللقطة تتأخر دورة كاملة.
                //
                //    الآن: نمسح أولًا (نرى ما حولنا في هذه اللحظة)، ثم نستهدف
                //    بناءً على ما نراه الآن. «انظر ثم قرّر» لا «قرّر ثم انظر».
                SweepFogForAll();

                RunDetection();
            }

            // ── 1.5 القيادة ──
            //    ⚠️ عطل حقيقي اكتُشف بالتدقيق: `runCommand` كان يُحسب
            //    (`_commandAccumulator >= CommandIntervalSeconds`) ويُصفَّر،
            //    لكن **لا دالة تستخدمه**. الجدول الزمني في تعليق الصنف يعلن
            //    ستة أنظمة (كشف ← قيادة ← اشتباك ← خسائر ← إمداد ← معنويات)
            //    بينما المنفَّذ خمسة. القيادة كانت تعمل فقط كـ bool واحد في
            //    RunMorale (HasNearbyCommander) — وAccuracyFactor الموصوف
            //    بأنه «القيادة × البيئة × الذخيرة» لم يكن يحتوي قيادة أصلًا.
            //
            //    تُحسب **بعد** الكشف: تقييم القيادة يعتمد على من يرى من
            //    (directVision) — وعلى من هو حي وقادر (commanderAlive).
            if (runCommand)
                RunCommand();

            // ── 2. الاشتباك (كل tick — النيران مستمرة) ──
            RunEngagements(dt);

            // ── 2.5 الدعم الناري ──
            //    بعد الاشتباك وقبل الخسائر: الضربة التي تقتل آخر وحدة تُنهي
            //    المعركة في نفس الـ tick لا في التالي. كانت CallSupport نية
            //    تُسجَّل ولا تُنفَّذ — هذا موضع تنفيذها.
            //
            //    ⚠️ يتبعه RealizeCasualties **فورًا وضروريًا**: RunEngagements
            //    تُصرّف متراكمها داخليًا قبل أن يعمل الدعم، وRunCasualtyResolution
            //    لا تُصرّف شيئًا. بلا هذا الاستدعاء تبقى إصابات الضربة معلّقة في
            //    `_casualtyAccumulator` حتى نهاية الـ tick — والأسوأ: إن كانت آخر
            //    ضربة تقتل آخر وحدة، لن يُكتشف النصر في هذا الـ tick إطلاقًا.
            //    (الاستدعاءان ليسا تكرارًا: الأول يخصّ نيران الاشتباك، والثاني
            //    يخصّ الدعم فقط — الدالة idempotent عندما لا شيء متراكمًا.)
            ResolveSupportStrikes();
            RealizeCasualties();

            // ── 3. الخسائر والتصنيف ──
            RunCasualtyResolution();

            // ── 4. الإمداد ──
            if (runSupply)
                RunSupply(dt);

            // ── 5. المعنويات ──
            //    نُمرّر الزمن المنقضي فعليًا (0.5ث) لا dt. انظر التعليق
            //    عند moraleElapsed أعلاه.
            if (runMorale)
                RunMorale(moraleElapsed);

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

        /// <summary>
        /// يُقيّم مستوى قيادة كل وحدة فعّالة ويخزّنه في <see cref="_commandLevels"/>.
        ///
        /// **المدخلات الخمسة لـ <see cref="CommsSystem.Evaluate"/>:**
        ///   1. المسافة إلى أقرب قائد حيّ من نفس الجانب.
        ///   2. هل القائد حيّ؟ (لا قائد = Leaderless بغضّ النظر عن المسافة)
        ///   3. هل الراديو يعمل؟ — يُعطَّل عند التشويش.
        ///   4. هل التشويش فعّال على هذه الوحدة؟ — ضمن <c>JammedRangeMeters</c>
        ///      من قائد معادٍ حيّ مخصّص للتشويش.
        ///   5. هل ترى القائد مباشرة؟ — يرقّي الراديو إلى Direct.
        ///
        /// **لماذا لا نشترط قائدًا مخصّصًا للتشويش؟** لأن النموذج الحالي لا يملك
        /// وحدة تشويش منفصلة؛ نستخدم أقرب قائد معادٍ كبديل: قائد قريب بما يكفي
        /// يسمع اتصالاتك. هذا تقريب معلن — النموذج الدقيق يحتاج وحدة EW مخصّصة
        /// وهي خارج نطاق المرحلة 6.
        /// </summary>
        private void RunCommand()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];

                if (unit.Combat.State == CombatState.UnitState.Destroyed)
                {
                    _commandLevels.Remove(unit.Id);
                    continue;
                }

                // ── أقرب قائد صديق حيّ ──
                BattleUnit nearestCommander = null;
                float nearestDistance = float.MaxValue;

                // ── أقرب قائد معادٍ (مصدر تشويش محتمل) ──
                float nearestEnemyCommanderDistance = float.MaxValue;

                for (int j = 0; j < _units.Count; j++)
                {
                    BattleUnit other = _units[j];

                    if (other.Id == unit.Id) continue;
                    if (!other.IsCommandElement) continue;
                    if (other.Combat.Strength <= 0) continue;

                    float distance = unit.DistanceTo(other);

                    if (other.Side == unit.Side)
                    {
                        if (distance < nearestDistance)
                        {
                            nearestDistance = distance;
                            nearestCommander = other;
                        }
                    }
                    else if (distance < nearestEnemyCommanderDistance)
                    {
                        nearestEnemyCommanderDistance = distance;
                    }
                }

                bool commanderAlive = nearestCommander != null;

                // الراديو مفيد فقط داخل مدى الراديو.
                bool withinRadioRange = commanderAlive &&
                                        nearestDistance <= CommsSystem.RadioRangeMeters;

                // التشويش: قائد معادٍ قريب بما يكفي يعطّل الراديو.
                bool jammed = nearestEnemyCommanderDistance <= CommsSystem.JammedRangeMeters;

                bool radioOperational = withinRadioRange && !jammed;

                // الرؤية المباشرة: داخل مدى الصوت وفيه LoS مفتوح.
                bool directVision = commanderAlive &&
                                    nearestDistance <= CommsSystem.VoiceRangeMeters &&
                                    HasLineOfSightBetween(unit, nearestCommander);

                CommsSystem.CommandLevel level = CommsSystem.Evaluate(
                    nearestDistance,
                    commanderAlive,
                    radioOperational,
                    jammed,
                    directVision);

                _commandLevels[unit.Id] = level;
            }
        }

        /// <summary>
        /// هل يوجد خط نظر مفتوح بين وحدتين؟ بلا تضاريس أو بلا LoS مُفعَّل:
        /// نعم دائمًا (أرض مستوية).
        /// </summary>
        private bool HasLineOfSightBetween(BattleUnit from, BattleUnit to)
        {
            if (from == null || to == null) return false;

            if (!_settings.EnableLineOfSight || _terrain == null || _terrain.IsEmpty)
                return true;

            return LineOfSight.IsVisible(_terrain,
                from.EastMeters, from.NorthMeters, 1.7f,
                to.EastMeters, to.NorthMeters, 1.7f);
        }

        /// <summary>
        /// مستوى القيادة المحسوب لوحدة (أو Autonomous إن لم يُقيَّم بعد).
        /// للـ HUD والتشخيص.
        /// </summary>
        public CommsSystem.CommandLevel CommandLevelOf(int unitId) =>
            _commandLevels.TryGetValue(unitId, out CommsSystem.CommandLevel level)
                ? level
                : CommsSystem.CommandLevel.Autonomous;

        /// <summary>
        /// معامل دقة القيادة لوحدة. قبل أول تقييم (أول 2ث من المعركة) نُعيد 1
        /// — لا نُعاقب وحدة لم تُقيَّم بعد.
        /// </summary>
        private float CommandAccuracyOf(BattleUnit unit)
        {
            if (!_commandLevels.TryGetValue(unit.Id, out CommsSystem.CommandLevel level))
                return 1f;

            return CommsSystem.AccuracyFactor(level);
        }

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

                    // ── ضباب الحرب: حجب كامل لما يقع خارج الرؤية الحالية ──
                    //    ⚠️ عطل حقيقي اكتُشف بالتدقيق: الضباب كان يُحسب كل tick
                    //    (RunFogSweep) ثم **لا يُستشير أبدًا** — الاستهداف كان
                    //    يعتمد على المسافة وLoS فقط. النتيجة: وحدة خلف جبل يراها
                    //    كشفُ الرؤية لكنها تُستهدَف لأن LoS وحدها لا تكفي لتمثيل
                    //    «هل الجانب يعرف هذه الخلية الآن؟». الضباب أصبح الآن
                    //    **مرشّحًا** لكل هدف: لا استهداف لخلية غير مرئية.
                    //
                    //    لا يلغي LoS بل يُضاف إليه: الضباب إجابة «هل نرى هذه
                    //    البقعة؟» وLoS إجابة «هل الخط بيننا مفتوح؟». الاثنان
                    //    لازمان ومختلفان.
                    //
                    //    **النيران تُفضح:** وحدة تُطلق نارًا تُكشف صوتيًا حتى لو
                    //    كانت خلف الضباب — هذا ما يمنح `firing` معنى، وبدونه
                    //    صار إسقاط `firing` من الشرط أعلاه ميتًا. الضباب يُفحص
                    //    فقط عندما يكون الهدف صامتًا.
                    FogOfWarGrid observerFog = FogFor(observer.Side);

                    if (observerFog != null && !firing &&
                        !observerFog.IsVisibleAt(candidate.EastMeters, candidate.NorthMeters))
                        continue;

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

        /// <summary>
        /// يُحدّث شبكتي الضباب من مواقع الوحدات الفعّالة.
        ///
        /// **الترتيب مهم:** <c>ClearVisible</c> أولًا ثم المسح — وإلا بقيت خلايا
        /// من الدورة السابقة «مرئية» زورًا بعد مغادرة الوحدة.
        ///
        /// **بلا تضاريس** نمسح دائرة كاملة حول كل وحدة بنطاقها الفعلي. مع
        /// التضاريس نستخدم <see cref="DetectionSystem.SweepFog"/> التي تحسب
        /// LoS لكل خلية (أغلى وأدق).
        ///
        /// **الأداء:** الدورة كل 0.5 ث لا كل tick، والتمثيل bit-packed — المسح
        /// الكامل على 12 كم/50م (57,600 خلية) أرخص من تصفير مكتبة عرض.
        /// </summary>
        private void SweepFogForAll()
        {
            if (_fogFriendly == null && _fogHostile == null) return;

            _fogFriendly?.ClearVisible();
            _fogHostile?.ClearVisible();

            bool hasTerrain = _terrain != null && !_terrain.IsEmpty;

            for (int i = 0; i < _activeScratch.Count; i++)
            {
                BattleUnit unit = _activeScratch[i];
                FogOfWarGrid fog = FogFor(unit.Side);
                if (fog == null) continue;

                float range = DetectionSystem.EffectiveRange(
                    unit.VisualRangeMeters, _settings.VisibilityFactor);

                if (hasTerrain)
                {
                    DetectionSystem.SweepFog(
                        fog, _terrain,
                        unit.EastMeters, unit.NorthMeters,
                        1.7f,                       // ارتفاع العين (مشاة)
                        range,
                        blockers: true);
                }
                else
                {
                    // لا تضاريس (اختبارات، خريطة مستوية): دائرة كاملة.
                    fog.MarkCircleVisible(unit.EastMeters, unit.NorthMeters, range);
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

            // ── القيادة: أول أثر فعلي لها على القتال ──
            //    ⚠️ كان التعليق يعلن «القيادة × البيئة × الذخيرة» لكن الكود
            //    يضرب البيئة × الذخيرة فقط. نظام CommsSystem كان ميتًا كليًا
            //    (6 دوال بلا مستدعٍ واحد في المحاكاة) فلم يكن للقيادة أثر
            //    على دقة النيران. الآن: Direct = 1.0، Radio = 0.92،
            //    Autonomous = 0.80. وحدة منقطعة القيادة تُطلق أقل دقة —
            //    هذا هو المعنى العملي لأنظمة الاتصالات في القتال.
            float command = CommandAccuracyOf(attacker);

            // الرؤية (كشف) × الدقة البيئية (إصابة) × الذخيرة × القيادة.
            return _settings.VisibilityFactor * _settings.AccuracyFactor *
                   ammunition * command;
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

                // منقطع الإمداد يزيد الانحراف المعنوي.
                // ملاحظة: MoraleModel يضرب في deltaTime (معنويات/ثانية)، والقيمة
                // الأصلية -0.09 كانت تُعطي -0.18/ث فعليًا عند dt=0.5 — نُبقيها
                // كما هي حرفيًا لئلا نغيّر معايرة قائمة بلا قياس.
                float supplyDrift = _outOfSupply.Contains(unit.Id) ? -0.09f : 0f;

                // انجراف بيئي: الحقل بالساعة ← لكل ثانية.
                // كان BattleEnvironment.MoraleDriftPerHour يُحسب ولا يُقرأ أبدًا.
                // مثال: -18/ساعة = -0.005/ثانية = -5 نقاط معنويات في 1000 ثانية.
                float weatherDrift = _settings.MoraleDriftPerHour / 3600f;

                // ── انجراف القيادة ──
                //    CommsSystem.MoraleDriftPerSecond كان ميتًا: يُعلن ثلاث قيم
                //    (Direct +0.02، Radio -0.01، Autonomous -0.05، Leaderless
                //    -0.08) ولا شيء يقرؤها. الآن تُضاف للانجراف البيئي.
                //
                //    هذا يُكمّل hasCommander ولا يُكرّره: hasCommander يقيس
                //    «هل يوجد قائد قريب؟» في حين أن drift يقيس «ما جودة
                //    الاتصال به؟» — وحدة على مدى الراديو تعاني خلاف وحدة
                //    ترى قائدها مباشرة، وكلتاهما hasCommander = true.
                float commandDrift = 0f;

                if (_commandLevels.TryGetValue(unit.Id, out CommsSystem.CommandLevel commandLevel))
                    commandDrift = CommsSystem.MoraleDriftPerSecond(commandLevel);

                MoraleModel.Apply(
                    ref unit.Combat,
                    dt,
                    underFire,
                    hasCommander,
                    Ballistics.TrainingFactor(unit.Training),
                    environmentDrift: supplyDrift + weatherDrift + commandDrift,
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

            // ── سقوط كل قائد: C2 منهار ──
            //
            // ⚠️ **عطل حقيقي أُصلح بالتدقيق:** كان الشرط يُطبَّق بلا قيد
            //    «هل كان للجانب قائد أصلًا؟». النتيجة: معركة بين وحدتين
            //    عاديتين بلا قوالب قيادة (كل اختبارات BattleSimulation،
            //    وكل سيناريو صغير) تنتهي فورًا بـ«سقوط قيادة العدو» في
            //    أول tick — قبل أن تُطلق رصاصة واحدة. الاختبارات لم تكشفه
            //    لأنها لم تُشغّل هذا الفرع (كل الوحدات IsCommandElement =
            //    false للطرفين، فـ friendlyC2 == hostileC2 == false والقيد
            //    `!friendlyC2 && hostileC2` لم يتحقق) — لكن أي سيناريو يكون
            //    فيه قائد لجانب واحد فقط كان يُحسم قبل بدايته.
            //
            //    القيد الصحيح: لا معنى لـ«سقوط القيادة» إلا إذا **كانت**
            //    هناك قيادة فسقطت. جيش بلا وحدات قيادة أصلاً لا «سقطت»
            //    قيادته؛ هو يقاتل بلا C2 وهذا مقصود في النموذج (وحدات
            //    Autonomous تعمل).
            bool friendlyHadC2 = HasLivingCommander(Affiliation.Friendly) ||
                                 HasFieldedCommander(Affiliation.Friendly);

            bool hostileHadC2 = HasLivingCommander(Affiliation.Hostile) ||
                                HasFieldedCommander(Affiliation.Hostile);

            bool friendlyC2 = HasLivingCommander(Affiliation.Friendly);
            bool hostileC2 = HasLivingCommander(Affiliation.Hostile);

            if (friendlyHadC2 && !friendlyC2 && hostileC2)
            {
                Finish(BattleOutcome.HostileVictory, "سقوط قيادة الميدان");
                return;
            }

            if (hostileHadC2 && !hostileC2 && friendlyC2)
                Finish(BattleOutcome.FriendlyVictory, "سقوط قيادة العدو");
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

        /// <summary>
        /// هل أُدخل لهذا الجانب أي قائد في هذه المعركة (حيًّا أو ميتًا)؟
        ///
        /// يُستخدم لتفريق حالتين تبدوان متطابقتين عند <see cref="HasLivingCommander"/>:
        ///   - **جيش بلا قيادة أصلًا:** لم يدخل أي قائد الميدان — يقاتل
        ///     Autonomous وهذا تصميم مقصود، فلا تنتهي المعركة.
        ///   - **قيادة سقطت:** كان له قائد ثم مات — هذه هزيمة C2 حقيقية.
        ///
        /// بلا هذا التفريق كانت أي معركة بلا وحدات قيادة تنتهي فورًا
        /// بـ«سقوط قيادة» لصالح من لا قائد له أيضًا (لا أحد).
        /// </summary>
        private bool HasFieldedCommander(Affiliation side)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];
                if (unit.Side == side && unit.IsCommandElement) return true;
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
