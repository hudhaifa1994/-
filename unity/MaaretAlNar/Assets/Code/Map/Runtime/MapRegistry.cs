using System.Collections.Generic;
using MaN.Map.Dem;
using MaN.Map.Georeference;
using UnityEngine;

namespace MaN.Map.Runtime
{
    /// <summary>
    /// سجل الخرائط المتاحة: يبحث عن كل MapDefinition في المشروع/المجلد ويوفّر
    /// واجهة تبديل بسيطة (بالاسم أو بالمعرّف).
    ///
    /// الاستخدام:
    ///   - MapRegistry.LoadFromFolder("Assets/_Project/Data/Map") في المحرر.
    ///   - MapRegistry.Get("al-hudaydah") في وقت التشغيل.
    ///   - MapRegistry.Available للعرض في شاشة اختيار الساحة (المرحلة 3).
    /// </summary>
    [CreateAssetMenu(fileName = "MapRegistry", menuName = "MaN/Map/Map Registry", order = 102)]
    public sealed class MapRegistry : ScriptableObject
    {
        [SerializeField] private List<MapDefinition> _definitions = new List<MapDefinition>();

        private readonly Dictionary<string, MapDefinition> _lookup = new Dictionary<string, MapDefinition>();
        private bool _indexed;

        public IReadOnlyList<MapDefinition> Available
        {
            get
            {
                EnsureIndexed();
                return _definitions;
            }
        }

        public MapDefinition Default
        {
            get
            {
                EnsureIndexed();
                return _definitions.Count > 0 ? _definitions[0] : null;
            }
        }

        /// <summary>يبحث عن تعريف بالمعرّف (anchor.id) أو باسم الساحة.</summary>
        public MapDefinition Get(string idOrDisplayName)
        {
            EnsureIndexed();
            if (string.IsNullOrWhiteSpace(idOrDisplayName)) return null;

            if (_lookup.TryGetValue(idOrDisplayName, out var direct))
                return direct;

            // بحث غير حساس لحالة الأحرف
            foreach (var def in _definitions)
            {
                if (def == null || def.Anchor == null) continue;
                if (string.Equals(def.Anchor.Id, idOrDisplayName, System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(def.Anchor.DisplayName, idOrDisplayName, System.StringComparison.OrdinalIgnoreCase))
                    return def;
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorLoadFromFolder(string folder)
        {
            _definitions.Clear();
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:MapDefinition", new[] { folder });
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var def = UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>(path);
                if (def != null) _definitions.Add(def);
            }
            _indexed = false;
            EnsureIndexed();
        }
#endif

        public void Register(MapDefinition definition)
        {
            if (definition == null) return;
            if (!_definitions.Exists(d => d == definition)) _definitions.Add(definition);
            _indexed = false;
        }

        private void EnsureIndexed()
        {
            if (_indexed) return;
            _lookup.Clear();
            foreach (var def in _definitions)
            {
                if (def == null || def.Anchor == null) continue;
                _lookup[def.Anchor.Id] = def;
                _lookup[def.Anchor.DisplayName] = def;
            }

            _indexed = true;
        }

        private void OnEnable() => _indexed = false;
        private void OnValidate() => _indexed = false;
    }
}
