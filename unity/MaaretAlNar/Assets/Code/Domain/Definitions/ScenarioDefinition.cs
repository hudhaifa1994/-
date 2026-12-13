using System;
using System.Collections.Generic;
using MaN.Foundation.Core;
using MaN.Map.Georeference;
using MaN.Domain.Model;
using Newtonsoft.Json;
using UnityEngine;

namespace MaN.Domain.Definitions
{
    /// <summary>
    /// تعريف سيناريو معركة كامل (ScriptableObject):
    ///   - ساحة (MapAnchor).
    ///   - طقس ووقت.
    ///   - جيشان (قوات + استراتيجيات).
    ///   - شروط النصر.
    ///
    /// قابل للتصدير/الاستيراد كـ JSON (scenario.schema.json في المرحلة 0).
    /// </summary>
    [CreateAssetMenu(fileName = "ScenarioDefinition", menuName = "MaN/Domain/Scenario Definition", order = 13)]
    public sealed class ScenarioDefinition : ScriptableObject
    {
        [Header("الهوية")]
        [SerializeField] private string _id = "new-scenario";
        [SerializeField] private string _displayName = "سيناريو جديد";
        [SerializeField, TextArea(2, 4)] private string _description = "";

        [Header("الساحة")]
        [SerializeField] private MapAnchor _mapAnchor;

        [Header("الظروف")]
        [SerializeField] private string _weather = "clear";
        [SerializeField] private string _timeOfDay = "morning";
        [SerializeField, Range(-20f, 60f)] private float _temperatureC = 30f;
        [SerializeField, Range(0f, 50f)] private float _windSpeedMps = 3f;
        [SerializeField, Range(0f, 360f)] private float _windDirectionDeg = 315f;
        [SerializeField] private bool _dayNightCycle = false;
        [SerializeField, Range(1f, 240f)] private float _realMinutesPerGameDay = 24f;

        [Header("القوات")]
        [SerializeField] private ArmyComposition _friendlyArmy = new ArmyComposition();
        [SerializeField] private ArmyComposition _hostileArmy = new ArmyComposition();

        [Header("شروط النصر")]
        [SerializeField] private List<VictoryCondition> _victoryConditions = new List<VictoryCondition>();

        [Header("الأهداف الميدانية")]
        [SerializeField] private List<ScenarioObjective> _objectives = new List<ScenarioObjective>();

        [Header("الانتشار (محلي بالمتر)")]
        [SerializeField] private ScenarioDeployment _friendlyDeployment;
        [SerializeField] private ScenarioDeployment _hostileDeployment;

        [SerializeField, Tooltip("أبعاد الساحة المستخدمة عند الإعداد (متر) — تكفي للتحقق من صحة الانتشار.")]
        private float _fieldWidthMeters = 8000f;
        [SerializeField] private float _fieldDepthMeters = 8000f;

        [Header("بيانات تاريخية (اختياري)")]
        [SerializeField] private string _historicalDateIso = "";
        [SerializeField] private string[] _sources = new string[0];

        // Properties
        public string Id => _id;
        public string DisplayName => _displayName;
        public string Description => _description;
        public MapAnchor MapAnchor => _mapAnchor;
        public string Weather => _weather;
        public string TimeOfDayPreset => _timeOfDay;
        public float TemperatureC => _temperatureC;
        public float WindSpeedMps => _windSpeedMps;
        public float WindDirectionDeg => _windDirectionDeg;
        public bool DayNightCycle => _dayNightCycle;
        public float RealMinutesPerGameDay => _realMinutesPerGameDay;
        public ArmyComposition FriendlyArmy => _friendlyArmy;
        public ArmyComposition HostileArmy => _hostileArmy;
        public IReadOnlyList<VictoryCondition> VictoryConditions => _victoryConditions;
        public IReadOnlyList<ScenarioObjective> Objectives => _objectives;
        public ScenarioDeployment FriendlyDeployment => _friendlyDeployment;
        public ScenarioDeployment HostileDeployment => _hostileDeployment;
        public float FieldWidthMeters => _fieldWidthMeters;
        public float FieldDepthMeters => _fieldDepthMeters;
        public string HistoricalDateIso => _historicalDateIso;
        public string[] Sources => _sources;

        // ─────────────────────────────────────────────────────────────
        // JSON I/O
        // ─────────────────────────────────────────────────────────────

        /// <summary>يُصدّر السيناريو إلى JSON.</summary>
        public string ToJson()
        {
            var dto = ToDto();
            return JsonConvert.SerializeObject(dto, Formatting.Indented);
        }

