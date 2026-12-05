using System;
using System.Collections;
using UnityEngine;

// Финальный босс — брат героини (Blue-Barley-Jay). Он как зеркало: тот же набор движений, что у неё.
// Бегает, бьёт посохом вблизи (одиночный удар или серия из трёх), стреляет снарядами издалека,
// уворачивается рывком от её ударов (в рывке неуязвим, как она), догоняет рывком с ударом.
// Скорость и сила считаются от кубиков героини.
// На половине здоровья — переход в ярость: замедление времени, прыжок в центр, удар о землю
// с несколькими звуковыми волнами (как у лесного босса) и кольцо снарядов. Дальше он быстрее,
// чаще бьёт сериями, иногда снова бьёт о землю (волна) и выпускает кольцо снарядов.
// Эффекты как в рисованной анимации: перед ударом замирает в позе замаха с бликом (телеграф),
// при прыжке приседает и сплющивается на приземлении, при рывке оставляет следы цвета обводки.
// Пока стоит в лобби: бой начинается, когда героиня подходит ближе Start Radius.
// Анимации запускаются по имени состояния (CrossFade), урон — по таймеру.
[RequireComponent(typeof(Health), typeof(CharacterController))]
public class BrotherBoss : MonoBehaviour
{
    [Header("Имя и картинка")]
    public string bossName = "Blue-Barley-Jay";
    [Tooltip("Портрет на полоске босса (картинка arts/ui/finalboss)")]
    public Sprite portrait;
    [Tooltip("SpriteRenderer на дочернем объекте Sprite")]
    public SpriteRenderer sprite;
    [Tooltip("Animator на дочернем объекте Sprite")]
    public Animator anim;
    [Tooltip("Нарисован ли брат лицом вправо")]
    public bool spriteFacesRight = true;
    public string idleState = "idle", walkState = "walk", attackState = "attack", dashState = "dash";

    [Header("Начало боя")]
    [Tooltip("Бой начинается, когда героиня ближе этого, метры")]
    public float startRadius = 7f;

    [Header("Скорость (как у героини)")]
    [Tooltip("Скорость бега = SPD героини × это число")]
    public float speedMul = 0.95f;
    [Tooltip("Медленнее этого не бегает, м/с")]
    public float minSpeed = 4f;
    public float gravity = -20f;
    [Tooltip("Разгон и торможение, м/с за секунду (меньше = плавнее, без дёрганий)")]
    public float acceleration = 25f;
    [Tooltip("Как часто меняет сторону обхода, секунды (от и до)")]
    public Vector2 strafeFlipTime = new Vector2(2.5f, 4.5f);

    [Header("Ближний бой (посох)")]
    public float meleeRange = 2.3f;
    [Tooltip("Сектор удара, градусы")]
    public float meleeArc = 130f;
    [Tooltip("Урон удара = ATK героини × это число")]
    public float meleeDamagePerAtk = 0.2f;
    public float minMeleeDamage = 1.5f;
    [Tooltip("Длина анимации удара, секунды")]
    public float attackLength = 1f;
    [Tooltip("Момент удара в анимации, секунды (кадр 14 = 0.52)")]
    public float hitTime = 0.52f;
    [Tooltip("За сколько секунд до удара брат перестаёт поворачиваться за героиней (можно увернуться)")]
    public float aimLock = 0.18f;
    [Tooltip("Шаг вперёд в момент удара, метры")]
    public float meleeLunge = 0.9f;
    public float meleeCooldown = 0.45f;
    [Range(0f, 1f), Tooltip("Во время замаха подходит к героине с такой долей скорости (чтобы не бить воздух)")]
    public float windupTrack = 0.5f;

