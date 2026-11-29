using System.Collections.Generic;
using UnityEngine;
using ArenaSurvivor.Enemies;

namespace ArenaSurvivor.Weapons
{
    // Projétil poolado — se move, causa dano ao colidir, retorna ao pool.
    // A colisão é feita por VARREDURA a cada frame (cápsula entre a posição anterior
    // e a nova), então a bala nunca "atravessa" o inimigo entre dois frames.
    public class Projectile : MonoBehaviour
    {
        [Header("Acerto")]
        [Tooltip("Raio efetivo da bala — quanto maior, mais fácil acertar")]
        [SerializeField] private float hitRadius = 0.28f;

        [Tooltip("Distância inicial em que paredes são ignoradas (evita o cano encostado na torre comer o tiro)")]
        [SerializeField] private float wallClearance = 0.7f;

        [SerializeField] private GameObject impactPrefab;

        private float speed;
        private float damage;
        private float range;
        private bool  piercing;
        private bool  isEnemyProjectile;
        private float traveled;
        private bool  returned;

        // Direção travada no disparo (espaço do mundo). É ela que manda na trajetória:
        // nada de herdar rotação de pai, então a bala nunca curva.
        private Vector3 flyingDirection = Vector3.forward;

        public Vector3 Direction => flyingDirection;

        // true quando a bala vem do pool da arma (reaproveitada); as dos inimigos são
        // instanciadas na hora e devem ser destruídas ao fim do voo
        public bool IsPooled { get; set; }

        // Identidade visual aplicada pela arma no momento do disparo. Não altera
        // hitRadius, dano, velocidade nem alcance — só a aparência do tiro.
        public ProjectileKind VisualKind => visualKind;
        public Color VisualColor => visualColor;
        public Vector3 VisualScale => visualScale;

        private ProjectileKind visualKind = ProjectileKind.Bullet;
        private Color visualColor = new Color(1f, 0.55f, 0.1f, 1f);
        private Vector3 visualScale = Vector3.one;
        private bool visualConfigured;

        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private TrailRenderer trailRenderer;
        private Light bulletLight;
        private ParticleSystem flames;
        private Mesh defaultMesh;
        private Material originalMaterial;

        private static Mesh sphereMesh;
        private static readonly Dictionary<Vector3, Mesh> scaledSphereMeshes = new Dictionary<Vector3, Mesh>();
        private static Material unlitVisualMaterial;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private MaterialPropertyBlock visualBlock;

        private static readonly Collider[] buffer = new Collider[24];

        private void Awake() => CacheVisuals();

        private static Transform poolHome;

        private static Transform PoolHome()
        {
            if (poolHome != null) return poolHome;
            var go = GameObject.Find("Projectiles_Pool");
            poolHome = go != null ? go.transform : null;
            return poolHome;
        }

        public float HitRadius => hitRadius;

        // Pistola mantém a bala metálica original. Escopeta vira um bago redondo
        // laranja e a arma de energia vira um dardo ciano alongado. A colisão
        // continua usando o mesmo hitRadius — isto é 100% visual.
        public void ApplyVisual(ProjectileKind kind, Color color, Vector3 scale,
                                float trailTime, float trailWidthMultiplier, float lightIntensity)
        {
            CacheVisuals();

            visualKind = kind;
            visualColor = color;
            visualScale = scale;
            visualConfigured = true;

            // A escala é aplicada nos VÉRTICES do mesh, não no Transform.
            // Assim o CapsuleCollider do prefab continua com o mesmo tamanho no mundo
            // e o dano/colisão não mudam — só a aparência do tiro.
            transform.localScale = Vector3.one;

            if (kind == ProjectileKind.Bullet)
            {
                if (meshFilter != null && defaultMesh != null) meshFilter.sharedMesh = defaultMesh;
                if (meshRenderer != null) meshRenderer.sharedMaterial = originalMaterial;
                return;
            }

            if (meshFilter != null) meshFilter.sharedMesh = ScaledSphereMesh(scale);
            if (meshRenderer != null)
            {
                var mat = UnlitVisualMaterial();
                if (mat != null) meshRenderer.sharedMaterial = mat;
                SetRendererColor(meshRenderer, color);
            }

            if (trailRenderer != null)
            {
                trailRenderer.time = Mathf.Max(0.02f, trailTime);
                trailRenderer.widthMultiplier = Mathf.Max(0.02f, trailWidthMultiplier);
                trailRenderer.colorGradient = BuildTrailGradient(color);
                SetRendererColor(trailRenderer, Color.white);
            }

            if (bulletLight != null)
            {
                bulletLight.color = color;
                bulletLight.intensity = Mathf.Max(0f, lightIntensity);
                bulletLight.range = kind == ProjectileKind.EnergyBolt ? 3.2f : 1.8f;
            }

            if (flames != null)
            {
                var main = flames.main;
                main.startColor = color;
                var particleRenderer = flames.GetComponent<ParticleSystemRenderer>();
                if (particleRenderer != null) SetRendererColor(particleRenderer, Color.white);
            }
        }

