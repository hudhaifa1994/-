using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Domain.Services;
using MaN.Map.Runtime;

namespace MaN.Setup.Model
{
    /// <summary>
    /// حالة شاشة الإعداد الكاملة — الحاوية الوحيدة التي تُعدّلها الواجهة (6 خطوات المعالج).
    ///
    /// المسؤولية:
    ///   - تجميع قرارات اللاعب (الساحة، الجيشان، الميزانية، الاستراتيجية، الانتشار، البيئة).
    ///   - توليد الجيشين عبر <see cref="ArmyGenerator"/> عند الطلب.
    ///   - إنتاج <see cref="ScenarioDefinition"/> + تقرير تحقق عند الانتهاء.
    ///
    /// ⚠️ نمط التصميم: **كائن واحد قابل للتسلسل** = يسهّل الحفظ/الاستعادة (JSON) والاختبار
    /// بلا واجهة. الواجهة (UI) تقرأ منه وتكتب فيه فقط، بلا منطق خاص بها.
    ///
    /// الخطوات الست: Map → Armies → Budget → Strategy → Deployment → Environment → Review
    /// </summary>
    [Serializable]
    public sealed class SetupState
    {
        public const int StepCount = 6;

        public enum Step
        {
            Battlefield = 0,
            Armies = 1,
            Budget = 2,
            Strategy = 3,
            Deployment = 4,
            Environment = 5,
            Review = 6
        }

        public enum SetupMode
        {
            /// <summary>بناء من الصفر: الميزانية + القوالب + الاستراتيجية.</summary>
            Custom = 0,

            /// <summary>تحميل سيناريو جاهز ثم تعديله.</summary>
            Preset = 1,

            /// <summary>توليد سريع للساحة الحالية (Quick Battle) بلا تعديل.</summary>
            QuickBattle = 2
        }

        // ── 1. الساحة ──

        public SetupMode Mode = SetupMode.Custom;
        public string MapDefinitionId = "al-hudaydah";
        public string PresetScenarioId = "";

        // ── 2. الجيشان ──

        public string BlueArmyName = "القوة الزرقاء";
        public string RedArmyName = "القوة الحمراء";

        /// <summary>معرّف قالب الفصيل الأساسي لكل جيش (من UnitTemplate.Id).</summary>
        public string BluePrimaryTemplateId = "inf-platoon";
        public string RedPrimaryTemplateId = "inf-platoon";

        /// <summary>القوالب الداعمة (نسب تُدخل عشوائيًا).</summary>
        public List<string> BlueSupportTemplateIds = new List<string> { "mortar-section" };
        public List<string> RedSupportTemplateIds = new List<string> { "mortar-section", "airdef-section" };

        // ── 3. الميزانية ──

        public int BlueBudget = 10000;
        public int RedBudget = 10000;

        /// <summary>هل يُفرض التماثل (نفس الميزانية تلقائيًا)؟</summary>
        public bool EnforceSymmetricBudget = true;

        // ── 4. الاستراتيجية ──

        public StrategyType BlueStrategy = StrategyType.FullAssault;
        public StrategyType RedStrategy = StrategyType.DefenseInDepth;

        /// <summary>الاستراتيجية البديلة عند فشل الأولى (يستخدمها قائد المرحلة 6).</summary>
        public StrategyType BlueFallback = StrategyType.Attrition;
        public StrategyType RedFallback = StrategyType.ElasticDefense;

        public int BlueSeed = 1001;
        public int RedSeed = 1008;

        // ── 5. الانتشار ──

        public DeploymentPlan BlueDeployment;
        public DeploymentPlan RedDeployment;

        public List<BattleObjective> Objectives = new List<BattleObjective>();

        // ── 6. البيئة ──

        public BattleEnvironment Environment = new BattleEnvironment();

        // ── 7. شروط النصر ──

        public List<VictoryRule> VictoryRules = new List<VictoryRule>();

        // ── حالة داخلية غير محفوظة ──

        [NonSerialized] private ArmyModel _blueArmy;
        [NonSerialized] private ArmyModel _redArmy;
        [NonSerialized] private bool _armiesDirty = true;