    [Header("Серия из трёх ударов")]
    [Range(0f, 1f), Tooltip("Шанс ударить серией вместо одиночного удара (до ярости)")]
    public float comboChance = 0.3f;
    [Range(0f, 1f), Tooltip("Шанс серии в ярости")]
    public float rageComboChance = 0.6f;
    [Tooltip("Удары серии быстрее обычного во столько раз")]
    public float comboAnimSpeed = 1.5f;
    [Tooltip("Третий удар серии сильнее во столько раз")]
    public float comboFinisherMul = 1.6f;
    [Tooltip("Шаг вперёд на каждом ударе серии, метры")]
    public float comboLunge = 0.7f;

    [Header("Посох: снаряды")]
    [Tooltip("Снаряд врага (Projectile)")]
    public GameObject projectilePrefab;
    [Tooltip("Музыка боя (пусто — музыка не меняется). После победы снова музыка лобби")]
    public AudioClip fightMusic;
    [Tooltip("Стреляет, если героиня дальше этого, метры")]
    public float shootMinDistance = 4.5f;
    public float shootCooldown = 1.7f;
    public float projectileSpeed = 15f;
    [Tooltip("Урон снаряда = ATK героини × это число")]
    public float projectileDamagePerAtk = 0.15f;
    public float minProjectileDamage = 1f;
    [Range(0f, 1f), Tooltip("Стреляет на опережение (0 = в текущую точку, 1 = туда, куда она прибежит)")]
    public float leadShots = 0.5f;
    [Tooltip("Высота вылета снаряда над центром брата, метры")]
    public float muzzleHeight = 0.2f;

    [Header("Рывок (как у героини)")]
    public float dashDistance = 4.5f;
    public float dashTime = 0.4f;
    public float dashCooldown = 1.2f;
    [Range(0f, 1f), Tooltip("Шанс увернуться рывком, когда героиня замахивается или стреляет рядом")]
    public float dodgeChance = 0.5f;
    [Tooltip("Уворачивается не чаще, чем раз в столько секунд")]
    public float dodgeCooldown = 2f;
    [Range(0f, 1f), Tooltip("Шанс сразу ударить в ответ после уворота (в ярости — всегда)")]
    public float counterChance = 0.5f;
    [Range(0.2f, 1f), Tooltip("Уворот короче обычного рывка во столько раз — чтобы успеть ударить в ответ")]
    public float dodgeDistanceMul = 0.55f;
    [Tooltip("Если догоняет героиню дольше этого, секунды — делает рывок с ударом")]
    public float chaseTimeToDash = 1.5f;
    [Tooltip("Если героиня дальше этого — может догнать рывком и сразу ударить")]
    public float gapCloseDistance = 7f;
    [Tooltip("Удар после рывка сильнее во столько раз")]
    public float dashAttackBonus = 1.5f;

    [Header("Удар о землю: звуковая волна (как у лесного босса)")]
    [Tooltip("Как выглядит и бьёт волна. Картинку кольца можно взять ту же, что у лесного босса")]
    public ShockwaveSettings shockwave = new ShockwaveSettings();
    [Tooltip("Бьёт о землю и до ярости (иначе — только в ярости)")]
    public bool slamBeforeRage = false;
    [Tooltip("Перезарядка удара о землю, секунды")]
    public float slamCooldown = 7f;
    [Tooltip("Сколько волн подряд в ярости")]
    public int rageSlamWaves = 2;
    [Tooltip("Пауза между волнами подряд, секунды")]
    public float waveGap = 0.4f;

    [Header("Кольцо снарядов (в ярости)")]
    [Tooltip("Сколько снарядов по кругу")]
    public int ringShots = 12;
    public float ringCooldown = 8f;

    [Header("Ярость (вторая половина здоровья)")]
    [Range(0f, 1f)] public float rageBelow = 0.5f;
    public float rageSpeedMul = 1.2f;
    [Tooltip("Перезарядки в ярости короче во столько раз (0.65 = на треть быстрее)")]
    public float rageCooldownMul = 0.65f;
    [Range(0f, 1f)] public float rageDodgeChance = 0.75f;
    [Tooltip("Сколько снарядов веером в ярости")]
    public int rageShots = 3;
    public float rageSpread = 14f;
    public Color rageTint = new Color(1f, 0.72f, 0.72f);

