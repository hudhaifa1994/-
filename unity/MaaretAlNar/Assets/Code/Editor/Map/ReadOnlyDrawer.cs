using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Map
{
    /// <summary>
    /// PropertyDrawer للسمة ReadOnly — تعطيل التعديل في الـ Inspector.
    /// </summary>
    [CustomPropertyDrawer(typeof(MaN.Map.Georeference.ReadOnlyAttribute))]
    public sealed class ReadOnlyDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUI.PropertyField(position, property, label, true);
        }
    }
}
