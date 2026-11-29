# Tiro nos inimigos — por que não morriam e o que mudou

## Causa raiz (encontrada nos prefabs)

`Assets/_Project/Prefabs/Projectile_Player.prefab`:

| Componente | Valor antigo | Problema |
|---|---|---|
| CapsuleCollider | `isTrigger: 1`, raio **0,08** | bala muito fina |
| Rigidbody | `isKinematic: 1`, `collisionDetection: 0` (Discrete) | física não varre o caminho |
| Movimento | `transform.Translate` a **25 m/s** | anda ~0,42 m por frame |

Com isso a bala **atravessava** o inimigo entre dois frames (tunneling): o evento
`OnTriggerEnter` simplesmente não acontecia. Pior nos bruxos, que têm o corpo estreito
(cápsula de raio 0,42). Resultado: dava para atirar à vontade e a vida não caía.

## Correções

### 1. Colisão por varredura (`Weapons/Projectile.cs`)

O projétil não depende mais de `OnTriggerEnter`. A cada frame ele varre o trecho percorrido:

```csharp
Physics.OverlapCapsuleNonAlloc(from, to, hitRadius, ...)   // raio 0,28 m
```

- pega `EnemyBase` no `GetComponentInParent` (funciona com colisor no filho),
- **nunca** atravessa o alvo, mesmo a 25–60 m/s,
- ignora o próprio jogador,
- parede/obstáculo ainda bloqueia — mas só depois de 0,7 m
  (`wallClearance`), para o cano encostado numa torre não "comer" o tiro,
- mantém o `OnTriggerEnter` como reforço e um guarda (`returned`) contra dano duplo.

`Advance(dt)` é público, então os testes simulam o voo com passo fixo.

### 2. Bala mais "gorda"

`hitRadius = 0,28 m` (antes o colisor tinha 0,08 m). O raio efetivo de acerto é
~3,5× maior, sem virar um tiro teleguiado.

### 3. Tiro reto (sem mira assistida)

**A bala vai reta: não curva e não é desviada.** Três causas foram encontradas e corrigidas:

1. **A bala era filha do jogador.** O pool era criado com `transform.root` (o corpo do
   jogador), então a bala herdava a rotação do personagem — que gira para a mira a cada
   frame. Resultado: a trajetória saía em arco, e só aparecia "às vezes" porque dependia de
   o jogador estar girando enquanto a bala voava. Agora o pool vive em
   `Projectiles_Pool` (objeto fixo na origem) e o `Projectile` **se solta de qualquer pai**
   no disparo (`SetParent(null)`), voando no espaço do mundo.
2. **A direção ficava no `transform.forward`.** Qualquer rotação herdada mudava o rumo no
   meio do voo. Agora `Initialize` **congela a direção** (`flyingDirection`) e `Advance`
   anda sempre nela — o `transform.rotation` é apenas reaplicado para o modelo apontar certo.
3. **O tremor da câmera mexia na mira.** O tiro chama `CameraController.Shake()`, e a mira
   vinha de `Camera.ScreenPointToRay` — com a câmera tremida, o ponto de mira no chão andava
   metros a cada disparo. Agora o `CameraController` mantém a pose **sem tremor**
   (`StablePosition`/`StableRotation`) e `ScreenRay()` calcula o raio por ela: a câmera
   treme, a mira não (medido: tremor de 0,88 m, mira desviando 0,000 m).

Além disso o rastro (`TrailRenderer`) é limpo a cada reuso do pool, para não aparecer um
segmento ligando a posição da bala anterior.

O que existe hoje:

- `Weapon.AimDirection(targetPoint)` — direção da mira, projetada na altura do cano (a bala
  não "entra no chão" quando o cursor está perto);
- `Weapon.DirectionForPellet(i, baseDir)` — dispersão **simétrica**: os bagos da escopeta se
  abrem igualmente para os dois lados (12°), então o centro do tiro continua exatamente onde
  o jogador apontou. Pistola e arma de energia têm `spread = 0` (tiro 100% reto);
- `Projectile.Advance` só anda na direção congelada — sem gravidade, sem perseguição, sem pai.

`AimAssist` sobrou apenas como `ChestPoint` (ponto de mira no peito do inimigo, usado nos
testes), sem alterar nenhuma direção de tiro.

## Verificação

`Tools ▸ Arena ▸ Verificar Ritmo e Poderes (edit mode)` → `docs/screens/poderes/verificacao.txt`:

```
[TIRO] 2 disparos mataram o bruxo? True (vida inicial 36)
[OK]   Tiro do jogador acerta e mata o bruxo azul — 2 disparos para matar 36HP
[TIRO] desvio máximo do caminho: 0,03°
[OK]   Tiro vai reto: a bala não desvia nem curva depois de sair — pior desvio = 0,03°
[TIRO] escopeta: centro da dispersão=0,00° maior desvio=12,0°
[OK]   Escopeta espalha os bagos em torno da mira (centro continua no alvo)
[TIRO] pai girando 9°/frame: pior desvio por passo = 0,00°
[OK]   Tiro continua reto mesmo com o pai da bala girando
=== RESULTADO: 21 OK / 0 FALHAS ===

[6] balas no container próprio=True direção antes/depois de girar o jogador: desvio=0,00° => PASS
[7] tremor aplicado=0,88 m | mira desviou=0,000 m => PASS
```

O teste usa os prefabs reais (`Projectile_Player` + `Enemy_Sorcerer`) e a arma real
(`WeaponData_Pistol`, 18 de dano), simulando o voo a 60 fps — é o mesmo caminho de código do jogo.