        // ─────────────────────────────────────────────────────────────
        //  البناء
        // ─────────────────────────────────────────────────────────────

        public static SetupState CreateDefault()
        {
            var state = new SetupState
            {
                FieldWidthMeters = 8000f,
                FieldDepthMeters = 8000f,
                BlueDeployment = DeploymentPlan.ForStrategy(
                    StrategyType.FullAssault, Affiliation.Friendly, 8000f, 8000f),
                RedDeployment = DeploymentPlan.ForStrategy(
                    StrategyType.DefenseInDepth, Affiliation.Hostile, 8000f, 8000f),
                Environment = new BattleEnvironment()
            };

            state.Objectives.Add(new BattleObjective(
                "obj-port", "الميناء", BattleObjective.ObjectiveKind.Port,
                east: 1200f, north: -600f, captureRadiusMeters: 400f, strategicValue: 90));

            state.Objectives.Add(new BattleObjective(
                "obj-cross", "تقاطع الطرق", BattleObjective.ObjectiveKind.Crossroads,
                east: -800f, north: 400f, captureRadiusMeters: 250f, strategicValue: 60));

            state.Objectives.Add(new BattleObjective(
                "obj-hill", "المرتفع", BattleObjective.ObjectiveKind.Hilltop,
                east: 2000f, north: 1800f, captureRadiusMeters: 300f, strategicValue: 70));

            state.VictoryRules.Add(new VictoryRule(
                VictoryRule.RuleKind.MoraleCollapse, 25f,
                Affiliation.Friendly, Affiliation.Hostile));

            state.VictoryRules.Add(new VictoryRule(
                VictoryRule.RuleKind.DestroyPercent, 70f,
                Affiliation.Friendly, Affiliation.Hostile));

            state.VictoryRules.Add(new VictoryRule(
                VictoryRule.RuleKind.TimeLimit, 240f,
                Affiliation.Friendly, Affiliation.Hostile));

            return state;
        }

        // ─────────────────────────────────────────────────────────────
        //  تعديلات تُبطل الجيشين
        // ─────────────────────────────────────────────────────────────

        public void SetMode(SetupMode mode)
        {
            Mode = mode;
            MarkDirty();
        }

        public void SetBattlefield(string mapDefinitionId, string presetScenarioId = null)
        {
            MapDefinitionId = mapDefinitionId ?? "";
            PresetScenarioId = presetScenarioId ?? "";
            MarkDirty();
        }

        public void SetArmyTemplates(string bluePrimary, string redPrimary,
            IEnumerable<string> blueSupport = null, IEnumerable<string> redSupport = null)
        {
            BluePrimaryTemplateId = bluePrimary ?? "";
            RedPrimaryTemplateId = redPrimary ?? "";

            if (blueSupport != null) BlueSupportTemplateIds = new List<string>(blueSupport);
            if (redSupport != null) RedSupportTemplateIds = new List<string>(redSupport);

            MarkDirty();
        }

        public void SetBudget(int blue, int red)
        {
            if (EnforceSymmetricBudget)
            {
                int shared = Math.Max(blue, red);
                BlueBudget = shared;
                RedBudget = shared;
            }
            else
            {
                BlueBudget = Math.Max(2000, blue);
                RedBudget = Math.Max(2000, red);
            }

            MarkDirty();
        }

        /// <summary>أبعاد الميدان المستخدمة لبناء خطط الانتشار (تُحدَّث من الساحة المختارة).</summary>
        /// <summary>
        /// أبعاد الميدان بالمتر (نسخة محلية من أبعاد MapAnchor المختار).
        /// تُحفظ مع الحالة كي تبقى خطط الانتشار صالحة بعد الاستعادة من JSON،
        /// وتُحدَّث عبر <see cref="SetFieldDimensions"/> عند تغيير الساحة.
        /// </summary>
        public float FieldWidthMeters = 8000f;
        public float FieldDepthMeters = 8000f;

