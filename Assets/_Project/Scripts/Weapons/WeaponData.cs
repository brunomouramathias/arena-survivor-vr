using UnityEngine;

namespace ArenaSurvivor.Weapons
{
    // Aparência do projétil. O dano/colisão continuam iguais; isto muda só o visual.
    public enum ProjectileKind
    {
        Bullet,      // pistola: bala ogival original
        Pellet,      // escopeta: bago redondo e curto
        EnergyBolt   // energia: projétil alongado, ciano e com rastro elétrico
    }

    // Dados configuráveis de uma arma — edite os valores sem tocar em código
    [CreateAssetMenu(fileName = "WeaponData", menuName = "ArenaSurvivor/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        [Header("Identificação")]
        public string weaponName  = "Pistola";
        public Sprite weaponIcon;

        [Header("Dano e Cadência")]
        public float damage       = 18f;
        public float fireRate     = 4f;      // Tiros por segundo
        public int   pellets      = 1;       // Pellets por tiro (escopeta > 1)
        public float spread       = 0f;      // Dispersão em graus

        [Header("Projétil")]
        public GameObject projectilePrefab;
        public float projectileSpeed  = 25f;
        public float projectileRange  = 30f;
        public bool  piercing         = false;  // Perfura inimigos (arma de energia)

        [Header("Identidade visual")]
        [Tooltip("Pinta o modelo da arma com weaponColor (pistola fica com o metal original).")]
        public bool  tintWeapon        = false;
        public Color weaponColor       = Color.white;

        [Header("Visual do projétil")]
        [Tooltip("Muda só a forma/cor do tiro; dano, velocidade e colisão continuam os mesmos.")]
        public ProjectileKind projectileKind = ProjectileKind.Bullet;
        public Color projectileColor         = new Color(1f, 0.55f, 0.1f, 1f);
        public Vector3 projectileScale       = Vector3.one;
        public float projectileTrailTime     = 0.15f;
        public float projectileTrailWidth    = 1f;      // multiplicador da largura original
        public float projectileLightIntensity = 1.8f;

        [Header("Munição")]
        public int   clipSize       = 12;
        public int   reserveAmmo    = -1;   // -1 = infinito
        public float reloadTime     = 1.1f;

        [Header("Loja")]
        public int   unlockCost     = 0;    // 0 = começa desbloqueada
        public bool  startUnlocked  = true;

        [Header("Efeitos")]
        public GameObject muzzleFlashPrefab;
        public AudioClip  shootSFX;
        public AudioClip  reloadSFX;
        public AudioClip  emptySFX;

        [Header("Camera Shake")]
        public float shakeMagnitude = 0.1f;
    }
}
