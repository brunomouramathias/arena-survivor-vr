#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ArenaSurvivor.Utils;

namespace ArenaSurvivor.Editor
{
    public static class WeaponVisualTest
    {
        [MenuItem("Tools/Arena/Teste Visual das Armas")]
        public static void Run() { Prepare(); }

        public static void RunBatch() { Prepare(); }

        private static void Prepare()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Arena.unity", OpenSceneMode.Single);
            var runner = new GameObject("WeaponVisualRunner");
            runner.AddComponent<WeaponVisualRunner>();
            SessionState.SetBool("WeaponVisual.AutoRun", true);
            EditorApplication.EnterPlaymode();
        }
    }
}
#endif