        /// <summary>يستورد سيناريو من JSON (قيم الحقول الخاصة تُملأ).</summary>
        public static ScenarioDefinition FromJson(string json, MapAnchor anchor = null)
        {
            ScenarioDto dto = JsonConvert.DeserializeObject<ScenarioDto>(json);
            if (dto == null) throw new InvalidOperationException("فشل تحليل JSON للسيناريو.");

            var scenario = CreateInstance<ScenarioDefinition>();
            scenario._id = dto.Id;
            scenario._displayName = dto.DisplayName;
            scenario._description = dto.Description ?? "";
            scenario._mapAnchor = anchor;
            scenario._weather = dto.Weather;
            scenario._timeOfDay = dto.TimeOfDay;
            scenario._temperatureC = dto.TemperatureC;
            scenario._windSpeedMps = dto.WindSpeedMps;
            scenario._windDirectionDeg = dto.WindDirectionDeg;
            scenario._dayNightCycle = dto.DayNightCycle;
            scenario._realMinutesPerGameDay = dto.RealMinutesPerGameDay;
            scenario._friendlyArmy = dto.Friendly ?? new ArmyComposition();
            scenario._hostileArmy = dto.Hostile ?? new ArmyComposition();
            scenario._victoryConditions = dto.VictoryConditions ?? new List<VictoryCondition>();
            scenario._objectives = dto.Objectives ?? new List<ScenarioObjective>();
            scenario._friendlyDeployment = dto.FriendlyDeployment;
            scenario._hostileDeployment = dto.HostileDeployment;
            scenario._fieldWidthMeters = dto.FieldWidthMeters > 0f ? dto.FieldWidthMeters : 8000f;
            scenario._fieldDepthMeters = dto.FieldDepthMeters > 0f ? dto.FieldDepthMeters : 8000f;
            scenario._historicalDateIso = dto.HistoricalDateIso ?? "";
            scenario._sources = dto.Sources ?? new string[0];
            return scenario;
        }

        public ScenarioDto ToDto()
        {
            return new ScenarioDto
            {
                Id = _id,
                DisplayName = _displayName,
                Description = _description,
                Weather = _weather,
                TimeOfDay = _timeOfDay,
                TemperatureC = _temperatureC,
                WindSpeedMps = _windSpeedMps,
                WindDirectionDeg = _windDirectionDeg,
                DayNightCycle = _dayNightCycle,
                RealMinutesPerGameDay = _realMinutesPerGameDay,
                AnchorId = _mapAnchor != null ? _mapAnchor.Id : "",
                Friendly = _friendlyArmy,
                Hostile = _hostileArmy,
                VictoryConditions = _victoryConditions,
                Objectives = _objectives,
                FriendlyDeployment = _friendlyDeployment,
                HostileDeployment = _hostileDeployment,
                FieldWidthMeters = _fieldWidthMeters,
                FieldDepthMeters = _fieldDepthMeters,
                HistoricalDateIso = _historicalDateIso,
                Sources = _sources
            };
        }

        /// <summary>
        /// يملأ السيناريو برمجيًا — **وقت التشغيل والمحرر**.
        ///
        /// مهم: كان سابقًا داخل `#if UNITY_EDITOR` فقط، وكان ScenarioAssembler (كود تشغيل)
        /// يستدعيه → فشل بناء اللاعب (CS1061). الآن هو API تشغيل عادي، وEditorConfigure مجرد اسم بديل.
        /// </summary>
        public void Configure(
            string id,
            string displayName,
            string description,
            MapAnchor anchor,
            string weather,
            string timeOfDay,
            float temperatureC,
            float windSpeedMps,
            float windDirectionDeg,
            bool dayNightCycle,
            float realMinutesPerGameDay,
            ArmyComposition friendly,
            ArmyComposition hostile,
            List<VictoryCondition> victoryConditions,
            string historicalDateIso = "",
            string[] sources = null,
            List<ScenarioObjective> objectives = null,
            ScenarioDeployment friendlyDeployment = null,
            ScenarioDeployment hostileDeployment = null,
            float fieldWidthMeters = 0f,
            float fieldDepthMeters = 0f)
        {
            _id = id;
            _displayName = displayName;
            _description = description ?? "";
            _mapAnchor = anchor;
            _weather = weather;
            _timeOfDay = timeOfDay;
            _temperatureC = temperatureC;
            _windSpeedMps = windSpeedMps;
            _windDirectionDeg = windDirectionDeg;
            _dayNightCycle = dayNightCycle;
            _realMinutesPerGameDay = realMinutesPerGameDay;
            _friendlyArmy = friendly ?? new ArmyComposition();
            _hostileArmy = hostile ?? new ArmyComposition();
            _victoryConditions = victoryConditions ?? new List<VictoryCondition>();
            _objectives = objectives ?? new List<ScenarioObjective>();
            _friendlyDeployment = friendlyDeployment;
            _hostileDeployment = hostileDeployment;

            if (fieldWidthMeters > 0f) _fieldWidthMeters = fieldWidthMeters;
            if (fieldDepthMeters > 0f) _fieldDepthMeters = fieldDepthMeters;

            _historicalDateIso = historicalDateIso ?? "";
            _sources = sources ?? new string[0];
        }

#if UNITY_EDITOR
        /// <summary>اسم بديل تاريخي (أدوات المرحلة 2). يفوّض إلى <see cref="Configure"/>.</summary>
        public void EditorConfigure(
            string id, string displayName, string description, MapAnchor anchor,
            string weather, string timeOfDay, float temperatureC, float windSpeedMps,
            float windDirectionDeg, bool dayNightCycle, float realMinutesPerGameDay,
            ArmyComposition friendly, ArmyComposition hostile,
            List<VictoryCondition> victoryConditions,
            string historicalDateIso = "", string[] sources = null)
        {
            Configure(id, displayName, description, anchor, weather, timeOfDay, temperatureC,
                windSpeedMps, windDirectionDeg, dayNightCycle, realMinutesPerGameDay,
                friendly, hostile, victoryConditions, historicalDateIso, sources);
        }
#endif

