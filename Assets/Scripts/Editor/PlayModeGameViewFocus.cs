#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace AlpineShred.Editor
{
    /// <summary>
    /// Keyboard steering only reaches the Game view. Focus that view as soon
    /// as Play Mode starts so A/D and the arrow keys drive Jett.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeGameViewFocus
    {
        static PlayModeGameViewFocus()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.delayCall += FocusGameView;
        }

        private static void FocusGameView()
        {
            System.Type gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameViewType == null) return;
            EditorWindow gameView = EditorWindow.GetWindow(gameViewType);
            if (gameView != null) gameView.Focus();
        }
    }
}
#endif
