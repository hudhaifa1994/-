using System;
using System.Collections.Generic;
using System.Linq;
using MaN.Map.Georeference;
using MaN.Map.Runtime;

namespace MaN.Setup.Services
{
    /// <summary>
    /// كتالوج الساحات المتاحة في شاشة الإعداد — غلاف رقيق حول <see cref="MapRegistry"/>
    /// يضيف البيانات الوصفية التي تحتاجها الواجهة (الاسم، الحجم، الطقس الافتراضي، نوع التضاريس).
    ///
    /// لماذا لا نستخدم MapRegistry مباشرة؟ لأن الواجهة تحتاج حقولًا **عرضية** ليست من شأن
    /// بيانات الخريطة نفسها (وصف قصير، توصية استراتيجية، لون). نفصل العرض عن البيانات.
    /// </summary>
    public sealed class BattlefieldCatalog
    {
        public sealed class Entry
        {
            public string Id { get; }
            public string DisplayName { get; }
            public string Description { get; }
            public string TerrainKind { get; }   // coastal / mountainous / desert
            public float WidthKm { get; }
            public float DepthKm { get; }
            public string RecommendedStrategy { get; }
            public string DefaultWeather { get; }
            public string DefaultTime { get; }
            public float DefaultTemperatureC { get; }
            public MapDefinition Definition { get; }

            public Entry(MapDefinition definition, string description,
                string terrainKind, string recommendedStrategy,
                string defaultWeather, string defaultTime, float defaultTemperatureC)
            {
                Definition = definition;
                Id = definition != null && definition.Anchor != null ? definition.Anchor.Id : "";
                DisplayName = definition != null && definition.Anchor != null
                    ? definition.Anchor.DisplayName
                    : Id;
                Description = description;
                TerrainKind = terrainKind;
                WidthKm = definition != null && definition.Anchor != null ? definition.Anchor.WidthKm : 0f;
                DepthKm = definition != null && definition.Anchor != null ? definition.Anchor.HeightKm : 0f;
                RecommendedStrategy = recommendedStrategy;
                DefaultWeather = defaultWeather;
                DefaultTime = defaultTime;
                DefaultTemperatureC = defaultTemperatureC;
            }

            public float WidthMeters => WidthKm * 1000f;
            public float DepthMeters => DepthKm * 1000f;

            public override string ToString() => $"{DisplayName} ({WidthKm:F0}×{DepthKm:F0} كم)";
        }

        private readonly List<Entry> _entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => _entries;
        public int Count => _entries.Count;

        /// <summary>يبني الكتالوج من السجل + البيانات الوصفية المعروفة للساحات اليمنية (ADR-006).</summary>
        public static BattlefieldCatalog Build(MapRegistry registry)
        {
            var catalog = new BattlefieldCatalog();
            if (registry == null) return catalog;

            foreach (var definition in registry.Available)
            {
                if (definition == null || definition.Anchor == null) continue;

                var meta = MetadataFor(definition.Anchor.Id);
                catalog._entries.Add(new Entry(
                    definition,
                    meta.description,
                    meta.terrain,
                    meta.strategy,
                    meta.weather,
                    meta.time,
                    meta.temperature));
            }

            return catalog;
        }

        public Entry Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            return _entries.FirstOrDefault(e =>
                string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        public Entry Default => _entries.Count > 0 ? _entries[0] : null;

        /// <summary>بيانات وصفية معروفة. أي ساحة غير مذكورة تحصل على قيم محايدة.</summary>
        private static (string description, string terrain, string strategy, string weather, string time, float temperature)
            MetadataFor(string anchorId)
        {
            return anchorId switch
            {
                "al-hudaydah" => (
                    "ساحل البحر الأحمر، ميناء ومبانٍ متراصة وكثبان. قتال حضري وسيطرة على نقاط إمداد.",
                    "coastal",
                    "FullAssault",
                    MaN.Domain.Definitions.WeatherPresets.Clear,
                    MaN.Domain.Definitions.TimePresets.Morning,
                    36f),

                "taiz" => (
                    "مرتفعات ومضايق وقرى على السفوح. مدى رؤية طويل، حركة صعبة، كمائن فعالة.",
                    "mountainous",
                    "Ambush",
                    MaN.Domain.Definitions.WeatherPresets.Fog,
                    MaN.Domain.Definitions.TimePresets.Dawn,
                    24f),

                "marib" => (
                    "صحراء مفتوحة وكثبان. حرب حركة ومدرعات، الإمداد حرج، رؤية بعيدة.",
                    "desert",
                    "Envelopment",
                    MaN.Domain.Definitions.WeatherPresets.Dust,
                    MaN.Domain.Definitions.TimePresets.Noon,
                    41f),

                _ => (
                    "ساحة مخصصة.",
                    "custom",
                    "DefenseInDepth",
                    MaN.Domain.Definitions.WeatherPresets.Clear,
                    MaN.Domain.Definitions.TimePresets.Morning,
                    30f)
            };
        }
    }
}