Também existe `Tools ▸ Arena ▸ Testar Tiro nos Inimigos (em jogo)` (playmode): dispara com a
arma do jogador em um bruxo a 9 m e registra cada acerto em `docs/screens/tiro/relatorio.txt`.

## Se quiser ajustar o "quão fácil" é acertar

- `Projectile.hitRadius` (prefab `Projectile_Player`) — 0,28 → 0,4 deixa bem mais fácil.
- `AimAssist.Radius` / `AimAssist.MaxAngle` em `Weapons/AimAssist.cs` — 1,1 m / 14°.
- `WeaponData.damage` da pistola (`WeaponData_Pistol.asset`) — hoje 18.

---

## Correção: arma desbloqueada que não atirava (20/11)

**Sintoma.** Depois de comprar o upgrade de dano na loja (e desbloquear a escopeta), o
jogador parava de atirar na onda seguinte.

**Causa.** `Weapon_Shotgun` e `Weapon_Energy` começam desativadas na cena, então o
`Awake()` delas só roda quando o jogador equipa. A loja chamava `Weapon.Unlock()`
(`IsUnlocked = true`) na arma ainda desativada; no `SetActive(true)`, o `Awake()` executava
`IsUnlocked = data.startUnlocked` — que é `false` para as armas compradas — e **apagava o
desbloqueio**. Como `TryFire` começa com `if (!IsUnlocked) return;`, a arma simplesmente
não disparava. O poder "ARMA MAIS FORTE" caía no mesmo buraco: re-desbloqueava a escopeta
em vez de liberar a arma de energia.

**Correção.**

```csharp
public void Unlock()
{
    unlockRequested = true;      // sobrevive ao Awake da arma desativada
    EnsureInitialized();         // munição e pool já ficam prontos
    IsUnlocked = true;
}

public void EnsureInitialized()
{
    if (initialized) return;
    initialized = true;
    if (data == null) return;
    currentClip    = data.clipSize;
    currentReserve = data.reserveAmmo;
    IsUnlocked     = data.startUnlocked || unlockRequested;
    // ... pool de projéteis
}
```

`EnsureInitialized()` é chamado no `Awake()` e no começo de `TryFire()`, `TryReload()` e
`AddAmmo()`, então nenhum caminho depende mais da ordem de ativação do GameObject.

**Rede de segurança.** `Weapon.IsDry` (pente e reserva zerados) faz o `PlayerShooter`
voltar para a pistola — que tem reserva infinita — e avisar na tela
("SEM MUNIÇÃO — PISTOLA"). Assim nenhuma arma pode deixar o jogador sem atirar.

**Prova.** `Tools ▸ Arena ▸ Teste Tiro das Armas` (play mode): pistola 12→11, escopeta
comprada na loja 6→5, arma de energia pelo poder 30→29, volta para a pistola 11→10 e
escopeta seca trocando sozinha para a pistola. 5/5 PASS, 0 erros
(`docs/screens/armas/tiro_armas.txt`).

---

## Identidade visual das três armas (28/11/2026)

Antes as três armas usavam o **mesmo modelo** e o **mesmo prefab de projétil**; a única
diferença era a quantidade de bagos da escopeta. Agora cada uma tem corpo, tiro, rastro e luz
próprios. **Nada de dano, cadência, velocidade, alcance, dispersão ou colisão foi alterado.**

| Arma | Corpo | Projétil |
|---|---|---|
| Pistola | metal original (sem tint) | bala ogival original `Mesh_Bullet`, laranja |
| Escopeta | vermelho-cobre `#F5570F` | 7 bagos redondos, escala 0,22, laranja `#FF6B0F` |
| Energia | ciano `#0DC7FF` | dardo alongado `0,26 × 0,26 × 1,05`, ciano `#1FE6FF` |

Implementação:

- `WeaponData` ganhou somente campos visuais (`tintWeapon`, `weaponColor`,
  `projectileKind`, `projectileColor`, `projectileScale`, rastro e luz).
- `Weapon.ApplyVisualIdentity()` pinta o modelo com `MaterialPropertyBlock`
  (`_BaseColor` e `_Color`), sem editar o material compartilhado. A pistola tem
  `tintWeapon = false` e permanece com o metal original.
- `Projectile.ApplyVisual()` troca mesh/material do tiro, aplica a cor no renderer,
  no rastro e na luz. A escala é aplicada nos **vértices do mesh**, não no Transform:
  assim o `CapsuleCollider` do prefab continua do mesmo tamanho e a colisão não muda.
- O impacto de bago/energia herda a cor do tiro; a bala da pistola mantém o efeito original.

### Prova automatizada

`Tools ▸ Arena ▸ Teste Visual das Armas` (play mode) equipa as armas 1, 2 e 3, dispara e
confere no renderer real: cor do corpo, tipo, cor, escala, mesh, material e quantidade de
projéteis. Também salva um close-up de cada arma + tiro.

Resultado em `docs/screens/armas/visual_armas.txt`:

```
[PISTOLA]  tiro: tipo=Bullet     mesh=Mesh_Bullet       quantidade=1/1 => PASS
[ESCOPETA] tiro: tipo=Pellet     mesh=Sphere_Projectile quantidade=7/7 => PASS
[ENERGIA]  tiro: tipo=EnergyBolt escala=(0.26,0.26,1.05)                 => PASS
RESULTADO: PASS
```

| Pistola | Escopeta | Energia |
|---|---|---|
| ![Pistola](screens/armas/visual_pistola.png) | ![Escopeta](screens/armas/visual_escopeta.png) | ![Energia](screens/armas/visual_energia.png) |
