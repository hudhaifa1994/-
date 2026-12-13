using System.Collections.Generic;
using MaN.Domain.Definitions;
using UnityEngine;

namespace MaN.Gameplay.Battle
{
    /// <summary>
    /// مكتبة أسلحة وقت التشغيل: تجد <see cref="WeaponDefinition"/> بالمعرّف.
    ///
    /// **لماذا موجودة؟** لأن أسلحة المشروع أصول <c>ScriptableObject</c> موجودة
    /// في مجلدات <c>_Project/Data</c>، لكن المحاكاة لا تعرف مسارات Unity
    /// (ولا يجب أن تعرف — MaN.Simulation بلا اعتماد على UnityEngine).
    /// هذا الجسر يفتح باب <c>Resources</c> مرة واحدة ويُخزّن النتائج.
    ///
    /// **الاحتياط:** لو لم توجد الأصول (مشروع لم تُشغَّل فيه أداة قاعدة الأسلحة)
    /// تُنشأ بندقية بديلة في الذاكرة بقيم معقولة. هذا يضمن أن مشهد المعركة
    /// **لا يتعطل** بل يعمل بقيم افتراضية — قرار متعمد: سلوك آمن لا crash.
    /// </summary>
    public static class WeaponLibrary
    {
        /// <summary>مسار الأصول داخل Resources (يُنشأ عند أول استخدام).</summary>
        public const string ResourcesFolder = "Definitions/Weapons";

        private static Dictionary<string, WeaponDefinition> _cache;
        private static WeaponDefinition _fallback;
        private static bool _loaded;

        /// <summary>يجد سلاحًا بمعرّفه (أو null).</summary>
        public static WeaponDefinition Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;

            EnsureLoaded();

            return _cache.TryGetValue(id, out WeaponDefinition weapon) ? weapon : null;
        }

        /// <summary>أي سلاح متاح (للاختيار الافتراضي عندما لا يوجد معرّف مطابق).</summary>
        public static WeaponDefinition Any()
        {
            EnsureLoaded();

            foreach (KeyValuePair<string, WeaponDefinition> pair in _cache)
                return pair.Value;

            return _fallback;
        }

        /// <summary>عدد الأسلحة المحمّلة (للتشخيص في الـ HUD).</summary>
        public static int LoadedCount
        {
            get { EnsureLoaded(); return _cache.Count; }
        }

        /// <summary>
        /// يمسح الكاش — يُستدعى عند إعادة إنشاء قاعدة الأسلحة في المحرر.
        /// </summary>
        public static void Invalidate()
        {
            _cache = null;
            _fallback = null;
            _loaded = false;
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;

            _loaded = true;
            _cache = new Dictionary<string, WeaponDefinition>(System.StringComparer.OrdinalIgnoreCase);

            WeaponDefinition[] assets = Resources.LoadAll<WeaponDefinition>(ResourcesFolder);

            for (int i = 0; i < assets.Length; i++)
            {
                WeaponDefinition weapon = assets[i];

                if (weapon == null || string.IsNullOrWhiteSpace(weapon.Id)) continue;

                _cache[weapon.Id] = weapon;
            }

            if (_cache.Count > 0) return;

            // ── احتياط: بندقية افتراضية في الذاكرة ──
            // لا نكتب على القرص: الأصل مؤقت ويُحرَّر مع المشهد.
            _fallback = ScriptableObject.CreateInstance<WeaponDefinition>();

#if UNITY_EDITOR
            _fallback.EditorConfigure(
                "fallback-rifle", "بندقية افتراضية", "Fallback Rifle",
                WeaponCategory.SmallArm, AmmoType.Ball,
                300f, 800f, 715f, 32f, 0.78f, 600f, 30, 2.5f,
                0f, 4f, 0, true, 1990, "FALLBACK");
#endif

            _cache["fallback-rifle"] = _fallback;
        }
    }
}
