#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ArenaSurvivor.Utils;

namespace ArenaSurvivor.Editor
{
    public static class MenuLoadFlowTest
    {
        [MenuItem("Tools/Arena/Teste Menu -> Arena (loja/pausa)")]
        public static void Run() { Prepare(); }

        public static void RunBatch() { Prepare(); }

        private static void Prepare()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var runner = new GameObject("MenuLoadFlowRunner");
            runner.AddComponent<MenuLoadFlowRunner>();
            SessionState.SetBool("MenuLoadFlow.AutoRun", true);
            EditorApplication.EnterPlaymode();
        }
    }
}
#endif