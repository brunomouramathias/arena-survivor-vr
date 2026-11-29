#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEditor;
using ArenaSurvivor.Core;
using ArenaSurvivor.UI;

namespace ArenaSurvivor.Utils
{
    // Prova do fluxo de pausa: ESC/estado pausado -> tela com 3 opções ->
    // CONTINUAR volta ao combate e SAIR PARA O MENU encerra na tela inicial.
    public class PauseFlowRunner : MonoBehaviour
    {
        public static bool AutoRun => SessionState.GetBool("PauseFlow.AutoRun", false);

        readonly StringBuilder sb = new StringBuilder();
        int errors;

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Application.logMessageReceived += OnLog;
        }

        void OnDestroy() { Application.logMessageReceived -= OnLog; }

        void OnLog(string c, string s, LogType t)
        {
            if (t == LogType.Error || t == LogType.Exception)
            {
                if (s.Contains("UnityEditor.Search")) return;
                errors++;
                if (errors <= 10) sb.AppendLine($"  [ERRO] {s.Replace("\n", " ")}");
            }
        }

        private IEnumerator Start()
        {
            if (!AutoRun) { enabled = false; yield break; }

            sb.AppendLine("=== TESTE: pausa (ESC) -> continuar / sair para o menu ===");
            sb.AppendLine($"Data: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            yield return new WaitForSecondsRealtime(3f);

            var gm = GameManager.Instance;
            bool startOk = gm != null && gm.CurrentState == GameState.Playing &&
                           Mathf.Approximately(Time.timeScale, 1f);
            sb.AppendLine($"[1] arena em combate: estado={gm?.CurrentState} timeScale={Time.timeScale} => {(startOk ? "PASS" : "FAIL")}");

            // ── 2) pausa ─────────────────────────────────────────────────────
            gm?.SetState(GameState.Paused);
            yield return new WaitForSecondsRealtime(0.4f);

            var pause = PauseScreen.Instance;
            int buttons = pause != null ? pause.GetComponentsInChildren<Button>(true).Length : 0;
            bool pauseOk = gm != null && gm.CurrentState == GameState.Paused &&
                           Mathf.Approximately(Time.timeScale, 0f) &&
                           pause != null && pause.IsVisible && buttons >= 3;
            sb.AppendLine($"[2] pausa: estado={gm?.CurrentState} timeScale={Time.timeScale} tela={pause?.IsVisible} botões={buttons} => {(pauseOk ? "PASS" : "FAIL")}");

            if (pause != null && pause.IsVisible)
            {
                foreach (var t in pause.GetComponentsInChildren<Text>(true))
                    if (t.gameObject.activeInHierarchy) sb.AppendLine($"      '{t.text}'");
                Capture("01_pausa.png");
            }

            // ── 3) CONTINUAR volta ao combate ───────────────────────────────
            bool continueClicked = ClickByRaycast(FindButton(pause, "CONTINUAR"));
            yield return new WaitForSecondsRealtime(0.6f);
            bool resumeOk = gm != null && gm.CurrentState == GameState.Playing &&
                            Mathf.Approximately(Time.timeScale, 1f) &&
                            pause != null && !pause.IsVisible;
            sb.AppendLine($"[3] continuar: clique={continueClicked} estado={gm?.CurrentState} timeScale={Time.timeScale} tela={pause?.IsVisible} => {(resumeOk ? "PASS" : "FAIL")}");

            // ── 4) pausa de novo e SAIR PARA O MENU ─────────────────────────
            gm?.SetState(GameState.Paused);
            yield return new WaitForSecondsRealtime(0.4f);
            bool menuClicked = ClickByRaycast(FindButton(pause, "SAIR PARA O MENU"));
            yield return new WaitForSecondsRealtime(1.8f);

            bool menuOk = SceneManager.GetActiveScene().name == "MainMenu" &&
                          Mathf.Approximately(Time.timeScale, 1f) &&
                          gm != null && gm.CurrentState == GameState.Menu;
            sb.AppendLine($"[4] sair para o menu: clique={menuClicked} cena={SceneManager.GetActiveScene().name} estado={gm?.CurrentState} timeScale={Time.timeScale} => {(menuOk ? "PASS" : "FAIL")}");

            sb.AppendLine($"\nErros/exceções: {errors}");
            sb.AppendLine($"RESULTADO: {(startOk && pauseOk && continueClicked && resumeOk && menuClicked && menuOk && errors == 0 ? "PASS" : "FAIL")}");
            Finish();
        }

        private static Button FindButton(PauseScreen pause, string label)
        {
            if (pause == null) return null;
            foreach (var b in pause.GetComponentsInChildren<Button>(true))
            {
                var t = b.GetComponentInChildren<Text>(true);
                if (t != null && t.text.Contains(label)) return b;
            }
            return null;
        }

        private bool ClickByRaycast(Button btn)
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (btn == null || es == null) return false;

            var rt = (RectTransform)btn.transform;
            Vector3 screen = RectTransformUtility.WorldToScreenPoint(Camera.main, rt.TransformPoint(rt.rect.center));
            var data = new UnityEngine.EventSystems.PointerEventData(es) { position = screen };

            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(data, hits);
            bool hitButton = hits.Exists(h => h.gameObject == btn.gameObject) ||
                             hits.Exists(h => h.gameObject.transform.IsChildOf(btn.transform));
            if (!hitButton) return false;

            UnityEngine.EventSystems.ExecuteEvents.Execute(btn.gameObject, data,
                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            return true;
        }

        private void Capture(string name)
        {
            Directory.CreateDirectory("docs/screens/pausa");
            ScreenCapture.CaptureScreenshot(Path.Combine("docs/screens/pausa", name));
        }

        private void Finish()
        {
            Directory.CreateDirectory("docs/screens/pausa");
            File.WriteAllText("docs/screens/pausa/pausa.txt", sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
            SessionState.SetBool("PauseFlow.AutoRun", false);
            EditorApplication.Exit(0);
        }
    }
}
#endif
