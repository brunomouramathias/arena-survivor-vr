#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using ArenaSurvivor.Core;
using ArenaSurvivor.Player;
using ArenaSurvivor.Weapons;

namespace ArenaSurvivor.Utils
{
    // Prova que a aparência muda de verdade ao trocar de arma:
    // cor do modelo, forma do projétil, escala, rastro e luz.
    // Também salva um close-up de cada arma + projétil em docs/screens/armas/.
    public class WeaponVisualRunner : MonoBehaviour
    {
        public static bool AutoRun => SessionState.GetBool("WeaponVisual.AutoRun", false);

        readonly StringBuilder sb = new StringBuilder();
        int errors;
        Projectile lastSample;

        void Awake() { Application.logMessageReceived += OnLog; }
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

            Difficulty.SelectForSession(GameDifficulty.Medium);
            sb.AppendLine("=== TESTE VISUAL: pistola / escopeta / energia ===");
            sb.AppendLine($"Data: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            yield return new WaitForSecondsRealtime(4f);

            var shooter = FindAnyObjectByType<PlayerShooter>();
            if (shooter == null) { sb.AppendLine("PlayerShooter AUSENTE"); Finish(); yield break; }

            shooter.UnlockWeapon(1);
            shooter.UnlockWeapon(2);

            bool ok1 = false, ok2 = false, ok3 = false;

            yield return CheckWeapon(shooter, 0, "PISTOLA", "visual_pistola.png", r => ok1 = r);
            yield return CheckWeapon(shooter, 1, "ESCOPETA", "visual_escopeta.png", r => ok2 = r);
            yield return CheckWeapon(shooter, 2, "ENERGIA", "visual_energia.png", r => ok3 = r);

            bool ok = ok1 && ok2 && ok3 && errors == 0;
            sb.AppendLine($"\nErros/exceções: {errors}");
            sb.AppendLine($"RESULTADO: {(ok ? "PASS" : "FAIL")}");
            Finish();
        }

        private IEnumerator CheckWeapon(PlayerShooter shooter, int slot, string label, string file, System.Action<bool> result)
        {
            Time.timeScale = 1f;
            if (lastSample != null) { lastSample.gameObject.SetActive(false); lastSample = null; }
            bool equipped = shooter.EquipSlot(slot);
            yield return null;
            yield return null;

            var w = shooter.CurrentWeapon;
            if (!equipped || w == null || w.Data == null)
            {
                sb.AppendLine($"[{label}] equipou={equipped} arma={(w != null ? w.name : "NULA")} => FAIL");
                result(false);
                yield break;
            }

            var data = w.Data;
            Color weaponColor = ReadWeaponTint(w);
            bool colorOk = !data.tintWeapon || Same(weaponColor, data.weaponColor);

            var before = ActiveProjectileIds();
            Vector3 aim = w.transform.position + w.transform.forward * 10f;
            w.TryFire(aim);
            yield return null;

            var spawned = NewProjectiles(before);
            Projectile sample = spawned.Count > 0 ? spawned[0] : null;
            bool countOk = spawned.Count == data.pellets;
            bool kindOk = sample != null && sample.VisualKind == data.projectileKind;
            bool colorProjOk = sample != null && Same(sample.VisualColor, data.projectileColor);
            bool scaleOk = sample != null && Vector3.Distance(sample.VisualScale, data.projectileScale) < 0.01f;

            string meshName = sample != null && sample.GetComponent<MeshFilter>() != null
                ? sample.GetComponent<MeshFilter>().sharedMesh.name : "SEM_MESH";
            string matName = sample != null && sample.GetComponent<MeshRenderer>() != null
                ? sample.GetComponent<MeshRenderer>().sharedMaterial.name : "SEM_MAT";
            bool shapeOk = !data.tintWeapon || meshName.StartsWith("Sphere");
            bool matOk = !data.tintWeapon || matName == "Mat_Projectile_Visual";

            // Congela o projétil escolhido e apaga o flash do cano antes da foto.
            if (sample != null)
            {
                sample.enabled = false;
                var sampleCollider = sample.GetComponent<Collider>();
                if (sampleCollider != null) sampleCollider.enabled = false;
            }

            // o projétil precisa ser visível no close-up; desliga os outros bagos
            for (int i = 0; i < spawned.Count; i++)
                if (spawned[i] != sample) spawned[i].gameObject.SetActive(false);

            yield return new WaitForSeconds(0.12f);
            CaptureShowcase(w, sample, file);
            lastSample = sample;

            bool pass = equipped && colorOk && countOk && kindOk && colorProjOk && scaleOk && shapeOk && matOk;
            string painted = data.tintWeapon ? Hex(weaponColor) : "metal original (sem tint)";
            string expected = data.tintWeapon ? Hex(data.weaponColor) : "metal original";
            sb.AppendLine($"[{label}] equipou={equipped} arma='{w.name}'");
            sb.AppendLine($"  arma: tint={data.tintWeapon} cor={painted} esperada={expected} => {(colorOk ? "PASS" : "FAIL")}");
            sb.AppendLine($"  tiro: tipo={data.projectileKind} cor={Hex(sample != null ? sample.VisualColor : Color.clear)} " +
                          $"escala={(sample != null ? sample.VisualScale.ToString("F2") : "-")} mesh={meshName} mat={matName} " +
                          $"quantidade={spawned.Count}/{data.pellets} => {((countOk && kindOk && colorProjOk && scaleOk && shapeOk && matOk) ? "PASS" : "FAIL")}");
            sb.AppendLine($"  close-up: docs/screens/armas/{file} => {(File.Exists(Path.Combine("docs/screens/armas", file)) ? "PASS" : "FAIL")}");
            sb.AppendLine($"  RESULTADO {label}: {(pass ? "PASS" : "FAIL")}");

            result(pass);
        }