        public void SetStrategies(
            StrategyType blue, StrategyType red,
            StrategyType blueFallback = StrategyType.Attrition,
            StrategyType redFallback = StrategyType.ElasticDefense)
        {
            BlueStrategy = blue;
            RedStrategy = red;
            BlueFallback = blueFallback;
            RedFallback = redFallback;

            // نُلائم خطط الانتشار مع الاستراتيجية (يمكن للمستخدم تعديلها بعدها)
            BlueDeployment = DeploymentPlan.ForStrategy(blue, Affiliation.Friendly, FieldWidthMeters, FieldDepthMeters);
            RedDeployment = DeploymentPlan.ForStrategy(red, Affiliation.Hostile, FieldWidthMeters, FieldDepthMeters);

            MarkDirty();
        }

        /// <summary>يضبط أبعاد الميدان ويعيد بناء الخطط تلقائيًا.</summary>
        public void SetFieldDimensions(float widthMeters, float depthMeters)
        {
            FieldWidthMeters = Math.Max(1000f, widthMeters);
            FieldDepthMeters = Math.Max(1000f, depthMeters);
            SetStrategies(BlueStrategy, RedStrategy, BlueFallback, RedFallback);
        }

        public void SetSeeds(int blueSeed, int redSeed)
        {
            BlueSeed = blueSeed;
            RedSeed = redSeed;
            MarkDirty();
        }

        public void SetEnvironment(BattleEnvironment environment)
        {
            Environment = environment ?? new BattleEnvironment();
        }

        public void MarkDirty() => _armiesDirty = true;

        // ─────────────────────────────────────────────────────────────
        //  التوليد
        // ─────────────────────────────────────────────────────────────

        public ArmyModel BlueArmy => _blueArmy;
        public ArmyModel RedArmy => _redArmy;
        public bool ArmiesGenerated => _blueArmy != null && _redArmy != null;
        public bool ArmiesDirty => _armiesDirty;

        /// <summary>
        /// يولّد الجيشين من الإعدادات. يرمي <see cref="InsufficientBudgetException"/>
        /// إذا كانت الميزانية أقل من الحد الأدنى للهيكل.
        /// </summary>
        public void GenerateArmies(
            ArmyStructureConfig structure,
            Func<string, UnitTemplate> templateResolver)
        {
            if (structure == null) throw new ArgumentNullException(nameof(structure));
            if (templateResolver == null) throw new ArgumentNullException(nameof(templateResolver));

            var generator = new ArmyGenerator(structure);

            _blueArmy = generator.Generate(new ArmyGenerator.Options
            {
                Seed = BlueSeed,
                BudgetPoints = BlueBudget,
                Strategy = BlueStrategy,
                Affiliation = Affiliation.Friendly,
                IsPlayerControlled = true,
                ArmyName = BlueArmyName,
                PrimaryPlatoonTemplate = templateResolver(BluePrimaryTemplateId),
                SupportTemplates = ResolveTemplates(BlueSupportTemplateIds, templateResolver)
            });

            _redArmy = generator.Generate(new ArmyGenerator.Options
            {
                Seed = RedSeed,
                BudgetPoints = RedBudget,
                Strategy = RedStrategy,
                Affiliation = Affiliation.Hostile,
                IsPlayerControlled = false,
                ArmyName = RedArmyName,
                PrimaryPlatoonTemplate = templateResolver(RedPrimaryTemplateId),
                SupportTemplates = ResolveTemplates(RedSupportTemplateIds, templateResolver)
            });

            _blueArmy.SetFallbackStrategy(BlueFallback);
            _redArmy.SetFallbackStrategy(RedFallback);

            _armiesDirty = false;
        }

        private static List<UnitTemplate> ResolveTemplates(
            IEnumerable<string> ids, Func<string, UnitTemplate> resolver)
        {
            var list = new List<UnitTemplate>();
            if (ids == null) return list;

            foreach (string id in ids)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                var template = resolver(id);
                if (template != null) list.Add(template);
            }

            return list;
        }

        // ─────────────────────────────────────────────────────────────
        //  التحقق
        // ─────────────────────────────────────────────────────────────