    [Header("Переход в ярость (шоу)")]
    [Tooltip("Прыгает в центр арены (туда, где стоял в начале боя)")]
    public bool jumpToCenter = true;
    public float jumpHeight = 2.5f;
    public float jumpTime = 0.55f;
    [Tooltip("Сколько волн подряд после приземления")]
    public int transitionWaves = 3;

    public event Action OnFightStarted;
    public event Action OnDefeated;
    public event Action OnRage;                    // начался переход в ярость
    public bool Fighting { get; private set; }
    public bool Raging { get; private set; }

    Health hp, playerHp;
    CharacterController cc;
    Transform player;
    Vector3 facing = Vector3.back;
    Vector3 playerVel, lastPlayerPos, homePos;
    float vy, nextShootAt, nextDashAt, nextMeleeAt, nextThinkAt, nextDodgeAt, nextSlamAt, nextRingAt;
    float strafeSign = 1f, strafeFlipAt;
    float lastReactedAttack = -10f;
    float chaseTime;                 // сколько секунд подряд догоняет героиню
    Vector3 moveVel;                 // текущая скорость (плавно разгоняется и тормозит)
    bool approaching;                // идёт к героине (с запасом, чтобы не дёргаться на границе)
    bool busy;
    bool introPlayed;                // вступительный разговор уже был
    string animNow;

    float CdMul => Raging ? rageCooldownMul : 1f;
    float PlayerAtk => PlayerStats.I ? PlayerStats.I.Attack : 10f;
    public float MeleeDamage => Mathf.Max(minMeleeDamage, PlayerAtk * meleeDamagePerAtk);
    public float ProjectileDamage => Mathf.Max(minProjectileDamage, PlayerAtk * projectileDamagePerAtk);
    public float MoveSpeed => Mathf.Max(minSpeed, (PlayerStats.I ? PlayerStats.I.Speed : 6f) * speedMul) * (Raging ? rageSpeedMul : 1f);
    Color BaseColor => Raging ? rageTint : Color.white;
    float FloorY => transform.position.y + cc.center.y - cc.height * 0.5f;

    void Awake()
    {
        hp = GetComponent<Health>();
        cc = GetComponent<CharacterController>();
        if (!sprite) sprite = GetComponentInChildren<SpriteRenderer>();
        if (!anim) anim = GetComponentInChildren<Animator>();
        hp.OnDied += Die;
    }

    SpriteGrounder grounder;         // ставит картинку на пол; в прыжке выключаем, иначе прыжка не видно

    void Start()
    {
        if (sprite) grounder = sprite.GetComponent<SpriteGrounder>();
        var p = GameObject.FindWithTag("Player");
        if (p) { player = p.transform; playerHp = p.GetComponent<Health>(); lastPlayerPos = player.position; }
        homePos = transform.position;
        Play(idleState);
    }

