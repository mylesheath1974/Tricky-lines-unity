#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace AlpineShred.Editor
{
    public static class AutopilotTrickDemoMenu
    {
        [MenuItem("Alpine Shred/Run Trick Demo")]
        public static void RunTrickDemo()
        {
            if (!EditorApplication.isPlaying)
            {
                AutopilotTrickDemo.RequestedFromMenu = true;
                AutopilotTrickDemo.WriteRequestFlag();
                EditorApplication.isPlaying = true;
                return;
            }

            AutopilotTrickDemo demo = Object.FindObjectOfType<AutopilotTrickDemo>();
            if (demo == null)
            {
                GameObject go = new GameObject("AutopilotTrickDemo");
                demo = go.AddComponent<AutopilotTrickDemo>();
            }
            demo.StartDemo();
        }
    }
}
#endif
