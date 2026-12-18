using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Gameplay.Formations;
using MaN.Gameplay.CameraRig;
using MaN.Gameplay.Deployment;
using MaN.Gameplay.Movement;
using MaN.Gameplay.Navigation;
using MaN.Map.Georeference;
using MaN.Map.Runtime;
using MaN.Setup.Services;
using MaN.Simulation.Battle;
using UnityEngine;

namespace MaN.Gameplay.Battle
{
    /// <summary>
    /// منسّق مشهد المعركة (المرحلة 4): يستلم السيناريو من شاشة الإعداد،
    /// يحمّل الخريطة، يبني NavMesh، ينشر الوحدات، ويُشغّل المحاكاة.
    ///
    /// التسلسل:
    ///   1. اقرأ <see cref="SetupLauncher.PendingScenario"/> (أو السيناريو الافتراضي إن لم يوجد).
    ///   2. حمّل التضاريس عبر MapLoaderService (+ MapOrigin).
    ///   3. ابنِ NavMesh وقت التشغيل.
    ///   4. أنشئ مجموعات القتال من شجرة الجيش.
    ///   5. انشرها في مناطق التجمّع (DeploymentLayout).
    ///   6. اربط الكاميرات والأرضية.
    ///   7. ابدأ حلقة المحاكاة (MovementSystem).
    ///
    /// المشهد يعمل أيضًا بلا معالج إعداد (Play مباشر من Battle.unity) —
    /// يتحول لسيناريو افتراضي حتى لا يرى المطوّر شاشة فارغة.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleSceneController : MonoBehaviour
    {
        [Header("المراجع")]
        [SerializeField] private MapRegistry _registry;
        [SerializeField] private MapDefinition _fallbackDefinition;

        [Header("المشهد")]
        [SerializeField] private Transform _worldRoot;
        [SerializeField] private MapOrigin _mapOrigin;
        [SerializeField] private RuntimeNavMeshBuilder _navMeshBuilder;
        [SerializeField] private CameraModeController _cameraController;

        [Header("الوحدات")]
        [SerializeField, Tooltip("قالب الوحدة (Primitive مؤقتًا حتى إضافة أصول المرحلة 8).")]
        private GameObject _unitPrefab;

        [SerializeField, Tooltip("مقياس الرمز التكتيكي (متر). 0 = تلقائي حسب عدد الأفراد.")]
        private float _markerScaleMeters = 0f;

        [Header("الخيارات")]
        [SerializeField] private bool _autoLoadOnStart = true;
        [SerializeField, Tooltip("بناء NavMesh تلقائيًا بعد تحميل التضاريس.")]
        private bool _buildNavMesh = true;
        [SerializeField, Tooltip("تشغيل المحاكاة تلقائيًا بعد النشر.")]
        private bool _autoSimulate = true;

        [Header("القتال (المرحلة 5)")]
        [SerializeField, Tooltip("تشغيل محرك القتال (خسائر/معنويات/انسحاب). أوقفه لعرض حركة فقط.")]
        private bool _enableCombat = true;

        [SerializeField, Tooltip("بذرة العشوائية الحتمية — نفس البذرة = نفس المعركة.")]
        private int _combatSeed = 202512;

        [SerializeField, Tooltip("دقة شبكة الارتفاعات لمحرك الكشف (LoS). أعلى = أدق وأثقل.")]
        private int _losResolution = 129;

        [Header("الذكاء (المرحلة 6)")]
        [SerializeField, Tooltip("تشغيل ذكاء العدو — يتكتيك ويقرر عملياتيًا. أوقفه لمعركة بلا مناورة.")]
        private bool _enableAi = true;

        [SerializeField, Tooltip("استراتيجية العدو — تُقرأ من شاشة الإعداد ثم تُطبَّق هنا.")]
        private StrategyType _enemyStrategy = StrategyType.FullAssault;

        [Header("المستشار (المرحلة 7)")]
        [SerializeField, Tooltip("تفعيل المستشار المحلي — يوصي فقط، لا ينفّذ. أوقفه لمعركة بلا نصائح.")]
        private bool _enableAdvisor = true;

        [Header("الحالة (للقراءة)")]
        [SerializeField] private string _status = "لم يبدأ";
        [SerializeField] private int _blueGroups;
        [SerializeField] private int _redGroups;
        [SerializeField] private float _loadSeconds;
        [SerializeField] private float _navBuildMs;
        [SerializeField] private string _combatStatus = "—";

        // ── نتائج التشغيل ──
        public ScenarioDefinition Scenario { get; private set; }
        public ArmyModel BlueArmy { get; private set; }
        public ArmyModel RedArmy { get; private set; }
        public List<CombatGroup> AllGroups { get; } = new();
        public bool IsReady { get; private set; }
        public string Status => _status;

        /// <summary>مدير القتال (المرحلة 5) — null إن كان القتال معطلًا.</summary>
        public CombatDirector Combat { get; private set; }

        public event Action<ScenarioDefinition> ScenarioLoaded;
        public event Action<bool> Ready;
        public event Action<string> Failed;

        private MovementSimulation _simulation;
        private Terrain _terrain;

        private void Start()
        {
            if (_autoLoadOnStart)
                StartCoroutine(BootSequence());
        }

        private void Update()
        {
            if (!IsReady || Combat == null || _simulation == null) return;

            // القتال يتبع **نفس** حالة الحركة: نفس الإيقاف المؤقت (Space) ونفس مضاعف الزمن (1-4).
            //
            // كان الشرط السابق `if (!_autoSimulate) return;` فقط — أي أن Space كان يوقف
            // الحركة ويترك القتال مستمرًا. نتيجة: معركة تنتهي والوحدات واقفة.
            if (!_simulation.IsRunning) return;

            Combat.Advance(Time.deltaTime, _simulation.TimeScale);
            _combatStatus = Combat.StatusLine;
        }

        /// <summary>معامل الرؤية من الطقس (0.35 عاصفة رملية … 1.0 صافٍ).</summary>
        private static float VisibilityFromWeather(string weather)
        {
            if (string.IsNullOrWhiteSpace(weather)) return 1f;

            return weather.Trim().ToLowerInvariant() switch
            {
                "sandstorm" or "عاصفة رملية" => 0.35f,
                "rain" or "مطر" => 0.7f,
                "fog" or "ضباب" => 0.45f,
                "haze" or "غبار" => 0.8f,
                _ => 1f
            };
        }

        private void OnBattleEnded(BattleOutcome outcome, string reason)
        {
            _combatStatus = $"{BattleSimulation.OutcomeArabic(outcome)} — {reason}";
            Debug.Log($"[Battle] انتهت المعركة: {_combatStatus}");

            // إيقاف الحركة: القتال انتهى، لا معنى لاستمرار المسير
            if (_simulation != null)
                _simulation.IsRunning = false;
        }

        /// <summary>تسلسل الإقلاع — يُستدعى تلقائيًا أو يدويًا (للاختبار).</summary>
        public IEnumerator BootSequence()
        {
            _status = "بدء التحميل";
            var started = Time.realtimeSinceStartup;

            // ── 1. السيناريو ──
            Scenario = ResolveScenario(out bool fromLauncher);
            if (Scenario == null)
            {
                Fail("لم يُعثر على سيناريو — نفّذ معالج الإعداد أولًا أو اربط MapDefinition.");
                yield break;
            }

            BlueArmy = fromLauncher ? SetupLauncher.PendingBlueArmy : Rebuild(friendly: true);
            RedArmy = fromLauncher ? SetupLauncher.PendingRedArmy : Rebuild(friendly: false);

            _status = $"تحميل الخريطة: {Scenario.DisplayName}";

            // ── 2. الخريطة ──
            MapDefinition definition = ResolveDefinition();
            if (definition == null)
            {
                Fail("لا يوجد MapDefinition صالح لتحميل الخريطة.");
                yield break;
            }

            if (_mapOrigin == null)
                _mapOrigin = FindFirstObjectByType<MapOrigin>();

            var loader = new MapLoaderService(msg => Debug.Log(msg));
            var task = loader.LoadAsync(
                definition,
                _worldRoot != null ? _worldRoot : transform,
                _mapOrigin,
                Application.streamingAssetsPath + "/Dem");

            while (!task.IsCompleted) yield return null;

            var mapResult = task.Result;
            if (!mapResult.Success)
            {
                Fail($"فشل تحميل الخريطة: {mapResult.ErrorMessage}");
                yield break;
            }

            _terrain = (_worldRoot != null ? _worldRoot : transform).GetComponentInChildren<Terrain>();

            // ── 3. NavMesh ──
            if (_buildNavMesh)
            {
                _status = "بناء NavMesh";
                _navMeshBuilder ??= GetComponent<RuntimeNavMeshBuilder>() ??
                                    gameObject.AddComponent<RuntimeNavMeshBuilder>();

                _navMeshBuilder.SetBuildRoot(_worldRoot != null ? _worldRoot : transform);

                _navMeshBuilder.BuildNow(out string navError);
                _navBuildMs = _navMeshBuilder.LastBuildMilliseconds;

                if (navError != null)
                    Debug.LogWarning($"[Battle] NavMesh: {navError} — سيُستخدم مسار مستقيم.");

                yield return null;
            }

            // ── 4. الوحدات ──
            _status = "نشر الوحدات";
            SpawnGroups();

            // ── 5. الكاميرات ──
            SetupCameras(mapResult);

            // ── 6. المحاكاة ──
            _simulation = new MovementSimulation(AllGroups) { IsRunning = _autoSimulate };
            if (_terrain != null)
                _simulation.GroundSampler = (x, z) => _terrain.SampleHeight(new Vector3(x, 0f, z));

            // ── محرك القتال (المرحلة 5) ──
            if (_enableCombat && AllGroups.Count > 0)
            {
                Combat = new CombatDirector(
                    AllGroups,
                    new BattleSettings
                    {
                        Seed = (ulong)_combatSeed,
                        MaxUnits = Mathf.Max(64, AllGroups.Count),
                        VisibilityFactor = VisibilityFromWeather(Scenario.Weather),

                        // ── ضباب الحرب ──
                        //    ⚠️ عطل حقيقي اكتُشف بالتدقيق: `FieldWidthMeters`
                        //    افتراضه 0 = الضباب **معطّل**. لا BattleSceneController
                        //    ولا أي كود تشغيل كان يمرّره، فكان الضباب يُحسب في
                        //    الاختبارات فقط ويغيب كليًا عن اللعبة الفعلية رغم أن
                        //    GDD يعِد به ورغم وجود FogOfWarGrid كاملة.
                        //
                        //    الآن نمرّر امتداد الخريطة المحمّلة فعليًا. الغياب
                        //    (mapResult بلا أبعاد) يُبقي الضباب معطّلًا بأمان
                        //    بدل قيمة مخترعة.
                        FieldWidthMeters = mapResult.WidthMeters,
                        FieldDepthMeters = mapResult.HeightMeters
                    },
                    _terrain);

                Combat.BattleEnded += OnBattleEnded;
                _combatStatus = Combat.StatusLine;

                Debug.Log($"[Battle] القتال: {AllGroups.Count} وحدة · " +
                          $"بذرة {_combatSeed} · {WeaponLibrary.LoadedCount} سلاح محمّل");

                // ── الذكاء (المرحلة 6) ──
                if (_enableAi)
                {
                    // استراتيجية العدو من السيناريو إن وُجدت، وإلا من الـ Inspector.
                    StrategyType strategy = Scenario != null
                        ? StrategyOf(Scenario, Affiliation.Hostile)
                        : _enemyStrategy;

                    Combat.EnableAi(strategy, _combatSeed);

                    Debug.Log($"[Battle] الذكاء: مفعّل · استراتيجية " +
                              $"{CombatDirector.ArabicStrategy(strategy)}");
                }

                // ── المستشار (المرحلة 7) ──
                // يُفعَّل دائمًا مع القتال: مستشار قواعدي بلا تكلفة وبلا
                // شبكة. **لا يُحرّك شيئًا** — التسجيل فقط أن الاستشارة
                // متاحة (ADR-041).
                if (_enableAdvisor)
                {
                    Combat.SetScenarioName(Scenario?.DisplayName);
                    Combat.EnableAdvisor();

                    Debug.Log($"[Battle] المستشار: مفعّل · " +
                              $"المصدر {Combat.Advisor?.Client.DisplayName}");
                }
            }

            _loadSeconds = Time.realtimeSinceStartup - started;
            IsReady = true;
            _status = $"جاهز — {_blueGroups} أزرق / {_redGroups} أحمر · {_loadSeconds:F1}s";

            if (Combat != null)
            {
                _status += $" · قتال مفعّل (بذرة {_combatSeed})";

                if (Combat.IsAiEnabled)
                    _status += " · ذكاء مفعّل";

                if (Combat.Advisor != null)
                    _status += " · مستشار مفعّل";
            }

            Debug.Log($"[Battle] {_status} · NavMesh {_navBuildMs:F0}ms");
            ScenarioLoaded?.Invoke(Scenario);
            Ready?.Invoke(true);
        }

        // ── السيناريو ──

        private ScenarioDefinition ResolveScenario(out bool fromLauncher)
        {
            var pending = SetupLauncher.PendingScenario;
            if (pending != null)
            {
                fromLauncher = true;
                return pending;
            }

            fromLauncher = false;

            // مسار التطوير: سيناريو افتراضي مبني من Registry
            var definition = ResolveDefinition();
            if (definition == null || definition.Anchor == null) return null;

            var scene = ScriptableObject.CreateInstance<ScenarioDefinition>();
            var friendly = new ArmyComposition { Id = "blue", DisplayName = "القوة الزرقاء" };
            var hostile = new ArmyComposition
            {
                Id = "red",
                DisplayName = "القوة الحمراء",
                Affiliation = Affiliation.Hostile,
                Strategy = StrategyType.DefenseInDepth
            };

            scene.Configure(
                id: "dev-default",
                displayName: $"معركة {definition.Anchor.DisplayName} (افتراضية)",
                description: "سيناريو تطويري — لم يُشغّل معالج الإعداد.",
                anchor: definition.Anchor,
                weather: "clear",
                timeOfDay: "morning",
                temperatureC: 32f,
                windSpeedMps: 4f,
                windDirectionDeg: 315f,
                dayNightCycle: false,
                realMinutesPerGameDay: 24f,
                friendly: friendly,
                hostile: hostile,
                victoryConditions: new List<VictoryCondition>(),
                fieldWidthMeters: definition.Anchor.WidthMeters,
                fieldDepthMeters: definition.Anchor.HeightMeters_);

            return scene;
        }

        private MapDefinition ResolveDefinition()
        {
            if (_fallbackDefinition != null) return _fallbackDefinition;

            if (_registry == null)
                _registry = FindFirstObjectByType<MapRegistry>();

            return _registry != null ? _registry.Default : null;
        }

        private ArmyModel Rebuild(bool friendly)
        {
            // في مسار التطوير لا توجد شجرة جيش كاملة: نُولّدها من قالب مبسّط
            var node = new ArmyNode(
                friendly ? "blue-root" : "red-root",
                friendly ? "القوة الزرقاء" : "القوة الحمراء",
                EchelonType.Brigade,
                UnitRole.Infantry,
                friendly ? Affiliation.Friendly : Affiliation.Hostile);

            // 3 سرايا × 2 فصائل = 6 مجموعات لكل جيش (كافٍ للمرحلة 4)
            for (int c = 0; c < 3; c++)
            {
                var company = new ArmyNode(
                    $"{node.Id}-co{c}", $"السرية {c + 1}", EchelonType.Company,
                    UnitRole.Infantry, node.Affiliation);
                company.SetPersonnel(new PersonnelConfig(4, 2));
                node.AddChild(company);

                for (int p = 0; p < 2; p++)
                {
                    var platoon = new ArmyNode(
                        $"{company.Id}-plt{p}", $"الفصيل {c + 1}-{p + 1}",
                        EchelonType.Platoon, UnitRole.Infantry, node.Affiliation);
                    platoon.SetPersonnel(new PersonnelConfig(30, 3));
                    company.AddChild(platoon);
                }
            }

            return new ArmyModel(
                node.Id,
                node.Name,
                node.Affiliation,
                StrategyType.FullAssault,
                node,
                budgetPoints: 10000,
                isPlayerControlled: friendly);
        }

        // ── النشر ──

        private void SpawnGroups()
        {
            AllGroups.Clear();

            var blueCombat = new List<ArmyNode>();
            var redCombat = new List<ArmyNode>();

            if (BlueArmy != null)
                blueCombat = BlueArmy.NodesAt(EchelonType.Platoon).ToList();
            if (RedArmy != null)
                redCombat = RedArmy.NodesAt(EchelonType.Platoon).ToList();

            float moveMultiplier = 1f;
            float width = Scenario.FieldWidthMeters > 0f ? Scenario.FieldWidthMeters : 8000f;
            float depth = Scenario.FieldDepthMeters > 0f ? Scenario.FieldDepthMeters : 8000f;

            SpawnSide(
                blueCombat,
                Scenario.FriendlyDeployment,
                Affiliation.Friendly,
                width,
                depth,
                moveMultiplier,
                "blue");

            SpawnSide(
                redCombat,
                Scenario.HostileDeployment,
                Affiliation.Hostile,
                width,
                depth,
                moveMultiplier,
                "red");

            _blueGroups = AllGroups.Count(g => g.Side == Affiliation.Friendly);
            _redGroups = AllGroups.Count(g => g.Side == Affiliation.Hostile);
        }

        private void SpawnSide(
            List<ArmyNode> nodes,
            ScenarioDeployment deployment,
            Affiliation side,
            float width,
            float depth,
            float moveMultiplier,
            string prefix)
        {
            if (nodes.Count == 0) return;

            List<Vector3> positions;

            if (deployment != null)
            {
                positions = DeploymentLayout.Distribute(deployment, nodes.Count);
            }
            else
            {
                // لا يوجد انتشار → منطقة افتراضية على الحافة
                var fallback = new ScenarioFieldRect(
                    0f,
                    side == Affiliation.Friendly ? -depth * 0.4f : depth * 0.4f,
                    width * 0.9f,
                    depth * 0.15f);

                positions = DeploymentLayout.FillArea(fallback, nodes.Count, side);
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                Vector3 local = positions.Count > i ? positions[i] : Vector3.zero;
                local = DeploymentLayout.ClampToField(local, width, depth);

                if (_terrain != null)
                    local.y = _terrain.SampleHeight(new Vector3(local.x, 0f, local.z));

                var group = new CombatGroup(
                    $"{prefix}-{nodes[i].Id}",
                    nodes[i],
                    local,
                    MovementOf(nodes[i]),
                    moveMultiplier);

                // المواجهة: نحو مركز الميدان (نحو العدو) — لا متجه التقدم
                group.Body.HeadingDegrees = deployment != null
                    ? deployment.FacingHeadingDegrees
                    : KinematicBody.HeadingFromDirection(new Vector3(-local.x, 0f, -local.z));

                // نقل الموقع الجغرافي إلى العقدة المصدر (للتقارير و AAR)
                if (_mapOrigin != null && _mapOrigin.IsInitialized)
                {
                    var geo = _mapOrigin.LocalToGeo(local);
                    nodes[i].LatitudeDeg = geo.LatitudeDeg;
                    nodes[i].LongitudeDeg = geo.LongitudeDeg;
                    nodes[i].HeadingDegrees = group.Body.HeadingDegrees;
                }

                AllGroups.Add(group);

                CreateMarker(group);
            }
        }

        private static MovementType MovementOf(ArmyNode node) => node.Role switch
        {
            UnitRole.Armor or UnitRole.Mechanized => MovementType.Tracked,
            UnitRole.Artillery or UnitRole.Supply or UnitRole.Medical => MovementType.Wheeled,
            UnitRole.Aviation => MovementType.Air,
            _ => MovementType.Foot
        };

        /// <summary>ينشئ تمثيلًا مرئيًا (capital مؤقت: مكعّب ملوّن حتى أصول المرحلة 8).</summary>
        private void CreateMarker(CombatGroup group)
        {
            GameObject marker;

            if (_unitPrefab != null)
            {
                marker = Instantiate(_unitPrefab);
            }
            else
            {
                marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var collider = marker.GetComponent<Collider>();
                if (collider != null) Destroy(collider);

                var renderer = marker.GetComponent<Renderer>();
                if (renderer != null)
                {
                    var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    material.color = group.Side == Affiliation.Friendly
                        ? new Color(0.30f, 0.55f, 1.0f)
                        : new Color(0.90f, 0.25f, 0.22f);
                    renderer.sharedMaterial = material;
                }
            }

            marker.name = $"{group.Id} ({group.DisplayName})";
            marker.transform.SetParent(_worldRoot != null ? _worldRoot : transform, false);

            float scale = _markerScaleMeters > 0f
                ? _markerScaleMeters
                : Mathf.Clamp(10f + group.Strength * 0.35f, 12f, 45f);

            marker.transform.localScale = new Vector3(scale, scale * 0.5f, scale);
            marker.transform.localPosition = group.Body.Position +
                new Vector3(0f, marker.transform.localScale.y * 0.5f, 0f);
            marker.transform.localRotation = Quaternion.Euler(0f, group.Body.HeadingDegrees, 0f);

            var view = marker.AddComponent<CombatGroupView>();
            view.Bind(group);
        }

        // ── الكاميرات ──

        private void SetupCameras(MapLoadResult mapResult)
        {
            _cameraController ??= FindFirstObjectByType<CameraModeController>();

            if (_cameraController == null) return;

            _cameraController.BindMapOrigin(_mapOrigin);

            if (_cameraController.RtsRig != null)
            {
                _cameraController.RtsRig.SetFieldBounds(
                    mapResult.WidthMeters * 0.5f,
                    mapResult.HeightMeters * 0.5f);

                _cameraController.RtsRig.Recenter(Vector3.zero);
            }

            if (_cameraController.FieldRig != null)
            {
                _cameraController.FieldRig.SetGroundProvider(
                    new TerrainGroundProvider(_terrain));
            }
        }

        /// <summary>مزوّد ارتفاعات من Terrain إلى كاميرا المشاة.</summary>
        private sealed class TerrainGroundProvider : FieldCameraRig.IGroundProvider
        {
            private readonly Terrain _terrain;

            public TerrainGroundProvider(Terrain terrain) => _terrain = terrain;

            public float SampleHeight(float eastMeters, float northMeters) =>
                _terrain != null ? _terrain.SampleHeight(new Vector3(eastMeters, 0f, northMeters)) : 0f;
        }

        // ── المحاكاة ──

        public MovementSimulation Simulation => _simulation;

        /// <summary>حالة القائد المعادي (للعرض في HUD).</summary>
        public string CommanderStatus => Combat?.CommanderStatus ?? "لا ذكاء";

        /// <summary>تقرير قرارات الذكاء (لعرضه في HUD عند الطلب).</summary>
        public string AiReport => Combat?.Ai?.BuildReport(12) ?? "لا قرارات";

        public void IssueMoveOrder(Vector3 destination, Affiliation side)
        {
            if (_simulation == null) return;

            var formation = FormationType.Wedge;
            var planner = new FormationPlanner { SpacingMeters = 60f };

            var centers = FormationOffsets.BuildWorldPositions(
                formation,
                3,
                destination,
                0f,
                150f);

            int index = 0;
            foreach (var group in AllGroups.Where(g => g.Side == side))
            {
                group.FormationSlot = centers[index % centers.Count];
                group.OrderDestination = destination;
                index++;
            }

            Debug.Log($"[Battle] أمر حركة {side}: {index} مجموعة → {destination}");
        }

        /// <summary>
        /// يقرأ استراتيجية جانب من السيناريو المحمَّل.
        ///
        /// الاستراتيجية تُختار في شاشة الإعداد (المرحلة 3) وتُحفظ في
        /// <c>ArmyComposition.Strategy</c>. إن لم يتضمّن السيناريو تكوينًا
        /// للجانب، نستخدم الافتراضي بدل الانهيار.
        /// </summary>
        private static StrategyType StrategyOf(ScenarioDefinition scenario, Affiliation side)
        {
            ArmyComposition army = side == Affiliation.Friendly
                ? scenario.FriendlyArmy
                : scenario.HostileArmy;

            return army?.Strategy ?? StrategyType.FullAssault;
        }

        private void Fail(string message)
        {
            _status = message;
            Debug.LogError($"[Battle] {message}");
            Failed?.Invoke(message);
            Ready?.Invoke(false);
        }
    }
}