        /// <summary>
        /// الفرق المسموح بين ميزانيتي الجيشين (نسبة مئوية) قبل اعتبار السيناريو غير متوازن.
        /// يطابق ArmyStructureConfig.MaxImbalancePercent الافتراضي (15%).
        /// </summary>
        public const float MaxBudgetImbalancePercent = 15f;

        /// <summary>
        /// تحقق أساسي من السيناريو. اختلال الميزانية **تحذير وليس خطأ** (سيناريوهات غير متماثلة مشروعة)،
        /// لذا يُعاد عبر <paramref name="warning"/> وتبقى النتيجة صالحة.
        /// </summary>
        public bool IsValid(out string error) => IsValid(out error, out _);

        /// <summary>تحقق مع تفصيل: خطأ (يمنع) + تحذير (لا يمنع).</summary>
        public bool IsValid(out string error, out string warning)
        {
            warning = null;

            if (string.IsNullOrWhiteSpace(_id))
            {
                error = "ScenarioDefinition.id فارغ.";
                return false;
            }

            if (_mapAnchor == null)
            {
                error = "ScenarioDefinition.mapAnchor فارغ.";
                return false;
            }

            if (!_mapAnchor.IsValid(out string anchorError))
            {
                error = $"MapAnchor غير صالح: {anchorError}";
                return false;
            }

            if (_friendlyArmy == null || _hostileArmy == null)
            {
                error = "يجب تعريف جيشين.";
                return false;
            }

            if (_friendlyArmy.BudgetPoints <= 0 || _hostileArmy.BudgetPoints <= 0)
            {
                error = "ميزانية كل جيش يجب أن تكون > 0.";
                return false;
            }

            long bigger = Math.Max(_friendlyArmy.BudgetPoints, _hostileArmy.BudgetPoints);
            long smaller = Math.Min(_friendlyArmy.BudgetPoints, _hostileArmy.BudgetPoints);
            float imbalance = bigger > 0 ? (bigger - smaller) / (float)bigger * 100f : 0f;

            if (imbalance > MaxBudgetImbalancePercent)
            {
                warning = $"اختلال الميزانية {imbalance:F1}% يتجاوز {MaxBudgetImbalancePercent:F0}% " +
                          "— السيناريو صالح لكن غير متماثل (مقصود في بعض المعارك التاريخية).";
            }

            if (_victoryConditions == null || _victoryConditions.Count == 0)
            {
                warning ??= "لا توجد شروط نصر — سيفوز الجيش الذي لم يُدمَّر.";
            }

            // الانتشار (اختياري): إن حُدِّد يجب أن يكون صالحًا
            if (_friendlyDeployment != null && !_friendlyDeployment.IsValid(out string depError))
            {
                error = $"انتشار الزرقاء: {depError}";
                return false;
            }

            if (_hostileDeployment != null && !_hostileDeployment.IsValid(out string depError2))
            {
                error = $"انتشار الحمراء: {depError2}";
                return false;
            }

            // الأهداف الميدانية: مركز خارج حدود الساحة تحذير (لا يمنع — قد تكون أهدافًا على الحافة).
            if (_objectives != null)
            {
                float halfW = _mapAnchor.WidthMeters * 0.5f;
                float halfD = _mapAnchor.HeightMeters_ * 0.5f;

                foreach (var objective in _objectives)
                {
                    if (objective == null) continue;

                    if (Math.Abs(objective.EastMeters) > halfW || Math.Abs(objective.NorthMeters) > halfD)
                    {
                        string objWarning = $"الهدف '{objective.Id}' خارج حدود الساحة — قد لا يكون قابلًا للوصول.";
                        warning = warning == null ? objWarning : warning + " " + objWarning;
                        break;
                    }
                }
            }

            error = null;
            return true;
        }
    }

