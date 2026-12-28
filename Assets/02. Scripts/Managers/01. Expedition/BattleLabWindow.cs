#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Expedition
{
    public sealed class BattleLabWindow : EditorWindow
    {
        Vector2 scroll;
        ExpeditionBattle battle;
        [System.NonSerialized] Font labFont;

        void OnDisable()
        {
            if (labFont) DestroyImmediate(labFont);
        }

        void OnInspectorUpdate() => Repaint();
        void OnGUI()
        {
            if (!battle || !battle.LabReady)
                battle = System.Array.Find(FindObjectsByType<ExpeditionBattle>(FindObjectsSortMode.None),x=>x.LabReady);
            if (!battle)
            {
                EditorGUILayout.HelpBox("Expedition Test Scene을 열고 Play를 실행하세요.",MessageType.Info);
                return;
            }
            // Keep Korean glyphs off the editor's shared fallback font atlas.
            if (!labFont)
                labFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 12);

            var label = GUI.skin.label;
            var previousFont = label.font;
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                try
                {
                    if (labFont) label.font = labFont;
                    battle.LabPanel();
                }
                finally
                {
                    label.font = previousFont;
                }
            }
        }
    }
}
#endif
