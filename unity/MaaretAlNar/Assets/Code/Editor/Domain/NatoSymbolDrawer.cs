using MaN.Domain.Definitions;
using MaN.Domain.Model;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Domain
{
    /// <summary>
    /// نافذة معاينة/اختبار رموز NATO APP-6.
    ///
    /// المسار: MaN → Phase 2 → NATO Symbol Preview
    /// </summary>
    public sealed class NatoSymbolDrawer : EditorWindow
    {
        private Affiliation _affiliation = Affiliation.Friendly;
        private UnitRole _role = UnitRole.Infantry;
        private EchelonType _echelon = EchelonType.Company;

        private string _code = "SFG4CI---------";
        private string _parseResult = "";

        [MenuItem("MaN/Phase 2/NATO Symbol Preview", priority = 14)]
        public static void Open()
        {
            var window = GetWindow<NatoSymbolDrawer>("NATO Symbol");
            window.minSize = new Vector2(380, 320);
        }

        private void OnGUI()
        {
            GUILayout.Label("مولّد رمز NATO APP-6", EditorStyles.boldLabel);
            _affiliation = (Affiliation)EditorGUILayout.EnumPopup("الانتماء", _affiliation);
            _role = (UnitRole)EditorGUILayout.EnumPopup("الوظيفة", _role);
            _echelon = (EchelonType)EditorGUILayout.EnumPopup("المستوى", _echelon);

            var symbol = new NatoSymbol(_affiliation, _role, _echelon);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("الرمز:", symbol.ToCode());
            EditorGUILayout.LabelField("العرض:", symbol.ToDisplayString());

            DrawPreview(symbol);

            EditorGUILayout.Space();
            GUILayout.Label("محلّل رمز", EditorStyles.boldLabel);
            _code = EditorGUILayout.TextField("الرمز", _code);

            if (GUILayout.Button("تحليل"))
            {
                if (NatoSymbol.TryParse(_code, out NatoSymbol parsed, out string error))
                {
                    _parseResult = $"✅ {parsed.ToDisplayString()}\nRole={parsed.Role}, Echelon={parsed.Echelon}, Affiliation={parsed.Affiliation}";
                }
                else
                {
                    _parseResult = $"❌ {error}";
                }
            }

            if (!string.IsNullOrEmpty(_parseResult))
                EditorGUILayout.HelpBox(_parseResult, MessageType.None);
        }

        private void DrawPreview(NatoSymbol symbol)
        {
            var rect = GUILayoutUtility.GetRect(120, 80, GUILayout.Width(120));
            EditorGUI.DrawRect(rect, new Color(0.12f, 0.14f, 0.18f));

            // الإطار
            Color frameColor = symbol.Affiliation == Affiliation.Friendly
                ? new Color(0.2f, 0.5f, 1f)
                : symbol.Affiliation == Affiliation.Hostile
                    ? new Color(1f, 0.3f, 0.3f)
                    : new Color(1f, 0.9f, 0.2f);

            var inner = new Rect(rect.x + 10, rect.y + 10, rect.width - 20, rect.height - 20);
            DrawRectOutline(inner, frameColor, 2f);
            GUI.Label(new Rect(inner.x, inner.y + 4, inner.width, 24), symbol.EchelonMark, CenteredStyle());
            GUI.Label(new Rect(inner.x, inner.yMax - 28, inner.width, 24), symbol.FunctionCode, CenteredStyle());
        }

        private static void DrawRectOutline(Rect r, Color color, float thickness)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, thickness), color);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
            EditorGUI.DrawRect(new Rect(r.x, r.y, thickness, r.height), color);
            EditorGUI.DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
        }

        private static GUIStyle CenteredStyle() => new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };
    }
}
