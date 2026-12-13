using MaN.Map.Georeference;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Map
{
    /// <summary>
    /// Inspecotr مخصص لـ MapAnchor: يعرض معلومات مشتقة (عرض/طول بالمتر، إحداثيات الزوايا)
    /// وأزرار سريعة (نسخ lat/lon، فتح خرائط).
    ///
    /// لا يعدّل القيم المحفوظة — عرض فقط + أدوات مساعدة.
    /// </summary>
    [CustomEditor(typeof(MapAnchor))]
    public sealed class MapAnchorInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var anchor = (MapAnchor)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("معلومات مشتقة", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("الأبعاد", $"{anchor.WidthMeters:F0} × {anchor.HeightMeters_:F0} m");

            if (anchor.IsValid(out string error))
            {
                GeoPoint[] corners = anchor.GetCornerPoints();
                EditorGUILayout.LabelField("الزوايا (SW, SE, NE, NW):");
                foreach (GeoPoint c in corners)
                    EditorGUILayout.LabelField("   ", c.ToString());

                EditorGUILayout.Space();
                if (GUILayout.Button("نسخ الإحداثيات (lat,lon)"))
                {
                    EditorGUIUtility.systemCopyBuffer = $"{anchor.LatitudeDeg:F6}, {anchor.LongitudeDeg:F6}";
                    Debug.Log("[MapAnchor] نُسخت الإحداثيات.");
                }

                if (GUILayout.Button("فتح في OpenStreetMap"))
                    Application.OpenURL(
                        $"https://www.openstreetmap.org/#map=13/{anchor.LatitudeDeg:F5}/{anchor.LongitudeDeg:F5}");

                if (GUILayout.Button("فتح في Google Maps (مرجع فقط)"))
                    Application.OpenURL(
                        $"https://www.google.com/maps/@{anchor.LatitudeDeg:F5},{anchor.LongitudeDeg:F5},13z");
            }
            else
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "لتبديل الساحة: استبدل هذا الـ asset في MapDefinition. لا حاجة لتعديل كود.",
                MessageType.None);
        }
    }
}
