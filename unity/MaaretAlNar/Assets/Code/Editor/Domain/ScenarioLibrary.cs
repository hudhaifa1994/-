using System.Collections.Generic;
using System.IO;
using System.Linq;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Domain.Services;
using MaN.Map.Georeference;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Domain
{
    /// <summary>
    /// أداة محرر: تبني سيناريوهات يمنية جاهزة عبر <see cref="ArmyGenerator"/> + <see cref="BudgetValidator"/>،
    /// وتكتب تقرير تحقق مفصّلًا بجانب كل سيناريو.
    ///
    /// المعارك (ADR-006 — يمن حديث 2015–2025، تسميات Blue/Red محايدة):
    ///   1. الحديدة 2022 (ساحلي/حضري) — هجوم شامل ضد دفاع متعمق.
    ///   2. تعز 2022 (جبلي) — كمائن ضد دفاع مرن.
    ///   3. مأرب 2022 (صحراوي) — التفاف ضد دفاع متعمق.
    ///
    /// المسار: MaN → Phase 2 → Build Yemen Scenarios
    ///
    /// ⚠️ السيناريو يخزّن **تكوين الجيشين الوصفي** فقط (هوية/استراتيجية/ميزانية/قوالب).
    ///    الشجرة الكاملة تُولَّد حتميًا وقت التشغيل من نفس Seed → لا نُخزّن آلاف العقد في الـ asset.
    /// </summary>
    public static class ScenarioLibrary
    {
        private const string ScenariosFolder = "Assets/_Project/Data/Scenarios";
        private const string TemplatesFolder = "Assets/_Project/Data/Definitions/UnitTemplates";
        private const string AnchorsFolder = "Assets/_Project/Data/Map/Anchors";
        private const string StructurePath = "Assets/_Project/Data/Domain/ArmyStructureConfig.asset";

        private sealed class ScenarioSpec
        {
            public string Id;
            public string AnchorId;
            public string DisplayName;
            public string Description;
            public StrategyType FriendlyStrategy;
            public StrategyType HostileStrategy;
            public int Seed;
            public string FriendlyPrimary;
            public string[] FriendlySupport;
            public string HostilePrimary;
            public string[] HostileSupport;
            public float TemperatureC;
            public string Weather;
            public string TimeOfDay;
        }

        private static readonly ScenarioSpec[] Specs =
        {
            new ScenarioSpec
            {
                Id = "al-hudaydah-2022",
                AnchorId = "al-hudaydah",
                DisplayName = "الحديدة 2022 — الدفاع عن الميناء",
                Description = "قوة مشاة/ميكا تهاجم مدينة ساحلية. القوة الحمراء في دفاع متعمق حضري. الميناء نقطة إمداد حيوية.",
                FriendlyStrategy = StrategyType.FullAssault,
                HostileStrategy = StrategyType.DefenseInDepth,
                Seed = 1001,
                FriendlyPrimary = "mec-platoon",
                FriendlySupport = new[] { "inf-platoon", "armor-platoon", "mortar-section" },
                HostilePrimary = "inf-platoon",
                HostileSupport = new[] { "mortar-section", "artillery-battery", "airdef-section" },
                TemperatureC = 36f,
                Weather = WeatherPresets.Clear,
                TimeOfDay = TimePresets.Morning
            },
            new ScenarioSpec
            {
                Id = "taiz-2022",
                AnchorId = "taiz",
                DisplayName = "تعز 2022 — حرب المرتفعات",
                Description = "تسلل وكمائن في مضايق جبلية. القوة الزرقاء (مشاة خفيفة) ضد دفاع مرن على المرتفعات.",
                FriendlyStrategy = StrategyType.Ambush,
                HostileStrategy = StrategyType.ElasticDefense,
                Seed = 2002,
                FriendlyPrimary = "inf-platoon",
                FriendlySupport = new[] { "sof-team", "recon-section", "mortar-section" },
                HostilePrimary = "inf-platoon",
                HostileSupport = new[] { "recon-section", "mortar-section", "supply-convoy" },
                TemperatureC = 24f,
                Weather = WeatherPresets.Fog,
                TimeOfDay = TimePresets.Dawn
            },
            new ScenarioSpec
            {
                Id = "marib-2022",
                AnchorId = "marib",
                DisplayName = "مأرب 2022 — حرب الحركة",
                Description = "صحراء مفتوحة. التفاف مدرع واسع ضد دفاع متعمق. الإمداد والمدى حرجان.",
                FriendlyStrategy = StrategyType.Envelopment,
                HostileStrategy = StrategyType.DefenseInDepth,
                Seed = 3003,
                FriendlyPrimary = "armor-platoon",
                FriendlySupport = new[] { "mec-platoon", "inf-platoon", "artillery-battery" },
                HostilePrimary = "inf-platoon",
                HostileSupport = new[] { "mortar-section", "airdef-section", "supply-convoy" },
                TemperatureC = 41f,
                Weather = WeatherPresets.Dust,
                TimeOfDay = TimePresets.Noon
            }
        };

        [MenuItem("MaN/Phase 2/Build Yemen Scenarios", priority = 13)]
        public static void BuildAll()
        {
            var structure = AssetDatabase.LoadAssetAtPath<ArmyStructureConfig>(StructurePath);
            if (structure == null)
            {
                Debug.LogError("[MaN] ArmyStructureConfig مفقود: نفّذ MaN → Phase 2 → Create Domain Assets.");
                return;
            }

            EnsureFolder(ScenariosFolder);
            var generator = new ArmyGenerator(structure);
            var validator = new BudgetValidator(structure);

            int built = 0;
            foreach (var spec in Specs)
            {
                if (BuildScenario(spec, structure, generator, validator)) built++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[MaN] بُنيت {built}/{Specs.Length} سيناريوهات في {ScenariosFolder}");
        }

        private static bool BuildScenario(
            ScenarioSpec spec,
            ArmyStructureConfig structure,
            ArmyGenerator generator,
            BudgetValidator validator)
        {
            var anchor = AssetDatabase.LoadAssetAtPath<MapAnchor>($"{AnchorsFolder}/{spec.AnchorId}.asset");
            if (anchor == null)
            {
                Debug.LogError($"[MaN] MapAnchor مفقود '{spec.AnchorId}' — نفّذ Phase 1 → Create Yemen Map Assets.");
                return false;
            }

            var friendlyPrimary = LoadTemplate(spec.FriendlyPrimary);
            var hostilePrimary = LoadTemplate(spec.HostilePrimary);
            if (friendlyPrimary == null || hostilePrimary == null) return false;

            ArmyModel friendly;
            ArmyModel hostile;

            try
            {
                friendly = generator.Generate(new ArmyGenerator.Options
                {
                    Seed = spec.Seed,
                    BudgetPoints = structure.DefaultBudgetPoints,
                    Strategy = spec.FriendlyStrategy,
                    Affiliation = Affiliation.Friendly,
                    IsPlayerControlled = true,
                    ArmyName = spec.DisplayName + " — القوة الزرقاء",
                    PrimaryPlatoonTemplate = friendlyPrimary,
                    SupportTemplates = LoadTemplates(spec.FriendlySupport)
                });

                hostile = generator.Generate(new ArmyGenerator.Options
                {
                    Seed = spec.Seed + 7,
                    BudgetPoints = structure.DefaultBudgetPoints,
                    Strategy = spec.HostileStrategy,
                    Affiliation = Affiliation.Hostile,
                    IsPlayerControlled = false,
                    ArmyName = spec.DisplayName + " — القوة الحمراء",
                    PrimaryPlatoonTemplate = hostilePrimary,
                    SupportTemplates = LoadTemplates(spec.HostileSupport)
                });
            }
            catch (InsufficientBudgetException ex)
            {
                Debug.LogError($"[MaN] {spec.Id}: {ex.Message}");
                return false;
            }

            // ── التحقق ──
            var report = validator.ValidateScenario(friendly, hostile);
            WriteValidationReport(spec, friendly, hostile, report);

            if (report.HasErrors)
                Debug.LogWarning($"[MaN] {spec.Id}: توجد أخطاء تحقق — راجع التقرير.");

            // ── الـ asset ──
            string path = $"{ScenariosFolder}/{spec.Id}.asset";
            var scenario = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(path);
            bool isNew = scenario == null;
            if (isNew)
            {
                scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();
                AssetDatabase.CreateAsset(scenario, path);
            }

            scenario.EditorConfigure(
                id: spec.Id,
                displayName: spec.DisplayName,
                description: spec.Description,
                anchor: anchor,
                weather: spec.Weather,
                timeOfDay: spec.TimeOfDay,
                temperatureC: spec.TemperatureC,
                windSpeedMps: 5f,
                windDirectionDeg: 315f,
                dayNightCycle: true,
                realMinutesPerGameDay: 24f,
                friendly: ToComposition(friendly, friendlyPrimary, spec.FriendlySupport, spec.Seed),
                hostile: ToComposition(hostile, hostilePrimary, spec.HostileSupport, spec.Seed + 7),
                victoryConditions: BuildVictoryConditions(),
                historicalDateIso: "",
                sources: new[] { "Publicly reported order-of-battle figures, rounded. Estimates only." });

            if (!scenario.IsValid(out string error, out string warning))
            {
                Debug.LogError($"[MaN] سيناريو غير صالح {spec.Id}: {error}");
                return false;
            }

            if (!string.IsNullOrEmpty(warning))
                Debug.LogWarning($"[MaN] {spec.Id}: {warning}");

            EditorUtility.SetDirty(scenario);
            Debug.Log($"[MaN] {spec.Id}: أفراد زرقاء {friendly.TotalPersonnel:N0} / حمراء {hostile.TotalPersonnel:N0} | " +
                      $"تكلفة {friendly.ComputedCost:N0} / {hostile.ComputedCost:N0} من {structure.DefaultBudgetPoints:N0}");
            return true;
        }

        // ─────────────────────────────────────────────────────────────
        //  مساعدات
        // ─────────────────────────────────────────────────────────────

        private static UnitTemplate LoadTemplate(string id)
        {
            var template = AssetDatabase.LoadAssetAtPath<UnitTemplate>($"{TemplatesFolder}/{id}.asset");
            if (template == null)
                Debug.LogError($"[MaN] UnitTemplate مفقود '{id}' — نفّذ Phase 2 → Create Unit Templates.");
            return template;
        }

        private static List<UnitTemplate> LoadTemplates(string[] ids)
        {
            var list = new List<UnitTemplate>();
            if (ids == null) return list;

            foreach (string id in ids)
            {
                var template = LoadTemplate(id);
                if (template != null) list.Add(template);
            }
            return list;
        }

        /// <summary>
        /// يحوّل جيشًا مُولَّدًا إلى تكوين وصفي. الشجرة الكاملة تُعاد بناؤها حتميًا وقت التشغيل
        /// من (Seed + القوالب + الميزانية) عبر ArmyGenerator.
        /// </summary>
        private static ArmyComposition ToComposition(
            ArmyModel army, UnitTemplate primary, string[] supportIds, int seed)
        {
            var composition = new ArmyComposition
            {
                Id = army.Id,
                DisplayName = army.DisplayName,
                Affiliation = army.Affiliation,
                Strategy = army.Strategy,
                BudgetPoints = army.BudgetPoints,
                BrigadeCount = army.Root.Children.Count,
                BattalionCount = army.NodesAt(EchelonType.Battalion).Count(),
                CompanyCount = army.NodesAt(EchelonType.Company).Count(),
                PlatoonCount = army.NodesAt(EchelonType.Platoon).Count(),
                PersonnelTotal = army.TotalPersonnel,
                ComputedCost = army.ComputedCost,
                PrimaryTemplateId = primary != null ? primary.Id : "",
                GeneratorSeed = seed
            };

            if (supportIds != null) composition.UnitTemplateIds.AddRange(supportIds);
            return composition;
        }

        private static List<VictoryCondition> BuildVictoryConditions() => new()
        {
            new VictoryCondition
            {
                Type = VictoryCondition.Kind.MoraleCollapse,
                Side = Affiliation.Hostile,
                Value = 25f
            },
            new VictoryCondition
            {
                Type = VictoryCondition.Kind.TimeLimit,
                Side = Affiliation.Friendly,
                Value = 240f // دقائق اللعب
            }
        };

        private static void WriteValidationReport(
            ScenarioSpec spec, ArmyModel friendly, ArmyModel hostile, BudgetValidator.ValidationReport report)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"# تقرير تحقق — {spec.DisplayName} ({spec.Id})");
            sb.AppendLine();
            sb.AppendLine($"- Seed الزرقاء: {spec.Seed} | Seed الحمراء: {spec.Seed + 7}");
            sb.AppendLine($"- القوة الزرقاء: {friendly.Root.Children.Count} ألوية، {friendly.TotalNodes:N0} عقدة، {friendly.TotalPersonnel:N0} فرد، تكلفة {friendly.ComputedCost:N0}");
            sb.AppendLine($"- القوة الحمراء: {hostile.Root.Children.Count} ألوية، {hostile.TotalNodes:N0} عقدة، {hostile.TotalPersonnel:N0} فرد، تكلفة {hostile.ComputedCost:N0}");
            sb.AppendLine($"- معنويات مرجّحة: {friendly.WeightedMorale:F1} / {hostile.WeightedMorale:F1}");
            sb.AppendLine($"- إمداد مرجّح: {friendly.WeightedSupply:F1} / {hostile.WeightedSupply:F1}");
            sb.AppendLine();
            sb.AppendLine("## النتائج");
            sb.AppendLine("```");
            sb.Append(report.ToSummaryString());
            sb.AppendLine("```");

            File.WriteAllText($"{ScenariosFolder}/{spec.Id}.validation.md", sb.ToString());
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent ?? "Assets", leaf);
        }
    }
}