    void Update()
    {
        if (hp.IsDead || !player) return;
        float dt = Time.deltaTime;
        if (dt > 0f)
        {
            // скорость героини (для упреждения); ограничена, чтобы телепорт не сбивал прицел
            Vector3 v = Vector3.ClampMagnitude(Flat(player.position - lastPlayerPos) / dt, 15f);
            playerVel = Vector3.Lerp(playerVel, v, 0.2f);
            lastPlayerPos = player.position;
        }

        // гравитация, даже когда стоит
        vy = cc.isGrounded ? -1f : vy + gravity * dt;
        if (!busy) cc.Move(Vector3.up * vy * dt);

        Vector3 to = Flat(player.position - transform.position);
        float d = to.magnitude;

        if (!Fighting)
        {
            Play(idleState);
            if (d < startRadius && playerHp && !playerHp.IsDead)
            {
                // сначала разговор (BossDialogue на брате), бой — когда окно диалога закроется
                if (!introPlayed)
                {
                    introPlayed = true;
                    var bd = GetComponent<BossDialogue>();
                    if (bd && bd.introDialogue && DialogueUI.I) { Face(to); DialogueUI.I.Play(bd.introDialogue); return; }
                }
                if (!DialogueUI.IsOpen) StartFight();
            }
            return;
        }
        if (playerHp && playerHp.IsDead) { if (!busy) Play(idleState); return; }
        if (busy) return;

        // половина здоровья — зрелищный переход в ярость
        if (!Raging && hp.Current <= hp.maxHealth * rageBelow) { StartCoroutine(RageTransition()); return; }

        // Невидимка (бафф героини): брат её не видит, просто стоит и ждёт
        if (PlayerBuffs.I && PlayerBuffs.I.Invisible) { moveVel = Vector3.zero; Play(idleState); return; }

        Face(to);

        // 1) героиня бьёт или стреляет ИМЕННО в него — уворачивается вбок из-под удара
        var combat = PlayerCombat.I;
        if (combat && combat.IsAttacking && combat.LastAttackTime != lastReactedAttack)
        {
            lastReactedAttack = combat.LastAttackTime;
            if (Time.time >= nextDodgeAt && Time.time >= nextDashAt && IsThreatened(combat, to, d)
                && UnityEngine.Random.value < (Raging ? rageDodgeChance : dodgeChance))
            {
                nextDodgeAt = Time.time + dodgeCooldown * CdMul;
                bool counter = Raging || UnityEngine.Random.value < counterChance;
                StartCoroutine(Dash(DodgeDirection(to), counter, false));
                return;
            }
        }

        // 2) достаёт посохом (с учётом того, куда героиня бежит) — одиночный удар или серия
        float predicted = Flat(PredictPlayer(hitTime * 0.6f) - transform.position).magnitude;
        if (Time.time >= nextMeleeAt && d <= meleeRange + 0.3f && predicted <= meleeRange)
        {
            if (UnityEngine.Random.value < (Raging ? rageComboChance : comboChance)) StartCoroutine(Combo());
            else StartCoroutine(Melee(false));
            return;
        }

        // 3) особые атаки, рывок с ударом, выстрел
        if (Time.time >= nextThinkAt)
        {
            nextThinkAt = Time.time + 0.3f;
            bool canSlam = (Raging || slamBeforeRage) && Time.time >= nextSlamAt;
            // удар о землю: героиня не вплотную, но волна до неё дойдёт
            if (canSlam && d > meleeRange && d < shockwave.maxRadius * 0.7f)
            {
                StartCoroutine(Slam(Raging ? Mathf.Max(1, rageSlamWaves) : 1));
                return;
            }
            // кольцо снарядов: героиня на расстоянии
            if (Raging && Time.time >= nextRingAt && d >= shootMinDistance)
            {
                StartCoroutine(RingShot());
                return;
            }
            bool longChase = chaseTime >= chaseTimeToDash && d > meleeRange * 1.3f && d < gapCloseDistance + 2f;
            if (Time.time >= nextDashAt && (longChase
                || (d >= gapCloseDistance && UnityEngine.Random.value < (Raging ? 0.5f : 0.3f))))
            {
                StartCoroutine(Dash(to.normalized, true, true));
                return;
            }
            if (d >= shootMinDistance && Time.time >= nextShootAt) { StartCoroutine(Shoot()); return; }
        }

        // 4) движение. Подходит, только когда героиня заметно дальше удара, и останавливается
        //    ближе — так он не топчется туда-сюда на границе дистанции.
        if (!approaching && d > meleeRange) approaching = true;
        else if (approaching && d <= meleeRange * 0.75f) approaching = false;

        Vector3 desired = Vector3.zero;
        if (approaching)
        {
            chaseTime += dt;
            Vector3 aim = Flat(PredictPlayer(0.3f) - transform.position);
            Vector3 dirTo = aim.sqrMagnitude > 0.01f ? aim.normalized : to.normalized;
            if (Time.time > strafeFlipAt)
            {
                strafeSign = -strafeSign;
                strafeFlipAt = Time.time + UnityEngine.Random.Range(strafeFlipTime.x, strafeFlipTime.y);
            }
            // обходит сбоку только издалека, вблизи идёт прямо
            float sideK = d > shootMinDistance ? 0.35f : (d > meleeRange * 1.6f ? 0.12f : 0f);
            Vector3 side = Vector3.Cross(Vector3.up, dirTo) * strafeSign;
            desired = (dirTo + side * sideK).normalized * MoveSpeed;
        }
        else chaseTime = 0f;

        moveVel = Vector3.MoveTowards(moveVel, desired, acceleration * dt);
        cc.Move(moveVel * dt);
        Play(moveVel.sqrMagnitude > 0.25f ? walkState : idleState);
    }