        /// <summary>تحقق شامل لكل الخطوات. يُستدعى قبل «بدء المعركة».</summary>
        public bool Validate(
            ArmyStructureConfig structure,
            float fieldWidth, float fieldDepth,
            out string error, out string warning)
        {
            error = null;
            warning = null;

            if (structure == null)
            {
                error = "ArmyStructureConfig مفقود.";
                return false;
            }

            if (!structure.IsValid(out string structureError))
            {
                error = $"إعداد الهيكل غير صالح: {structureError}";
                return false;
            }

            if (!Environment.IsValid(out string envError))
            {
                error = $"البيئة غير صالحة: {envError}";
                return false;
            }

            if (BluePrimaryTemplateId == RedPrimaryTemplateId &&
                BlueStrategy == RedStrategy)
            {
                warning ??= "الجيشان بنفس القالب ونفس الاستراتيجية — سيكون القتال متطابقًا.";
            }

            // الانتشار
            if (BlueDeployment != null &&
                !BlueDeployment.IsValid(fieldWidth, fieldDepth, out string blueError))
            {
                error = $"انتشار الزرقاء: {blueError}";
                return false;
            }

            if (RedDeployment != null &&
                !RedDeployment.IsValid(fieldWidth, fieldDepth, out string redError))
            {
                error = $"انتشار الحمراء: {redError}";
                return false;
            }

            // الأهداف
            foreach (var objective in Objectives)
            {
                if (!objective.IsValid(fieldWidth, fieldDepth, out string objError))
                {
                    error = $"هدف: {objError}";
                    return false;
                }
            }

            // شروط النصر
            if (VictoryRules.Count == 0)
            {
                warning ??= "لا توجد شروط نصر — ستُستخدم الشروط الافتراضية.";
            }

            foreach (var rule in VictoryRules)
            {
                if (!rule.IsValid(out string ruleError))
                {
                    error = $"شرط نصر: {ruleError}";
                    return false;
                }
            }

            // الميزانية
            if (BlueBudget <= 0 || RedBudget <= 0)
            {
                error = "ميزانية كل جيش يجب أن تكون > 0.";
                return false;
            }

            float bigger = Math.Max(BlueBudget, RedBudget);
            float imbalance = bigger > 0 ? (bigger - Math.Min(BlueBudget, RedBudget)) / bigger * 100f : 0f;

            if (imbalance > structure.MaxImbalancePercent && !EnforceSymmetricBudget)
            {
                warning ??= $"اختلال الميزانية {imbalance:F1}% يتجاوز {structure.MaxImbalancePercent}% (مقصود؟).";
            }

            return true;
        }

        /// <summary>ملخص للخطوة السادسة (مراجعة).</summary>
        public string Describe()
        {
            return
                $"الساحة: {MapDefinitionId} · النمط: {Mode}\n" +
                $"الزرقاء: {BlueStrategy} · {BlueBudget:N0} نقطة · بذرة {BlueSeed}\n" +
                $"الحمراء: {RedStrategy} · {RedBudget:N0} نقطة · بذرة {RedSeed}\n" +
                $"الأهداف: {Objectives.Count} · شروط النصر: {VictoryRules.Count}\n" +
                $"{Environment.Describe()}";
        }

        // ─────────────────────────────────────────────────────────────
        //  الحفظ/الاستعادة
        // ─────────────────────────────────────────────────────────────

        /// <summary>يُسلسل الحالة إلى JSON (للحفظ في StreamingAssets أو PlayerPrefs).</summary>
        public string ToJson()
        {
            return Newtonsoft.Json.JsonConvert.SerializeObject(this,
                Newtonsoft.Json.Formatting.Indented,
                new Newtonsoft.Json.JsonSerializerSettings
                {
                    NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore
                });
        }

        public static SetupState FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("JSON فارغ.", nameof(json));

            var state = Newtonsoft.Json.JsonConvert.DeserializeObject<SetupState>(json);
            if (state == null)
                throw new InvalidOperationException("فشل تحليل SetupState.");

            state.MarkDirty();

            // ضمان عدم null بعد الاستعادة (Newtonsoft يتجاوز مُهيّئات الحقول)
            state.Objectives ??= new List<BattleObjective>();
            state.VictoryRules ??= new List<VictoryRule>();
            state.BlueSupportTemplateIds ??= new List<string>();
            state.RedSupportTemplateIds ??= new List<string>();
            state.Environment ??= new BattleEnvironment();

            return state;
        }
    }
}
