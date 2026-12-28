using UnityEditor;
using UnityEngine;

namespace Expedition
{
    [CustomEditor(typeof(EquipmentDamage))]
    public sealed class EquipmentDamageEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox("공격력 대비 %로 입력하세요. 예: 18.4 → 18.4%\n숙련도는 찌르기와 폭풍의 세트 등급 보정에 사용됩니다.", MessageType.Info);
            Section("검수");
            Row("찌르기", "thrust");
            Row("폭풍 (3스택)", "storm");
            Row("숙련도", "mastery");
            Single("낙뢰 1회 (%)", "boltPercent");
            Section("예술가");
            Row("기본 폭발", "explosion");
            Row("시체 폭발", "corpse");
            Single("걸작 (%)", "masterpiecePercent");
            Section("용사");
            Row("섬광", "flash");
            Row("대섬광", "greatFlash");
            serializedObject.ApplyModifiedProperties();
        }

        static void Section(string title)
        {
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(title, EditorStyles.boldLabel, GUILayout.Width(88));
                foreach (string grade in new[] { "크로니클", "신화", "마스터" })
                    GUILayout.Label(grade, EditorStyles.centeredGreyMiniLabel, GUILayout.MinWidth(48), GUILayout.ExpandWidth(true));
            }
        }

        void Row(string label, string field)
        {
            var rank = serializedObject.FindProperty(field);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label, GUILayout.Width(88));
                foreach (string grade in new[] { "chronicle", "myth", "master" })
                    EditorGUILayout.PropertyField(rank.FindPropertyRelative(grade), GUIContent.none, GUILayout.MinWidth(48));
            }
        }

        void Single(string label, string field)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label, GUILayout.Width(88));
                EditorGUILayout.PropertyField(serializedObject.FindProperty(field), GUIContent.none);
            }
        }
    }
}