    // где героиня будет через t секунд
    Vector3 PredictPlayer(float t) => player.position + playerVel * t;

    // бьёт ли героиня в его сторону: он в секторе удара или на линии выстрела
    bool IsThreatened(PlayerCombat combat, Vector3 to, float d)
    {
        var w = combat.Weapon;
        Vector3 toBoss = -to;
        float angle = Vector3.Angle(Flat(player.forward), toBoss);
        if (w && w.projectilePrefab) return d < 14f && angle < 20f;
        float reach = w ? combat.Range(w) + 1f : 3f;
        float halfArc = w ? w.arc * 0.5f : 50f;
        return d < reach && angle <= halfArc + 20f;
    }

    void StartFight()
    {
        Fighting = true;
        homePos = transform.position;              // центр арены — где стоял в начале боя
        nextShootAt = Time.time + 1f;
        nextDashAt = Time.time + 0.5f;
        nextSlamAt = Time.time + 3f;
        nextRingAt = Time.time + 2f;
        if (BossHUD.I) BossHUD.I.ShowBoss(hp, bossName, portrait, StatsLine);
        if (fightMusic && MusicManager.I) MusicManager.I.Play(fightMusic);
        if (TryGetComponent(out AttackSound snd)) snd.Cry();   // боевой крик
        OnFightStarted?.Invoke();
    }

    // строка характеристик на полоске босса: урон удара и скорость
    string StatsLine() => BossHUD.Stats(MeleeDamage, MoveSpeed);

    // ---------- Переход в ярость ----------

    IEnumerator RageTransition()
    {
        busy = true;
        moveVel = Vector3.zero;
        Raging = true;
        OnRage?.Invoke();
        // пока идёт шоу — неуязвим (с запасом, снимем в конце)
        hp.MakeInvulnerable(10f);
        if (sprite) sprite.color = BaseColor;
        DamagePopup.SpawnText(transform.position + Vector3.up * (hp.popupHeight + 0.5f), "ЯРОСТЬ!", new Color(1f, 0.35f, 0.35f));
        Play(idleState, true);

        // прыжок в центр арены
        if (jumpToCenter && Flat(homePos - transform.position).magnitude > 1f)
            yield return Jump(homePos);

        // удар о землю: серия волн
        yield return SlamWaves(Mathf.Max(1, transitionWaves));

        // и кольцо снарядов во все стороны
        RingFire(ringShots, UnityEngine.Random.Range(0f, 360f));
        yield return new WaitForSeconds(0.35f);
        RingFire(ringShots, 360f / Mathf.Max(1, ringShots) * 0.5f);   // второе кольцо со сдвигом — щели меняются
        yield return new WaitForSeconds(0.4f);

        if (sprite) sprite.color = BaseColor;
        hp.ClearInvulnerable();                    // шоу закончилось — снова можно бить
        nextSlamAt = Time.time + slamCooldown * CdMul;
        nextRingAt = Time.time + ringCooldown * CdMul;
        nextDashAt = Time.time;
        busy = false;
    }

