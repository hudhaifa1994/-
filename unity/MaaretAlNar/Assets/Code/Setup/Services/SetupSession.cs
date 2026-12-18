using System;
using MaN.Domain.Definitions;
using MaN.Map.Georeference;
using MaN.Map.Runtime;
using MaN.Setup.Model;
using UnityEngine;

namespace MaN.Setup.Services
{
    /// <summary>
    /// الجلسة الحيّة لمعالج الإعداد: تجمع الحالة + الكتالوج + حلّ القوالب + بناء السيناريو،
    /// وتُبقيها بين مشاهد Unity (DontDestroyOnLoad) لتصل إلى المرحلة 4 (تحميل المعركة).
    ///
    /// هذا هو **نقطة الدخول الوحيدة** التي تحتاجها الواجهة:
    ///   var session = SetupSession.GetOrCreate();
    ///   session.State ... session.Catalog ... session.Assemble()
    ///
    /// السبب في Singleton: شاشة الإعداد ومشهد المعركة مشهدان منفصلان في Unity،
    /// والحالة يجب أن تنجو من تغيير المشهد. البديل (ScriptableObject asset) لا يصلح
    /// لبيانات وقت تشغيل.
    /// </summary>
    public sealed class SetupSession : MonoBehaviour
    {
        private const string SessionObjectName = "[MaN Setup Session]";

        [SerializeField] private SetupState _state = SetupState.CreateDefault();
        [SerializeField] private MapRegistry _registry;
        [SerializeField] private ArmyStructureConfig _structure;

        private BattlefieldCatalog _catalog;

        private static SetupSession _instance;

        // ── خصائص ──

        public SetupState State => _state;
        public MapRegistry Registry => _registry;
        public ArmyStructureConfig Structure => _structure;
        public BattlefieldCatalog Catalog => _catalog;
        public bool HasCatalog => _catalog != null && _catalog.Count > 0;

        public string LastError { get; private set; }
        public string LastWarning { get; private set; }

        // ── دورة الحياة ──

        public static SetupSession GetOrCreate()
        {
            if (_instance != null) return _instance;

            var existing = FindFirstObjectByType<SetupSession>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            var go = new GameObject(SessionObjectName);
            _instance = go.AddComponent<SetupSession>();
            DontDestroyOnLoad(go);
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            _state ??= SetupState.CreateDefault();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        // ── التهيئة ──

        /// <summary>يربط الجلسة بالسجل والهيكل ويبني الكتالوج.</summary>
        public void Bind(MapRegistry registry, ArmyStructureConfig structure)
        {
            _registry = registry;
            _structure = structure;
            RebuildCatalog();
        }

        public void RebuildCatalog()
        {
            _catalog = _registry != null ? BattlefieldCatalog.Build(_registry) : new BattlefieldCatalog();

            // إن كانت الساحة الحالية غير موجودة، نختار الافتراضية
            if (_catalog.Count > 0 && _catalog.Find(_state.MapDefinitionId) == null)
                _state.MapDefinitionId = _catalog.Default.Id;
        }

        // ── عمليات الواجهة ──

        /// <summary>يختار ساحة ويضبط البيئة الافتراضية لها.</summary>
        public bool SelectBattlefield(string mapId)
        {
            var entry = _catalog?.Find(mapId);
            if (entry == null) return false;

            _state.SetBattlefield(entry.Id);
            _state.Environment.SetWeather(entry.DefaultWeather);
            _state.Environment.SetTimeOfDay(entry.DefaultTime);
            _state.Environment.SetTemperature(entry.DefaultTemperatureC);

            var anchor = entry.Definition != null ? entry.Definition.Anchor : null;
            if (anchor != null)
                _state.SetFieldDimensions(anchor.WidthMeters, anchor.HeightMeters_);

            return true;
        }

        /// <summary>يولّد جيشًا لمعاينة الإحصاءات (قبل الانتقال للمرحلة 4).</summary>
        public bool TryGenerateArmies()
        {
            if (_structure == null || !HasCatalog)
            {
                LastError = "الجلسة غير مهيّأة (سجل الخرائط أو إعداد الهيكل مفقود).";
                return false;
            }

            try
            {
                _state.GenerateArmies(_structure, ResolveTemplate);
                LastError = null;
                LastWarning = null;
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return false;
            }
        }

        /// <summary>يبني السيناريو النهائي. تُستدعى من زر «بدء المعركة».</summary>
        public ScenarioAssembler.Result Assemble()
        {
            if (_structure == null)
                return new ScenarioAssembler.Result { Error = "ArmyStructureConfig مفقود." };

            var entry = _catalog?.Find(_state.MapDefinitionId);
            if (entry?.Definition?.Anchor == null)
                return new ScenarioAssembler.Result { Error = "لم تُختر ساحة صالحة." };

            var assembler = new ScenarioAssembler(_structure);
            var result = assembler.Assemble(_state, entry.Definition.Anchor, ResolveTemplate);

            LastError = result.Error;
            LastWarning = result.Warning;
            return result;
        }

        // ── حلّ القوالب ──

        private readonly System.Collections.Generic.Dictionary<string, UnitTemplate> _runtimeTemplates = new();

        /// <summary>
        /// يبحث عن قالب بالمعرّف. في المحرر يستخدم AssetDatabase؛
        /// في وقت التشغيل يجب ربط قاموس القوالب مسبقًا عبر <see cref="RegisterTemplate"/>.
        /// </summary>
        public UnitTemplate ResolveTemplate(string templateId)
        {
            if (string.IsNullOrWhiteSpace(templateId)) return null;

            if (_runtimeTemplates.TryGetValue(templateId, out var cachedTemplate) && cachedTemplate != null)
                return cachedTemplate;

#if UNITY_EDITOR
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:UnitTemplate");
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var template = UnityEditor.AssetDatabase.LoadAssetAtPath<UnitTemplate>(path);
                if (template != null && template.Id == templateId)
                {
                    _runtimeTemplates[templateId] = template;
                    return template;
                }
            }
#endif
            LastError = $"قالب الوحدة '{templateId}' غير موجود.";
            return null;
        }

        /// <summary>يسجّل قالبًا لحلّه لاحقًا (يُستخدم في بناء وقت التشغيل).</summary>
        public void RegisterTemplate(UnitTemplate template)
        {
            if (template == null || string.IsNullOrWhiteSpace(template.Id)) return;
            _runtimeTemplates[template.Id] = template;
        }

        // ── حفظ واستعادة ──

        public string ExportStateJson() => _state.ToJson();

        public bool ImportStateJson(string json)
        {
            try
            {
                _state = SetupState.FromJson(json);
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return false;
            }
        }
    }
}
