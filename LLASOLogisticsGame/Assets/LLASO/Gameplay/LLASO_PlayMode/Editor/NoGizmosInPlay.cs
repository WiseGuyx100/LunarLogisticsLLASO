#if UNITY_EDITOR
using System;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace LLASO.PlayMode
{
    // Unity can draw its own marks over the game: a "T" at every text, a speaker, a lamp, and colored boxes around the zones. They come
    // from the Gizmos button at the top right of the Game window, and are only seen inside Unity. They are switched off whenever Play
    // starts. The Gizmos button switches them on again until the next Play. The "T" icons are off in the Scene view as well.
    [InitializeOnLoad]
    public static class NoGizmosInPlay
    {
        static NoGizmosInPlay()
        {
            EditorApplication.playModeStateChanged += change => { if (change == PlayModeStateChange.EnteredPlayMode) Clean(); };
            EditorApplication.delayCall += NoTextIcons;
        }

        static void Clean()
        {
            NoTextIcons();
            // The Game window is not public, so this asks for it by name. When Unity changes that, nothing happens.
            Type game = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            PropertyInfo marks = game != null ? game.GetProperty("drawGizmos", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (marks == null || marks.PropertyType != typeof(bool) || !marks.CanWrite) return;
            foreach (UnityEngine.Object window in Resources.FindObjectsOfTypeAll(game))
            {
                if (!(bool)marks.GetValue(window, null)) continue;
                marks.SetValue(window, false, null);
                ((EditorWindow)window).Repaint();
            }
        }

        static void NoTextIcons()
        {
            foreach (Type text in new[] { typeof(TextMeshPro), typeof(TextMeshProUGUI) })
            {
                GizmoInfo info;
                if (GizmoUtility.TryGetGizmoInfo(text, out info) && info.hasIcon && info.iconEnabled) GizmoUtility.SetIconEnabled(text, false);
            }
        }
    }
}
#endif