    // Прыжок по дуге в точку
    IEnumerator Jump(Vector3 target)
    {
        Vector3 start = transform.position;
        Vector3 flatDelta = Flat(target - start);
        Face(flatDelta);

        Play(dashState, true);
        if (grounder) grounder.enabled = false;
        float prevH = 0f;
        for (float t = 0f; t < jumpTime; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / jumpTime);
            float h = Mathf.Sin(k * Mathf.PI) * jumpHeight;
            Vector3 want = start + flatDelta * k;
            Vector3 step = Flat(want - transform.position) + Vector3.up * (h - prevH);
            prevH = h;
            cc.Move(step);
            yield return null;
        }
        // добиваем до пола и приземляемся
        cc.Move(Vector3.down * (prevH + 0.5f));
        if (grounder) grounder.enabled = true;
        Play(idleState, true);
    }

    // ---------- Атаки ----------

    // Один замах посохом: подшаг, удар по таймеру. busy не трогает.
    // speed — скорость анимации, dmgMul — множитель урона, lunge — шаг вперёд в момент удара,
    // until — до какой доли анимации ждать (1 = до конца)
    IEnumerator Swing(float speed, float dmgMul, float lunge, float until)
    {
        if (anim) anim.speed = speed;
        Play(attackState, true);
        bool hit = false;
        float t = 0f;
        float end = attackLength * until;
        while (t < end)
        {
            float dt = Time.deltaTime;
            t += dt * speed;
            // до самого удара следит за героиней и подшагивает к ней
            if (t < hitTime - aimLock)
            {
                Vector3 toP = Flat(player.position - transform.position);
                Face(toP);
                if (toP.magnitude > meleeRange * 0.6f) cc.Move(toP.normalized * MoveSpeed * windupTrack * dt);
            }
            if (!hit && t >= hitTime)
            {
                hit = true;
                if (TryGetComponent(out AttackSound snd)) snd.Play();   // звук удара (и иногда крик)
                // выпад вперёд, но не дальше героини (иначе проскакивает сквозь неё и бьёт воздух)
                float dist = Flat(player.position - transform.position).magnitude;
                cc.Move(facing * Mathf.Clamp(dist - 1f, 0f, lunge));
                Vector3 to = Flat(player.position - transform.position);
                if (to.magnitude <= meleeRange + 0.4f && Vector3.Angle(facing, to) <= meleeArc * 0.5f && playerHp)
                    playerHp.TakeDamage(MeleeDamage * dmgMul);
            }
            yield return null;
        }
        if (anim) anim.speed = 1f;
    }

    IEnumerator Melee(bool afterDash)
    {
        busy = true;
        moveVel = Vector3.zero;
        chaseTime = 0f;
        yield return Swing(1f, afterDash ? dashAttackBonus : 1f, meleeLunge, 1f);
        nextMeleeAt = Time.time + meleeCooldown * CdMul;
        busy = false;
    }

    // Серия из трёх ударов: быстрее обычного, с шагом вперёд, третий сильнее
    IEnumerator Combo()
    {
        busy = true;
        moveVel = Vector3.zero;
        chaseTime = 0f;
        for (int i = 0; i < 3; i++)
        {
            bool last = i == 2;
            // первые два удара обрываем сразу после попадания — следующий идёт без паузы
            yield return Swing(comboAnimSpeed, last ? comboFinisherMul : 1f, comboLunge, last ? 1f : (hitTime + 0.12f) / attackLength);
            // героиня отбежала — серию не продолжаем
            if (!last && Flat(player.position - transform.position).magnitude > meleeRange + 1.5f) break;
        }
        nextMeleeAt = Time.time + meleeCooldown * CdMul * 1.5f;
        busy = false;
    }

    // Удар посохом о землю: одна или несколько звуковых волн
    IEnumerator Slam(int waves)
    {
        busy = true;
        moveVel = Vector3.zero;
        nextSlamAt = Time.time + slamCooldown * CdMul;
        yield return SlamWaves(waves);
        nextMeleeAt = Time.time + meleeCooldown;
        busy = false;
    }

    // Удар посохом и волны подряд (замах на каждую волну)
    IEnumerator SlamWaves(int waves)
    {
        for (int i = 0; i < waves; i++)
        {
            Play(attackState, true);
            for (float t = 0f; t < hitTime; t += Time.deltaTime) yield return null;
            ShockwaveRing.Spawn(new Vector3(transform.position.x, FloorY, transform.position.z), shockwave);
            float rest = i < waves - 1 ? waveGap : Mathf.Max(0f, attackLength - hitTime);
            for (float t = 0f; t < rest; t += Time.deltaTime) yield return null;
        }
        Play(idleState, true);
    }

    // Кольцо снарядов во все стороны
    IEnumerator RingShot()
    {
        busy = true;
        moveVel = Vector3.zero;
        nextRingAt = Time.time + ringCooldown * CdMul;
        Play(attackState, true);
        for (float t = 0f; t < hitTime; t += Time.deltaTime) yield return null;
        RingFire(ringShots, UnityEngine.Random.Range(0f, 360f));
        for (float t = hitTime; t < attackLength; t += Time.deltaTime) yield return null;
        busy = false;
    }

    void RingFire(int count, float startAngle)
    {
        count = Mathf.Max(1, count);
        for (int i = 0; i < count; i++)
        {
            Vector3 d = Quaternion.AngleAxis(startAngle + i * 360f / count, Vector3.up) * Vector3.forward;
            SpawnProjectile(transform.position + Vector3.up * muzzleHeight + d * 0.6f, d);
        }
    }

    // увернуться: вбок из сектора удара героини — в ту сторону, где он уже стоит, и чуть назад
    Vector3 DodgeDirection(Vector3 to)
    {
        Vector3 toBoss = -to.normalized;
        Vector3 pf = Flat(player.forward);
        if (pf.sqrMagnitude < 0.01f) pf = to.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, pf.normalized);
        if (Vector3.Dot(side, toBoss) < 0f) side = -side;
        return (side + toBoss * 0.3f).normalized;
    }

    // рывок. thenAttack — ударить после рывка (если достаёт), steer — доворачивать к героине по пути
    IEnumerator Dash(Vector3 dir, bool thenAttack, bool steer)
    {
        busy = true;
        moveVel = Vector3.zero;
        chaseTime = 0f;
        nextDashAt = Time.time + dashCooldown * CdMul;
        hp.MakeInvulnerable(dashTime);
        Face(dir);
        Play(dashState, true);
        float dist = steer ? dashDistance : dashDistance * dodgeDistanceMul;   // уворот короче
        float t = 0f;
        while (t < dashTime)
        {
            float dt = Time.deltaTime;
            t += dt;
            if (steer)
            {
                Vector3 toP = Flat(PredictPlayer(0.15f) - transform.position);
                if (toP.sqrMagnitude > 0.01f) dir = Vector3.RotateTowards(dir, toP.normalized, 5f * dt, 0f);
                // уже рядом — тормозим, чтобы не проскочить сквозь неё
                if (Flat(player.position - transform.position).magnitude <= meleeRange * 0.8f) break;
            }
            // быстрый старт и мягкое торможение, в сумме ровно dist
            float u = Mathf.Clamp01(t / dashTime);
            float v = 2f * (1f - u) * dist / dashTime;
            cc.Move((dir * v + Vector3.up * vy) * dt);
            yield return null;
        }
        busy = false;
        // бьёт только если реально достаёт — иначе не машет по воздуху
        // (после уворота допуск больше: на замахе он сам подшагнёт к героине)
        float reach = steer ? meleeRange + 0.5f : meleeRange + 1.5f;
        if (thenAttack && Flat(player.position - transform.position).magnitude <= reach)
            StartCoroutine(Melee(true));
    }

    IEnumerator Shoot()
    {
        busy = true;
        moveVel = Vector3.zero;
        Play(attackState, true);
        float t = 0f;
        bool fired = false;
        while (t < attackLength)
        {
            t += Time.deltaTime;
            if (t < hitTime) Face(Flat(player.position - transform.position));
            if (!fired && t >= hitTime) { fired = true; Fire(); }
            yield return null;
        }
        nextShootAt = Time.time + shootCooldown * CdMul * UnityEngine.Random.Range(0.85f, 1.15f);
        busy = false;
    }

    void Fire()
    {
        if (!projectilePrefab) return;
        Vector3 origin = transform.position + Vector3.up * muzzleHeight + facing * 0.6f;
        Vector3 target = player.position;
        float flight = Vector3.Distance(origin, target) / Mathf.Max(1f, projectileSpeed);
        target += Flat(playerVel) * flight * leadShots;
        Vector3 dir = Flat(target - origin).normalized;
        int shots = Raging ? Mathf.Max(1, rageShots) : 1;
        if (TryGetComponent(out AttackSound snd)) snd.Cry();
        for (int i = 0; i < shots; i++)
        {
            float a = (i - (shots - 1) * 0.5f) * rageSpread;
            SpawnProjectile(origin, Quaternion.AngleAxis(a, Vector3.up) * dir);
        }
    }

    void SpawnProjectile(Vector3 origin, Vector3 dir)
    {
        if (!projectilePrefab || dir.sqrMagnitude < 0.0001f) return;
        var go = Instantiate(projectilePrefab, origin, Quaternion.LookRotation(dir));
        if (go.TryGetComponent(out Projectile p)) { p.damage = ProjectileDamage; p.speed = projectileSpeed; }
    }

    // куда смотрит брат; картинка отражается по стороне экрана
    void Face(Vector3 dir)
    {
        dir = Flat(dir);
        if (dir.sqrMagnitude < 0.0001f) return;
        facing = dir.normalized;
        if (!sprite) return;
        var cam = Camera.main;
        Vector3 right = cam ? Flat(cam.transform.right) : Vector3.right;
        float side = Vector3.Dot(facing, right);
        // запас 0.25: когда брат смотрит почти на камеру, картинка не мигает влево-вправо
        if (Mathf.Abs(side) > 0.25f) sprite.flipX = spriteFacesRight ? side < 0f : side > 0f;
    }

    void Play(string state, bool restart = false)
    {
        if (!anim || string.IsNullOrEmpty(state)) return;
        if (!restart && animNow == state) return;
        animNow = state;
        anim.CrossFade(state, 0f, 0, 0f);
    }

    void Die()
    {
        StopAllCoroutines();
        if (anim) anim.speed = 1f;
        if (grounder) grounder.enabled = true;
        busy = true;
        Fighting = false;
        if (BossHUD.I) BossHUD.I.Hide();
        if (fightMusic && MusicManager.I) MusicManager.I.Play(MusicManager.I.lobbyMusic);
        DamagePopup.SpawnText(transform.position + Vector3.up * (hp.popupHeight + 0.5f), "ПОБЕДА!", new Color(1f, 0.9f, 0.4f));
        OnDefeated?.Invoke();
        var bd = GetComponent<BossDialogue>();
        if (bd && bd.defeatDialogue && DialogueUI.I) DialogueUI.I.Play(bd.defeatDialogue);
        cc.enabled = false;
        StartCoroutine(FadeOut());
    }

    IEnumerator FadeOut()
    {
        Play(idleState);
        float t = 0f;
        Color c0 = sprite ? sprite.color : Color.white;
        while (t < 1.2f)
        {
            t += Time.deltaTime;
            if (sprite) { var c = c0; c.a = 1f - t / 1.2f; sprite.color = c; }
            yield return null;
        }
        Destroy(gameObject);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, startRadius);
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, meleeRange);
        Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, shootMinDistance);
    }
}
