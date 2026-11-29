using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ArenaSurvivor.Core;
using ArenaSurvivor.Player;

namespace ArenaSurvivor.UI
{
    // Tela de pausa da arena — construída por código, sem prefab.
    //
    // ESC alterna pausa/continua. A pausa mostra três saídas: continuar,
    // reiniciar a partida ou encerrar e voltar para a tela inicial.
    // O tempo é controlado pelo GameManager (GameState.Paused => timeScale 0).
    public class PauseScreen : MonoBehaviour
    {
        public static PauseScreen Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            // Mesma armadilha da loja: a primeira cena é o MainMenu, então o ESC
            // não teria tela de pausa quando a Arena fosse carregada por LoadScene.
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Arena") return;
            if (Instance != null) return;

            var go = new GameObject("PauseScreen");
            go.AddComponent<PauseScreen>();
        }

        private Canvas     canvas;
        private GameObject root;
        private bool       built;

        public bool IsVisible => root != null && root.activeInHierarchy;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
            Hide();
        }

        private void OnEnable()  { GameManager.OnGameStateChanged += HandleState; }
        private void OnDisable() { GameManager.OnGameStateChanged -= HandleState; }

        private void Start()
        {
            HandleState(GameManager.Instance != null ? GameManager.Instance.CurrentState : GameState.Playing);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) TogglePause();
        }

        // Mesmo caminho usado pelo ESC; público para o teste de regressão validar a regra.
        public void TogglePause()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            // Na loja o tempo já está parado e ela tem botão próprio;
            // no fim de jogo quem manda é o painel de vitória/derrota.
            if (gm.CurrentState == GameState.Playing) Pause();
            else if (gm.CurrentState == GameState.Paused) Resume();
        }

        private void HandleState(GameState state)
        {
            if (state == GameState.Paused) Show();
            else Hide();
        }

        public void Pause()
        {
            GameManager.Instance?.SetState(GameState.Paused);
        }

        public void Resume()
        {
            PlayerShooter.BlockInput(0.25f);
            GameManager.Instance?.SetState(GameState.Playing);
        }

        public void Restart()
        {
            GameManager.Instance?.RestartGame();
        }

        public void GoToMenu()
        {
            GameManager.Instance?.GoToMenu();
        }

        private void Show()
        {
            if (!built) Build();
            EnsureCamera();
            root.SetActive(true);

            Cursor.visible   = true;
            Cursor.lockState = CursorLockMode.None;
        }

        private void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        private void EnsureCamera()
        {
            if (canvas == null) return;
            if (canvas.worldCamera == null) canvas.worldCamera = Camera.main;
        }

        // ── construção da UI ─────────────────────────────────────────────────
        private void Build()
        {
            if (built) return;
            built = true;

            var canvasGO = new GameObject("Canvas_Pause", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform, false);

            canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode  = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 0.4f;   // à frente da câmera (near clip = 0.3) e da loja
            canvas.sortingOrder  = 500;

            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight  = 0.5f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            root = new GameObject("Root", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(canvasGO.transform, false);
            var rrt = root.GetComponent<RectTransform>();
            rrt.anchorMin = Vector2.zero;
            rrt.anchorMax = Vector2.one;
            rrt.offsetMin = rrt.offsetMax = Vector2.zero;
            var bg = root.GetComponent<Image>();
            bg.color = new Color(0.02f, 0.02f, 0.05f, 0.78f);
            bg.raycastTarget = true;

            var card = MakePanel(root.transform, new Color(0.07f, 0.09f, 0.16f, 0.98f), new Vector2(760f, 620f));

            MakeText(card.transform, font, "JOGO PAUSADO", 50, new Color(1f, 0.88f, 0.55f), new Vector2(0f, 240f), new Vector2(700f, 70f));
            MakeText(card.transform, font, "O tempo parou. Escolha uma opção.", 25, new Color(0.78f, 0.82f, 0.92f), new Vector2(0f, 185f), new Vector2(700f, 40f));

            MakeButton(card.transform, font, "CONTINUAR", new Vector2(0f, 90f), new Vector2(560f, 88f),
                       new Color(0.16f, 0.48f, 0.34f), Resume);
            MakeButton(card.transform, font, "REINICIAR PARTIDA", new Vector2(0f, -15f), new Vector2(560f, 88f),
                       new Color(0.80f, 0.46f, 0.13f), Restart);
            MakeButton(card.transform, font, "SAIR PARA O MENU", new Vector2(0f, -120f), new Vector2(560f, 88f),
                       new Color(0.52f, 0.15f, 0.18f), GoToMenu);

            MakeText(card.transform, font, "ESC também retoma o jogo", 22, new Color(0.62f, 0.68f, 0.80f), new Vector2(0f, -225f), new Vector2(700f, 36f));
        }

        private static GameObject MakePanel(Transform parent, Color color, Vector2 size)
        {
            var go = new GameObject("Card", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static Button MakeButton(Transform parent, Font font, string content, Vector2 pos,
                                         Vector2 size, Color color, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            var img = go.GetComponent<Image>();
            img.color = color;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(action);

            var colors = btn.colors;
            colors.normalColor      = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor     = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor    = new Color(0.45f, 0.45f, 0.5f, 0.6f);
            btn.colors = colors;

            var text = MakeText(go.transform, font, content, 30, Color.white, Vector2.zero, size * 0.95f);
            text.raycastTarget = false;
            return btn;
        }

        private static Text MakeText(Transform parent, Font font, string content, int size, Color color,
                                     Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;

            var t = go.GetComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow   = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
