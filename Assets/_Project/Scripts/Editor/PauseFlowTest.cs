#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ArenaSurvivor.Utils;

namespace ArenaSurvivor.Editor
{
    public static class PauseFlowTest
    {
        [MenuItem("Tools/Arena/Teste Pausa (ESC -> menu)")]
        public static void Run() { Prepare(); }

        public static void RunBatch() { Prepare(); }

        private static void Prepare()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Arena.unity", OpenSceneMode.Single);
            var runner = new GameObject("PauseFlowRunner");
            runner.AddComponent<PauseFlowRunner>();
            SessionState.SetBool("PauseFlow.AutoRun", true);
            EditorApplication.EnterPlaymode();
        }
    }
}
#endif