        private void CacheVisuals()
        {
            if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            if (trailRenderer == null) trailRenderer = GetComponent<TrailRenderer>();
            if (bulletLight == null) bulletLight = GetComponentInChildren<Light>(true);
            if (flames == null) flames = GetComponentInChildren<ParticleSystem>(true);
            if (defaultMesh == null && meshFilter != null) defaultMesh = meshFilter.sharedMesh;
            if (originalMaterial == null && meshRenderer != null) originalMaterial = meshRenderer.sharedMaterial;
        }

        private void SetRendererColor(Renderer renderer, Color color)
        {
            if (visualBlock == null) visualBlock = new MaterialPropertyBlock();
            visualBlock.Clear();
            renderer.GetPropertyBlock(visualBlock);
            visualBlock.SetColor(BaseColorId, color);
            visualBlock.SetColor(ColorId, color);
            renderer.SetPropertyBlock(visualBlock);
        }

        private static Gradient BuildTrailGradient(Color color)
        {
            Color bright = Color.Lerp(Color.white, color, 0.35f);
            Color mid = new Color(color.r, color.g, color.b, 1f);
            Color dim = new Color(color.r * 0.45f, color.g * 0.45f, color.b * 0.45f, 1f);

            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(bright, 0f),
                    new GradientColorKey(mid, 0.25f),
                    new GradientColorKey(dim, 0.75f),
                    new GradientColorKey(dim * 0.25f, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.35f),
                    new GradientAlphaKey(0f, 1f)
                });
            return gradient;
        }

        private static Mesh SphereMesh()
        {
            if (sphereMesh != null) return sphereMesh;

            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphereMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            return sphereMesh;
        }

        // Copia o mesh da esfera e multiplica os vértices pela escala desejada.
        // O Transform fica em 1,1,1 para o collider não encolher/esticar junto.
        private static Mesh ScaledSphereMesh(Vector3 scale)
        {
            if (scaledSphereMeshes.TryGetValue(scale, out var cached) && cached != null) return cached;

            var baseMesh = SphereMesh();
            if (baseMesh == null) return null;

            var mesh = Object.Instantiate(baseMesh);
            mesh.name = "Sphere_Projectile";

            var vertices = baseMesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = Vector3.Scale(vertices[i], scale);

            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            scaledSphereMeshes[scale] = mesh;
            return mesh;
        }

        private static Material UnlitVisualMaterial()
        {
            if (unlitVisualMaterial != null) return unlitVisualMaterial;

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) return null;

            unlitVisualMaterial = new Material(shader) { name = "Mat_Projectile_Visual" };
            unlitVisualMaterial.SetColor("_BaseColor", Color.white);
            unlitVisualMaterial.SetColor("_Color", Color.white);
            return unlitVisualMaterial;
        }

        public void Initialize(float spd, float dmg, float rng, bool pierce, bool enemyProjectile = false)
        {
            speed             = spd;
            damage            = dmg;
            range             = rng;
            piercing          = pierce;
            isEnemyProjectile = enemyProjectile;
            traveled          = 0f;
            returned          = false;
            if (hitRadius < 0.05f) hitRadius = 0.28f;   // seguro contra prefab com valor zerado

            // A bala voa no espaço do mundo: sai de baixo de qualquer pai. Assim nenhuma
            // rotação/movimento de quem atirou pode desviar ou curvar a trajetória.
            if (transform.parent != null) transform.SetParent(null, true);

            // trava a rotação atual como direção de voo (já vem do LookRotation do disparo)
            Vector3 forward = transform.forward;
            flyingDirection = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            transform.rotation = Quaternion.LookRotation(flyingDirection, Vector3.up);

            // o rastro é reaproveitado do pool: limpa para não sair uma linha do tiro anterior
            var trail = GetComponent<TrailRenderer>();
            if (trail != null) trail.Clear();
        }

        private void Update() => Advance(Time.deltaTime);

        // Passo de simulação (público para os testes chamarem com dt fixo)
        public void Advance(float dt)
        {
            if (returned || dt <= 0f) return;

            float dist = speed * dt;

            Vector3 from = transform.position;
            Vector3 to   = from + flyingDirection * dist;
            traveled += dist;

            if (SweepAndHit(from, to)) return;

            transform.position = to;
            transform.rotation = Quaternion.LookRotation(flyingDirection, Vector3.up);

            if (traveled >= range) ReturnToPool();
        }

        // Varre o trecho percorrido procurando alvo; retorna true se acertou algo
        private bool SweepAndHit(Vector3 from, Vector3 to)
        {
            int n;
            if ((to - from).sqrMagnitude < 0.000001f)
                n = Physics.OverlapSphereNonAlloc(from, hitRadius, buffer, ~0, QueryTriggerInteraction.Collide);
            else
                n = Physics.OverlapCapsuleNonAlloc(from, to, hitRadius, buffer, ~0, QueryTriggerInteraction.Collide);

            if (n == 0) return false;

            EnemyBase  hitEnemy  = null;
            Player.PlayerHealth hitPlayer = null;
            bool blocked = false;

            for (int i = 0; i < n; i++)
            {
                var col = buffer[i];
                if (col == null) continue;
                if (col.transform == transform || col.transform.IsChildOf(transform)) continue;

                if (isEnemyProjectile)
                {
                    // Projétil inimigo: atinge o jogador
                    var ph = col.GetComponentInParent<Player.PlayerHealth>();
                    if (ph != null) { hitPlayer = ph; break; }
                }
                else
                {
                    // Projétil do jogador: ignora o próprio jogador
                    if (col.GetComponentInParent<Player.PlayerHealth>() != null) continue;

                    var enemy = col.GetComponentInParent<EnemyBase>();
                    if (enemy != null && !enemy.IsDead) { hitEnemy = enemy; break; }

                    // ignora parede/torre nos primeiros centímetros (cano encostado nela)
                    if ((col.CompareTag("Obstacle") || col.CompareTag("Wall")) && traveled > wallClearance)
                    { blocked = true; break; }
                }
            }

            if (hitPlayer != null)
            {
                hitPlayer.TakeDamage((int)damage);
                ReturnToPool();
                return true;
            }

            if (hitEnemy != null)
            {
                hitEnemy.TakeDamage((int)damage);

                if (piercing) return false;    // continua voando
                ReturnToPool();
                return true;
            }

            if (blocked)
            {
                ReturnToPool();
                return true;
            }

            return false;
        }

        // Mantém o caminho de gatilho como reforço (balas lentas / alvos grandes)
        private void OnTriggerEnter(Collider other)
        {
            if (returned) return;

            if (isEnemyProjectile)
            {
                if (other.CompareTag("Player"))
                {
                    other.GetComponentInParent<Player.PlayerHealth>()?.TakeDamage((int)damage);
                    ReturnToPool();
                }
                return;
            }

            if (other.CompareTag("Enemy"))
            {
                var enemy = other.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead) return;
                enemy.TakeDamage((int)damage);
                if (!piercing) ReturnToPool();
            }
            else if (other.CompareTag("Obstacle") || other.CompareTag("Wall"))
            {
                ReturnToPool();
            }
        }

        private void ReturnToPool()
        {
            if (returned) return;
            returned = true;

            if (impactPrefab != null)
            {
                var fx = Instantiate(impactPrefab, transform.position, Quaternion.LookRotation(-flyingDirection));
                fx.transform.localScale = Vector3.one * 2.2f;   // faíscas visíveis no tamanho do jogo
                if (visualConfigured && visualKind != ProjectileKind.Bullet) TintEffect(fx, visualColor);
                Destroy(fx, 1.2f);
            }

            if (!IsPooled) { Destroy(gameObject); return; }   // bala de inimigo: morre de vez

            gameObject.SetActive(false);

            // volta para a "caixa de balas" (objeto fixo na origem) e fica invisível lá
            var home = PoolHome();
            if (home != null)
            {
                transform.SetParent(home, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }
        }

        // O impacto nasce laranja no prefab; para bago/energia ele acompanha a cor do tiro.
        private static void TintEffect(GameObject fx, Color color)
        {
            if (fx == null) return;

            foreach (var light in fx.GetComponentsInChildren<Light>(true))
                light.color = color;

            var block = new MaterialPropertyBlock();
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.startColor = color;

                var psr = ps.GetComponent<ParticleSystemRenderer>();
                if (psr == null) continue;
                psr.GetPropertyBlock(block);
                block.SetColor(BaseColorId, Color.white);
                block.SetColor(ColorId, Color.white);
                psr.SetPropertyBlock(block);
            }
        }
    }
}
