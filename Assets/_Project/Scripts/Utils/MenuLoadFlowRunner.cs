#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using ArenaSurvivor.Core;
using ArenaSurvivor.UI;

namespace ArenaSurvivor.Utils
{
    // Regressão do bug real: a sessão começa no MainMenu e a Arena é carregada
    // por SceneManager.LoadScene. O RuntimeInitializeOnLoadMethod só roda na
    // primeira cena; sem o bootstrap por sceneLoaded, loja e pausa não existiam.
    public class MenuLoadFlowRunner : MonoBehaviour
    {
        static bool AutoRun => SessionState.GetBool("MenuLoadFlow.AutoRun", false);

        readonly StringBuilder sb = new StringBuilder();
        int errors;

        void Awake()
        {
            if (!AutoRun) { enabled = false; return; }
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

        IEnumerator Start()
        {
            if (!AutoRun) { enabled = false; yield break; }
            Difficulty.SelectForSession(GameDifficulty.Medium);

            sb.AppendLine("=== TESTE: MainMenu -> Arena (loja e pausa criadas no LoadScene) ===");
            sb.AppendLine($"Data: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            yield return new WaitForSecondsRealtime(1.5f);

            var gm = GameManager.Instance;
            bool menuStart = SceneManager.GetActiveScene().name == "MainMenu";
            sb.AppendLine($"[1] sessão começou no menu: cena={SceneManager.GetActiveScene().name} gm={(gm != null)} => {(menuStart && gm != null ? "PASS" : "FAIL")}");

            bool menuScreens = ShopScreen.Instance == null && PauseScreen.Instance == null;
            sb.AppendLine($"[2] menu sem telas da arena: loja={(ShopScreen.Instance != null)} pausa={(PauseScreen.Instance != null)} => {(menuScreens ? "PASS" : "FAIL")}");

            gm.StartGame();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 15f &&
                   (SceneManager.GetActiveScene().name != "Arena" || gm.CurrentState != GameState.Playing))
                yield return null;
            yield return new WaitForSecondsRealtime(0.5f);

            bool arena = SceneManager.GetActiveScene().name == "Arena";
            bool playing = gm.CurrentState == GameState.Playing && Mathf.Approximately(Time.timeScale, 1f);
            sb.AppendLine($"[3] arena carregada: cena={SceneManager.GetActiveScene().name} estado={gm.CurrentState} timeScale={Time.timeScale} => {(arena && playing ? "PASS" : "FAIL")}");

            bool shopExists = ShopScreen.Instance != null;
            bool pauseExists = PauseScreen.Instance != null;
            sb.AppendLine($"[4] telas criadas após LoadScene: loja={shopExists} pausa={pauseExists} => {(shopExists && pauseExists ? "PASS" : "FAIL")}");

            var legacyUI = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
            sb.AppendLine($"[4b] UIManager legado: objeto={(legacyUI != null ? legacyUI.gameObject.name : "-")} ativoNaHierarquia={(legacyUI != null && legacyUI.gameObject.activeInHierarchy)} componente={(legacyUI != null && legacyUI.enabled)}");

            bool pauseOk = false;
            if (pauseExists)
            {
                PauseScreen.Instance.TogglePause();
                yield return new WaitForSecondsRealtime(0.2f);
                pauseOk = gm.CurrentState == GameState.Paused &&
                          Mathf.Approximately(Time.timeScale, 0f) &&
                          PauseScreen.Instance.IsVisible;
                sb.AppendLine($"[5] pausa funciona: estado={gm.CurrentState} timeScale={Time.timeScale} tela={PauseScreen.Instance.IsVisible} => {(pauseOk ? "PASS" : "FAIL")}");

                PauseScreen.Instance.TogglePause();
                yield return new WaitForSecondsRealtime(0.2f);
                bool resumed = gm.CurrentState == GameState.Playing && Mathf.Approximately(Time.timeScale, 1f);
                sb.AppendLine($"[6] retomou: estado={gm.CurrentState} timeScale={Time.timeScale} => {(resumed ? "PASS" : "FAIL")}");
                pauseOk &= resumed;
            }

            bool shopOk = false;
            if (shopExists)
            {
                gm.SetState(GameState.Shop);
                yield return new WaitForSecondsRealtime(0.2f);
                shopOk = gm.CurrentState == GameState.Shop &&
                         Mathf.Approximately(Time.timeScale, 0f) &&
                         ShopScreen.Instance.IsVisible;
                sb.AppendLine($"[7] loja abre: estado={gm.CurrentState} timeScale={Time.timeScale} tela={ShopScreen.Instance.IsVisible} => {(shopOk ? "PASS" : "FAIL")}");

                ShopScreen.Instance.Close();
                yield return new WaitForSecondsRealtime(0.2f);
                bool closed = gm.CurrentState == GameState.Playing && Mathf.Approximately(Time.timeScale, 1f);
                sb.AppendLine($"[8] loja fecha: estado={gm.CurrentState} timeScale={Time.timeScale} => {(closed ? "PASS" : "FAIL")}");
                shopOk &= closed;
            }

            // ── segunda partida: menu -> arena de novo (Instance estática não pode enganar) ──
            gm.GoToMenu();
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 10f && SceneManager.GetActiveScene().name != "MainMenu")
                yield return null;
            yield return new WaitForSecondsRealtime(0.3f);

            gm.StartGame();
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 15f &&
                   (SceneManager.GetActiveScene().name != "Arena" || gm.CurrentState != GameState.Playing))
                yield return null;
            yield return new WaitForSecondsRealtime(0.5f);

            bool secondOk = SceneManager.GetActiveScene().name == "Arena" &&
                            gm.CurrentState == GameState.Playing &&
                            Mathf.Approximately(Time.timeScale, 1f) &&
                            ShopScreen.Instance != null && PauseScreen.Instance != null;
            sb.AppendLine($"[9] segunda partida: cena={SceneManager.GetActiveScene().name} estado={gm.CurrentState} loja={(ShopScreen.Instance != null)} pausa={(PauseScreen.Instance != null)} => {(secondOk ? "PASS" : "FAIL")}");

            bool pass = menuStart && gm != null && menuScreens && arena && playing &&
                        shopExists && pauseExists && pauseOk && shopOk && secondOk && errors == 0;
            sb.AppendLine();
            sb.AppendLine($"Erros/exceções: {errors}");
            sb.AppendLine($"RESULTADO: {(pass ? "PASS" : "FAIL")}");

            Directory.CreateDirectory("docs/screens/fluxo");
            File.WriteAllText("docs/screens/fluxo/menu_arena.txt", sb.ToString());
            Finish();
        }

        static void Finish()
        {
#if UNITY_EDITOR
            EditorApplication.ExitPlaymode();
            EditorApplication.delayCall += () => UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
#endif