        private static Color ReadWeaponTint(Weapon w)
        {
            var renderer = w.GetComponentInChildren<MeshRenderer>(true);
            if (renderer == null) return Color.clear;

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        private static bool Same(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.02f &&
                   Mathf.Abs(a.g - b.g) < 0.02f &&
                   Mathf.Abs(a.b - b.b) < 0.02f;
        }

        private static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        private static HashSet<int> ActiveProjectileIds()
        {
            var ids = new HashSet<int>();
            foreach (var p in FindObjectsByType<Projectile>(FindObjectsInactive.Exclude))
                ids.Add(p.GetHashCode());
            return ids;
        }

        private static List<Projectile> NewProjectiles(HashSet<int> before)
        {
            var list = new List<Projectile>();
            foreach (var p in FindObjectsByType<Projectile>(FindObjectsInactive.Exclude))
                if (!before.Contains(p.GetHashCode())) list.Add(p);
            return list;
        }

        private void CaptureShowcase(Weapon w, Projectile projectile, string file)
        {
            var main = Camera.main;
            if (main == null) return;

            Directory.CreateDirectory("docs/screens/armas");
            float oldTimeScale = Time.timeScale;
            Time.timeScale = 0f;

            var canvases = new List<Canvas>();
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            {
                if (!canvas.enabled) continue;
                canvas.enabled = false;
                canvases.Add(canvas);
            }

            var hidden = new List<Renderer>();
            var root = w.transform.root;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.transform.IsChildOf(w.transform)) continue;
                if (!renderer.enabled) continue;
                renderer.enabled = false;
                hidden.Add(renderer);
            }

            var animator = w.GetComponentInParent<Animator>();
            bool animatorWasEnabled = animator != null && animator.enabled;
            if (animator != null) animator.enabled = false;

            if (projectile != null)
            {
                projectile.enabled = false;
                var collider = projectile.GetComponent<Collider>();
                if (collider != null) collider.enabled = false;

                var trail = projectile.GetComponent<TrailRenderer>();
                if (trail != null) trail.Clear();

                Vector3 focus = w.transform.position + w.transform.forward * 0.35f;
                projectile.transform.SetPositionAndRotation(
                    focus + w.transform.forward * 0.15f + w.transform.up * 0.04f,
                    w.transform.rotation);
            }

            var camGO = new GameObject("VisualCaptureCam");
            var cam = camGO.AddComponent<Camera>();
            cam.CopyFrom(main);
            cam.targetTexture = null;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.035f, 0.045f, 0.07f, 1f);
            cam.fieldOfView = 50f;

            Vector3 center = w.transform.position + w.transform.forward * 0.35f;
            cam.transform.position = center + w.transform.right * 1.15f + Vector3.up * 0.28f - w.transform.forward * 0.15f;
            cam.transform.LookAt(center);

            var lightGO = new GameObject("VisualCaptureLight");
            var light = lightGO.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Color.white;
            light.intensity = 3.2f;
            light.range = 5f;
            light.transform.position = cam.transform.position + cam.transform.forward * 1.2f;

            int width = 1200, height = 700;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;

            File.WriteAllBytes(Path.Combine("docs/screens/armas", file), tex.EncodeToPNG());

            Destroy(tex);
            Destroy(rt);
            Destroy(lightGO);
            Destroy(camGO);

            if (animator != null) animator.enabled = animatorWasEnabled;
            foreach (var renderer in hidden) renderer.enabled = true;
            foreach (var canvas in canvases) canvas.enabled = true;
            Time.timeScale = oldTimeScale;
        }

        private void Finish()
        {
            Directory.CreateDirectory("docs/screens/armas");
            File.WriteAllText("docs/screens/armas/visual_armas.txt", sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
            SessionState.SetBool("WeaponVisual.AutoRun", false);
            EditorApplication.Exit(0);
        }
    }
}
#endif