    // ─────────────────────────────────────────────────────────────
    // DTO
    // ─────────────────────────────────────────────────────────────

    [Serializable]
    public sealed class ScenarioDto
    {
        public string Id = "new-scenario";
        public string DisplayName = "سيناريو جديد";
        public string Description = "";
        public string AnchorId = "";
        public string Weather = "clear";
        public string TimeOfDay = "morning";
        public float TemperatureC = 30f;
        public float WindSpeedMps = 3f;
        public float WindDirectionDeg = 315f;
        public bool DayNightCycle = false;
        public float RealMinutesPerGameDay = 24f;
        public ArmyComposition Friendly = new ArmyComposition();
        public ArmyComposition Hostile = new ArmyComposition();
        public List<VictoryCondition> VictoryConditions = new List<VictoryCondition>();
        public List<ScenarioObjective> Objectives = new List<ScenarioObjective>();
        public ScenarioDeployment FriendlyDeployment;
        public ScenarioDeployment HostileDeployment;
        public float FieldWidthMeters = 8000f;
        public float FieldDepthMeters = 8000f;
        public string HistoricalDateIso = "";
        public string[] Sources = new string[0];
    }

    [Serializable]
    public sealed class ArmyComposition
    {
        public string Id = "army";
        public string DisplayName = "قوة";
        public Affiliation Affiliation = Affiliation.Friendly;
        public StrategyType Strategy = StrategyType.DefenseInDepth;
        public int BudgetPoints = 10000;

        // ── ملخّص بنيوي (معلوماتي: لإحصاءات شاشة الإعداد والتقارير) ──
        public int BrigadeCount = 3;
        public int BattalionCount = 0;
        public int CompanyCount = 0;
        public int PlatoonCount = 0;
        public int PersonnelTotal = 0;
        public long ComputedCost = 0;

        /// <summary>معرّف قالب الفصيل الأساسي (يُحمَّل وقت التشغيل من UnitTemplate).</summary>
        public string PrimaryTemplateId = "";

        /// <summary>معرّفات القوالب الداعمة.</summary>
        public List<string> UnitTemplateIds = new List<string>();

        /// <summary>
        /// بذرة التوليد الحتمية. الشجرة الكاملة لا تُخزَّن — تُعاد من
        /// (Seed + الميزانية + القوالب) عند التحميل.
        /// </summary>
        public int GeneratorSeed = 0;
    }

    /// <summary>
    /// هدف ميداني قابل للتسلسل (مرايا BattleObjective من طبقة الإعداد).
    /// يبقى في طبقة الدومين لأن المحرك (المرحلة 5) يحتاجه بلا اعتماد على MaN.Setup.
    /// الإحداثيات محلية (متر) نسبةً لمركز الساحة.
    /// </summary>
    [Serializable]
    public sealed class ScenarioObjective
    {
        public string Id = "obj";
        public string DisplayName = "هدف";
        public string Kind = "Crossroads";
        public float EastMeters = 0f;
        public float NorthMeters = 0f;
        public float CaptureRadiusMeters = 250f;
        public int StrategicValue = 50;
        public Affiliation InitialOwner = Affiliation.Neutral;

        public override string ToString() =>
            $"{Id} ({Kind}) @ ({EastMeters:F0}E,{NorthMeters:F0}N) v={StrategicValue}";
    }

    [Serializable]
    public sealed class VictoryCondition
    {
        public enum Kind
        {
            DestroyPercent = 0,
            CaptureObjective = 1,
            MoraleCollapse = 2,
            TimeLimit = 3,
            Survive = 4
        }

        public Kind Type = Kind.DestroyPercent;
        public Affiliation Side = Affiliation.Friendly;
        public float Value = 60f;
        public string ObjectiveId = "";
    }

    public static class WeatherPresets
    {
        public const string Clear = "clear";
        public const string Rain = "rain";
        public const string Fog = "fog";
        public const string Sandstorm = "sandstorm";
        public const string Dust = "dust";
        public const string Snow = "snow";
    }

    public static class TimePresets
    {
        public const string Dawn = "dawn";
        public const string Morning = "morning";
        public const string Noon = "noon";
        public const string Afternoon = "afternoon";
        public const string Dusk = "dusk";
        public const string Night = "night";
    }
}
