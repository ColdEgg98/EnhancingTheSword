#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Expedition
{
    public sealed class BattleLabWindow : EditorWindow
    {
        Vector2 scroll;
        ExpeditionBattle battle;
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
            scroll=EditorGUILayout.BeginScrollView(scroll);
            battle.LabPanel();
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
