using System.Collections.Generic;
using MaN.Map.Dem;
using MaN.Map.Georeference;
using MaN.Map.Runtime;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Map
{
    /// <summary>
    /// فاليديتور بيانات الخريطة: يفحص كل MapDefinition في المشروع ويتحقق من:
    ///   - صحة MapAnchor.
    ///   - وجود ملف DEM أو تفعيل البديل الإجرائي.
    ///   - تطابق أبعاد DEM مع الـ anchor (إن وُجد الملف).
    ///   - وجود الإسناد (Attribution).
    ///
    /// المسار: MaN → Phase 1 → Validate Map Data
    /// </summary>
    public static class MapDataValidator
    {
        [MenuItem("MaN/Phase 1/Validate Map Data", priority = 4)]
        public static void ValidateAll()
        {
            string[] guids = AssetDatabase.FindAssets("t:MapDefinition");
            if (guids.Length == 0)
            {
                Debug.LogWarning("[MapDataValidator] لا توجد MapDefinition في المشروع.");
                return;
            }

            var errors = new List<string>();
            var warnings = new List<string>();

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var def = AssetDatabase.LoadAssetAtPath<MapDefinition>(path);
                if (def == null) continue;

                string label = def.Anchor != null ? def.Anchor.Id : path;

                if (!def.IsValid(out string defError))
                {
                    errors.Add($"{label}: {defError}");
                    continue;
                }

                // DEM
                string metaPath = DemLoader.ResolvePath(def.DemMetadataRelativePath);
                if (!System.IO.File.Exists(metaPath))
                {
                    if (def.AllowProceduralFallback)
                        warnings.Add($"{label}: DEM غير موجود، سيُستخدم البديل الإجرائي ({def.DemMetadataRelativePath}).");
                    else
                        errors.Add($"{label}: DEM غير موجود والبديل معطّل: {metaPath}");
                }
                else
                {
                    try
                    {
                        DemMetadata meta = DemLoader.LoadMetadata(metaPath);
                        if (!meta.IsValid(out string metaError))
                            errors.Add($"{label}: metadata غير صالح — {metaError}");
                        else if (!DemLoader.MatchesAnchor(meta, def.Anchor))
                            warnings.Add($"{label}: DEM لا يطابق الساحة (مركز/حجم).");
                    }
                    catch (System.Exception ex)
                    {
                        errors.Add($"{label}: فشل قراءة DEM — {ex.Message}");
                    }
                }

                // إسناد
                if (string.IsNullOrWhiteSpace(def.AttributionText))
                    warnings.Add($"{label}: نص الإسناد (Attribution) فارغ — مطلوب قانونيًا.");
            }

            foreach (string error in errors) Debug.LogError($"[MapDataValidator] ❌ {error}");
            foreach (string warning in warnings) Debug.LogWarning($"[MapDataValidator] ⚠️ {warning}");

            Debug.Log($"[MapDataValidator] انتهى — {errors.Count} أخطاء، {warnings.Count} تحذيرات.");
            EditorUtility.DisplayDialog(
                "نتيجة التحقق",
                $"فحص {guids.Length} تعريف خريطة.\n\n" +
                $"أخطاء: {errors.Count}\nتحذيرات: {warnings.Count}\n\n" +
                (errors.Count > 0 ? "راجع Console للتفاصيل." : "البيانات صالحة للاستخدام."),
                "حسنًا");
        }
    }
}
