using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Враг: бежит к героине, замахивается и бьёт (или стреляет).
// Умное поведение: очередь на атаку (бьют не все сразу), остальные кружат рядом,
// враги не слипаются, следят за героиней во время замаха, иногда отскакивают от её удара,
// лучники держат дистанцию, никто не проходит сквозь стены.
[RequireComponent(typeof(Health))]
public class EnemyAI : MonoBehaviour
{
    public float moveSpeed = 3f, attackRange = 2f, damage = 10f;
    public float telegraphTime = 0.5f, recoverTime = 1f;
    public float aggroRange = 25f;                // дальше этого враг не преследует
    public GameObject projectilePrefab;
    public Renderer rend;                         // капсула: цвет показывает состояние
    public Animator anim;                         // необязательно, у капсул пусто

    [Header("2D-спрайт и анимации (пусто = капсула)")]
    [Tooltip("Спрайт врага: его поворачиваем влево/вправо и подкрашиваем")]
    public SpriteRenderer sprite;
    [Tooltip("Нарисован ли враг лицом вправо (раннеры смотрят влево — галочка выключена)")]
    public bool spriteFacesRight = false;
    [Tooltip("Имя состояния бега в Animator")]
    public string runState = "";
    [Tooltip("Имя состояния атаки в Animator. Пусто = замах по таймеру Telegraph Time, как у капсул")]
    public string attackState = "";
    [Tooltip("Момент удара в клипе атаки, секунды (кадр, где оружие опускается). Всё до него — замах")]
    public float strikeTime = 0.44f;
    [Tooltip("Длина клипа атаки, секунды")]
    public float attackClipLength = 0.6f;
    [Tooltip("Подкрашивать врага красным во время замаха (у спрайтов замах и так виден по анимации)")]
    public bool tintTelegraph = true;

    [Header("Цвета-подсказки")]
    public Color telegraphColor = Color.red;
    [Tooltip("Цвет оглушённого врага (оглушают только тяжёлые удары)")]
    public Color staggerColor = Color.yellow;
    public Color hitFlashColor = Color.white;     // вспышка при попадании

    [Header("Реакция на удар героя")]
    [Tooltip("На сколько секунд враг замирает от удара (сбивает замах). 0 = не сбивается (боссы)")]
    public float hitStunTime = 0.3f;
    [Range(0f, 1f), Tooltip("Сопротивление отбрасыванию: 0 = отлетает полностью, 1 = стоит на месте")]
    public float knockbackResist = 0f;

    [Header("Умное поведение")]
    [Tooltip("Стоит на месте и только стреляет/бьёт, когда героиня в Attack Range (стрелки)")]
    public bool stationary = false;
    [Tooltip("Сколько врагов ближнего боя могут бить одновременно. Остальные кружат рядом и ждут")]
    public int maxAttackers = 2;
    [Tooltip("На каком расстоянии от героини ждут своей очереди, метры")]
    public float waitRadius = 4f;
    [Range(0f, 1f), Tooltip("Скорость кружения в ожидании (доля от Move Speed)")]
    public float strafeSpeed = 0.5f;
    [Tooltip("Враги расходятся, если ближе этого друг к другу, метры")]
    public float separationRadius = 1.4f;
    [Tooltip("Случайная пауза между атаками, секунды (чтобы не били синхронно)")]
    public Vector2 attackDelay = new Vector2(0.1f, 0.6f);
    [Tooltip("Шаг вперёд в момент удара, метры (просто отойти на шаг уже мало, нужен рывок)")]
    public float strikeLunge = 0.6f;
    [Range(0f, 1f), Tooltip("Шанс отскочить назад, когда героиня замахивается рядом. 0 = не уклоняется")]
    public float dodgeChance = 0.25f;
    public float dodgeDistance = 1.8f;
    public float dodgeCooldown = 2f;
    [Tooltip("Лучник: если героиня ближе этого — отходит назад")]
    public float rangedMinDistance = 5f;

    [Header("Тактика")]
    [Tooltip("Заход сбоку: каждый враг подбегает под своим углом (до стольких градусов), а не по прямой")]
    public float flankAngle = 45f;
    [Tooltip("В ожидании очереди уходит из-под удара — к бокам и за спину героини")]
    public bool avoidFrontWhileWaiting = true;
    [Tooltip("Не начинает замах, пока героиня в рывке (она неуязвима)")]
    public bool waitOutDash = true;
    [Tooltip("Наказывает ошибки: героиня застряла в конце удара или рывок на перезарядке — бьёт сразу, и бить могут на одного больше")]
    public bool punishOpenings = true;
    [Tooltip("Ударил — отбегает назад (раннеры: бей-и-беги)")]
    public bool hitAndRun = false;
    public float retreatDistance = 2.5f;
    [Range(0f, 1f), Tooltip("Лучник: стреляет на опережение (0 = в текущую точку, 1 = точно туда, куда героиня прибежит)")]
    public float leadShots = 0.6f;

    [Header("Характер (чтобы враги не были копиями)")]
    [Range(0f, 1f), Tooltip("Насколько враги одного вида отличаются друг от друга. 0 = все одинаковые")]
    public float individuality = 1f;
    [Tooltip("Максимальная задержка перед тем, как враг «заметит» героиню при входе в комнату, секунды")]
    public float maxReactionDelay = 0.9f;

    public bool IsHitStunned => Time.time < stunnedUntil;
    float stunnedUntil;
    Coroutine stunRoutine;

    public static event Action OnAnyStaggered;    // кого-то оглушили (для DM-рассказчика)

    // оглушён тяжёлым ударом
    public bool IsStunned { get; private set; }

    // все живые враги и сколько сейчас бьют (общая очередь на атаку)
    static readonly List<EnemyAI> all = new List<EnemyAI>();
    static int attackersNow;
    bool hasToken;

    Transform player; Health hp, playerHp;
    bool busy; Coroutine attackRoutine;
    float nextAttackAt, nextDodgeAt;
    float lastSeenPlayerAttack = -10f;
    float strafeSign = 1f, strafeFlipAt;
    int obstacleMask;
    float flankOffset;                            // свой угол захода сбоку
    // характер этого конкретного врага (выбирается случайно при появлении)
    float speedMul = 1f, aggression = 1f, myWaitRadius, weaveAmp, weaveFreq, weavePhase;
    float noticeAt; bool noticed;
    PlayerController playerCtrl; CharacterController playerCC;

    // Для отладки хитбоксов
    public bool IsTelegraphing { get; private set; }
    public float LastStrikeTime { get; private set; } = -10f;
    public float MeleeReach => attackRange + 0.5f;     // реальная дальность удара в ближнем бою
    public bool IsRanged => projectilePrefab != null;
    Color baseColor;
    string animState;                             // какое состояние Animator сейчас играет
    bool UsesAnim => anim && !string.IsNullOrEmpty(attackState);

    // сброс общей очереди при запуске игры (если Unity не перезагружает скрипты между запусками)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { all.Clear(); attackersNow = 0; }

    void OnEnable() { all.Add(this); }
    void OnDisable() { all.Remove(this); ReleaseToken(); }

    void Start()
    {
        var p = GameObject.FindWithTag("Player");
        if (p) { player = p.transform; playerHp = p.GetComponent<Health>(); playerCtrl = p.GetComponent<PlayerController>(); playerCC = p.GetComponent<CharacterController>(); }
        hp = GetComponent<Health>();
        if (sprite) rend = sprite;
        if (!rend) rend = GetComponentInChildren<Renderer>();
        if (rend is SpriteRenderer sr) baseColor = sr.color;      // босс-спрайт: подкрашиваем сам спрайт
        else if (rend) baseColor = rend.material.color;          // капсула: подкрашиваем материал
        hp.OnDied += () => { StopAllCoroutines(); ReleaseToken(); Destroy(gameObject, 0.1f); };

        // препятствия — всё, кроме других врагов (в героиню тоже упираемся, а не проходим сквозь)
        obstacleMask = ~(1 << gameObject.layer);
        body = GetComponent<Collider>();

        strafeSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        flankOffset = UnityEngine.Random.Range(-flankAngle, flankAngle);
        RollPersonality();
        nextAttackAt = Time.time + NextDelay();
    }

    // Случайный характер: один быстрее и смелее, другой осторожнее, один замечает героиню сразу, другой позже
    void RollPersonality()
    {
        float k = Mathf.Clamp01(individuality);
        speedMul = 1f + UnityEngine.Random.Range(-0.15f, 0.15f) * k;
        aggression = Mathf.Lerp(1f, UnityEngine.Random.Range(0.6f, 1.5f), k);          // >1 — нападает чаще
        myWaitRadius = waitRadius + UnityEngine.Random.Range(-0.6f, 1.6f) * k;          // осторожные ждут дальше
        strafeSpeed = Mathf.Clamp01(strafeSpeed * (1f + UnityEngine.Random.Range(-0.3f, 0.3f) * k));
        dodgeChance = Mathf.Clamp01(dodgeChance * Mathf.Lerp(1f, UnityEngine.Random.Range(0.4f, 1.6f), k));
        weaveAmp = UnityEngine.Random.Range(0f, 0.45f) * k;                              // бег не по линейке, а с покачиванием
        weaveFreq = UnityEngine.Random.Range(1.5f, 3.5f);
        weavePhase = UnityEngine.Random.Range(0f, 6.28f);
        noticeAt = Time.time + UnityEngine.Random.Range(0f, maxReactionDelay) * k;       // замечает героиню не одновременно с другими
        noticed = noticeAt <= Time.time;
        if (!noticed && anim) anim.speed = 0f;                                         // пока не заметил — стоит
    }

    // Пауза перед следующей атакой (агрессивные ждут меньше)
    float NextDelay() => UnityEngine.Random.Range(attackDelay.x, attackDelay.y) / Mathf.Max(0.3f, aggression);

    void SetColor(Color c)
    {
        if (rend is SpriteRenderer sr) sr.color = c;
        else if (rend) rend.material.color = c;
    }

    void Update()
    {
        if (busy || hp.IsDead || player == null) return;
        if (playerHp && playerHp.IsDead) return;     // герой мёртв: враги стоят
        if (PlayerBuffs.I && PlayerBuffs.I.Invisible) return;   // бафф «Невидимка»: героиню не видно
        Vector3 to = player.position - transform.position; to.y = 0;
        float dist = to.magnitude;
        if (dist > aggroRange) return;               // герой далеко (в другой комнате) — стоим
        Vector3 dirTo = dist > 0.01f ? to / dist : transform.forward;

        if (!noticed)
        {
            // ещё не заметил героиню: стоит, только поворачивается
            FaceSprite(to);
            if (Time.time < noticeAt) return;
            noticed = true;
            if (anim && !IsStunned) anim.speed = 1f;
        }

        if (to.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 8f * Time.deltaTime);
        FaceSprite(to);

        if (stationary)
        {
            // стрелок: не двигается, стреляет, как только героиня в зоне
            if (dist <= attackRange && Time.time >= nextAttackAt) attackRoutine = StartCoroutine(Attack());
            else PlayAnim(runState, false);
            return;
        }

        if (TryDodge(dist, dirTo)) return;

        Vector3 move;
        if (IsRanged) move = RangedMove(dist, dirTo);
        else move = MeleeMove(dist, dirTo);
        if (move == Vector3.zero) return;              // атакуем (корутина уже запущена)

        // не слипаемся с соседями
        move += Separation() * 1.5f;
        if (move.sqrMagnitude > 1f) move.Normalize();
        Move(move * moveSpeed * speedMul * Time.deltaTime);
        if (move.sqrMagnitude > 0.01f) PlayAnim(runState, false);
    }

    // Ближний бой: подходим; бьём, если есть место в очереди; иначе кружим на расстоянии
    Vector3 MeleeMove(float dist, Vector3 dirTo)
    {
        bool punish = punishOpenings && PlayerIsOpen();
        int limit = Mathf.Max(1, maxAttackers) + (punish ? 1 : 0);
        bool canTake = hasToken || attackersNow < limit;
        bool playerDashing = waitOutDash && playerCtrl && playerCtrl.IsDashing;
        if (dist <= attackRange)
        {
            if (canTake && !playerDashing && (Time.time >= nextAttackAt || punish))
            {
                TakeToken();
                attackRoutine = StartCoroutine(Attack());
                return Vector3.zero;
            }
            if (!canTake) return -dirTo * 0.8f + WaitStrafe(dirTo);   // очередь занята — отходим на круг ожидания
            // ждём паузу между атаками: не липнем вплотную, чуть отходим и обходим сбоку
            if (dist < attackRange * 0.75f) return -dirTo * 0.6f + Strafe(dirTo) * 0.5f;
            return Strafe(dirTo) * 0.5f;
        }
        if (!canTake && dist < myWaitRadius + 0.5f)
        {
            // ждём своей очереди: держим дистанцию и обходим героиню по кругу
            float radial = dist < myWaitRadius - 0.5f ? -0.6f : 0f;
            return dirTo * radial + WaitStrafe(dirTo);
        }
        return Approach(dist, dirTo);                  // бежим к героине (сбоку, под своим углом)
    }

    // Героиня открыта для удара: доигрывает конец своего удара или только что сделала рывок
    bool PlayerIsOpen()
    {
        var pc = PlayerCombat.I;
        if (pc && pc.InRecovery) return true;
        return playerCtrl && !playerCtrl.IsDashing && playerCtrl.DashCooldownLeft > 0.2f;
    }

    // Подход под своим углом: целимся не в героиню, а в точку сбоку от неё
    Vector3 Approach(float dist, Vector3 dirTo)
    {
        if (dist < attackRange * 1.5f) return dirTo;
        Vector3 weave = Vector3.Cross(Vector3.up, dirTo) * Mathf.Sin(Time.time * weaveFreq + weavePhase) * weaveAmp;
        if (Mathf.Abs(flankOffset) < 1f) return (dirTo + weave).normalized;
        Vector3 fromPlayer = -dirTo;
        Vector3 side = Quaternion.Euler(0f, flankOffset, 0f) * fromPlayer;
        Vector3 target = player.position + side * attackRange * 0.8f;
        Vector3 d = target - transform.position; d.y = 0f;
        return d.sqrMagnitude > 0.01f ? (d.normalized + weave).normalized : dirTo;
    }

    // Кружение в ожидании: уходим с линии удара — к бокам и за спину героини
    Vector3 WaitStrafe(Vector3 dirTo)
    {
        if (!avoidFrontWhileWaiting || !player) return Strafe(dirTo);
        Vector3 fwd = player.forward; fwd.y = 0f;
        Vector3 fromPlayer = -dirTo;
        if (fwd.sqrMagnitude < 0.01f || Vector3.Dot(fwd.normalized, fromPlayer) < 0.3f) return Strafe(dirTo);   // уже сбоку или сзади
        Vector3 t = Vector3.Cross(Vector3.up, dirTo);
        if (Vector3.Dot(t, fwd) > 0f) t = -t;          // идём по кругу в сторону от её взгляда
        return t * Mathf.Max(strafeSpeed, 0.6f);
    }

    // Лучник: держит дистанцию между Ranged Min Distance и Attack Range
    Vector3 RangedMove(float dist, Vector3 dirTo)
    {
        float minDist = Mathf.Min(rangedMinDistance, attackRange * 0.6f);
        if (dist > attackRange) return dirTo;
        if (dist < minDist) return -dirTo + Strafe(dirTo) * 0.3f;
        if (Time.time >= nextAttackAt)
        {
            attackRoutine = StartCoroutine(Attack());
            return Vector3.zero;
        }
        return Strafe(dirTo) * 0.6f;
    }

    // Движение по кругу вокруг героини (направление иногда меняется)
    Vector3 Strafe(Vector3 dirTo)
    {
        if (Time.time >= strafeFlipAt)
        {
            if (UnityEngine.Random.value < 0.35f) strafeSign = -strafeSign;
            strafeFlipAt = Time.time + UnityEngine.Random.Range(1f, 2.5f);
        }
        return Vector3.Cross(Vector3.up, dirTo) * strafeSign * strafeSpeed;
    }

    // Отталкиваемся от соседних врагов
    Vector3 Separation()
    {
        Vector3 push = Vector3.zero;
        foreach (var e in all)
        {
            if (e == this || !e) continue;
            Vector3 d = transform.position - e.transform.position; d.y = 0;
            float m = d.magnitude;
            if (m < 0.001f) { push += UnityEngine.Random.insideUnitSphere; continue; }
            if (m < separationRadius) push += d / m * (1f - m / separationRadius);
        }
        push.y = 0;
        return push;
    }

    // Отскок назад, когда героиня замахивается рядом (решаем один раз на каждый её удар)
    bool TryDodge(float dist, Vector3 dirTo)
    {
        if (dodgeChance <= 0f || Time.time < nextDodgeAt) return false;
        var pc = PlayerCombat.I;
        if (!pc || !pc.IsAttacking || pc.LastAttackTime <= lastSeenPlayerAttack) return false;
        lastSeenPlayerAttack = pc.LastAttackTime;
        float reach = pc.Weapon ? pc.Weapon.range + 1f : 3f;
        if (dist > reach || UnityEngine.Random.value > dodgeChance) return false;
        nextDodgeAt = Time.time + dodgeCooldown;
        Vector3 side = Vector3.Cross(Vector3.up, dirTo) * (UnityEngine.Random.value < 0.5f ? -0.5f : 0.5f);
        StartCoroutine(Dodge((-dirTo + side).normalized * dodgeDistance));
        return true;
    }

    IEnumerator Dodge(Vector3 offset)
    {
        busy = true;
        const float dur = 0.18f;
        for (float t = 0; t < dur; t += Time.deltaTime)
        {
            Move(offset * (Time.deltaTime / dur));
            yield return null;
        }
        yield return new WaitForSeconds(0.1f);
        if (!IsStunned && !IsHitStunned) busy = false;
    }

    // Сдвиг с учётом препятствий (стены, деревья, камни): скользим вдоль них,
    // а если уткнулись почти лбом — обходим сбоку, держась одной стороны, чтобы не дёргаться
    void Move(Vector3 delta)
    {
        delta.y = 0;
        float len = delta.magnitude;
        if (len < 0.0001f) return;
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        if (!Blocked(origin, delta, out RaycastHit hit)) { transform.position += delta; return; }
        // в героиню просто упираемся (обходить её не нужно)
        if (hit.collider && hit.collider.CompareTag("Player")) return;

        // скользим вдоль препятствия
        Vector3 n = hit.normal; n.y = 0;
        if (n.sqrMagnitude > 0.0001f)
        {
            n.Normalize();
            Vector3 slide = delta - n * Vector3.Dot(delta, n);
            if (slide.magnitude > len * 0.35f && !Blocked(origin, slide, out _)) { transform.position += slide; return; }
        }

        // упёрлись лбом: пробуем повернуть на 45°, 90°, 135° — сначала в ту сторону, куда уже обходили
        if (Time.time > avoidUntil) avoidSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        foreach (float angle in avoidAngles)
            for (int k = 0; k < 2; k++)
            {
                float sign = k == 0 ? avoidSign : -avoidSign;
                Vector3 d = Quaternion.Euler(0f, angle * sign, 0f) * delta;
                if (Blocked(origin, d, out _)) continue;
                avoidSign = sign;
                avoidUntil = Time.time + 0.8f;
                transform.position += d;
                return;
            }
    }

    static readonly float[] avoidAngles = { 45f, 90f, 135f };
    float avoidSign = 1f, avoidUntil;

    // есть ли препятствие на пути (с небольшим запасом вперёд, чтобы поворачивать заранее).
    // Проверяем капсулой во весь рост: от ног до головы, чтобы низкие кусты и грибы тоже мешали
    bool Blocked(Vector3 origin, Vector3 delta, out RaycastHit hit)
    {
        const float radius = 0.35f;
        float len = delta.magnitude;
        Vector3 bottom = origin, top = origin;
        if (body)
        {
            var b = body.bounds;
            bottom.y = b.min.y + radius + 0.2f;                 // чуть выше земли, чтобы не цеплять пол
            top.y = Mathf.Max(bottom.y, b.max.y - radius);
        }
        return Physics.CapsuleCast(bottom, top, radius, delta / len, out hit, len + 0.15f, obstacleMask, QueryTriggerInteraction.Ignore);
    }

    Collider body;                                // свой коллайдер — по нему знаем рост врага

    void TakeToken() { if (!hasToken) { hasToken = true; attackersNow++; } }
    void ReleaseToken() { if (hasToken) { hasToken = false; attackersNow = Mathf.Max(0, attackersNow - 1); } }

    // Запустить состояние Animator по имени (restart = с начала, даже если уже играет)
    void PlayAnim(string state, bool restart)
    {
        if (!anim || string.IsNullOrEmpty(state)) return;
        if (!restart && animState == state) return;
        // цикл бега — со случайного места, чтобы у толпы ноги не двигались синхронно
        float offset = state == runState && individuality > 0f ? UnityEngine.Random.value : 0f;
        anim.CrossFade(state, 0f, 0, offset);
        animState = state;
    }

    // Спрайт смотрит туда, куда идёт враг (влево/вправо относительно камеры)
    void FaceSprite(Vector3 dir)
    {
        if (!sprite || dir.sqrMagnitude < 0.0001f) return;
        var cam = Camera.main;
        if (!cam) return;
        float side = Vector3.Dot(dir, cam.transform.right);
        if (Mathf.Abs(side) < 0.05f) return;           // идёт прямо на камеру — не дёргаем
        bool right = side > 0f;
        sprite.flipX = spriteFacesRight ? !right : right;
    }

    // Во время замаха поворачиваемся за героиней
    void TrackPlayer()
    {
        if (!player) return;
        Vector3 to = player.position - transform.position; to.y = 0;
        if (to.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 10f * Time.deltaTime);
        FaceSprite(to);
    }

    IEnumerator Attack()
    {
        busy = true;
        IsTelegraphing = true;
        if (tintTelegraph) SetColor(telegraphColor);  // замах: красный
        float windup = UsesAnim ? strikeTime : telegraphTime;
        if (UsesAnim) PlayAnim(attackState, true);    // анимация: замах до strikeTime, потом удар
        bool melee = !projectilePrefab;
        const float lungeDur = 0.08f;
        float lungeAt = melee && strikeLunge > 0f ? Mathf.Max(0f, windup - lungeDur) : windup;
        for (float t = 0; t < lungeAt; t += Time.deltaTime) { TrackPlayer(); yield return null; }
        if (melee && strikeLunge > 0f)
        {
            // выпад вперёд к героине (но не сквозь неё)
            Vector3 to = player.position - transform.position; to.y = 0;
            float step = Mathf.Min(strikeLunge, Mathf.Max(0f, to.magnitude - 0.9f));
            Vector3 dir = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
            for (float t = 0; t < lungeDur; t += Time.deltaTime) { Move(dir * step * (Time.deltaTime / lungeDur)); yield return null; }
        }
        if (tintTelegraph) SetColor(baseColor);
        IsTelegraphing = false;
        LastStrikeTime = Time.time;
        if (TryGetComponent(out AttackSound snd)) snd.Play();   // звук удара, если есть
        if (projectilePrefab)
        {
            Vector3 aim = player.position;
            if (leadShots > 0f && playerCC)
            {
                // куда героиня прибежит, пока летит стрела
                var pr0 = projectilePrefab.GetComponent<Projectile>();
                float speed = pr0 ? Mathf.Max(1f, pr0.speed) : 12f;
                float flight = Vector3.Distance(transform.position, player.position) / speed;
                Vector3 v = playerCC.velocity; v.y = 0f;
                aim += v * flight * leadShots;
            }
            var dir = aim - transform.position; dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            var go = Instantiate(projectilePrefab, transform.position + Vector3.up * 0.5f, Quaternion.LookRotation(dir));
            if (go.TryGetComponent(out Projectile pr)) pr.damage = damage;
        }
        else if (Vector3.Distance(transform.position, player.position) < attackRange + 0.5f)
            playerHp.TakeDamage(damage);
        // доигрываем мах, затем стоим на последнем кадре (отдых после удара)
        if (UsesAnim) yield return new WaitForSeconds(Mathf.Max(0f, attackClipLength - strikeTime));
        ReleaseToken();                               // очередь свободна для следующего
        if (hitAndRun && melee && player)
        {
            // отбегаем назад-вбок, чтобы героиня не успела ответить
            Vector3 away = transform.position - player.position; away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            away = (away + Vector3.Cross(Vector3.up, away) * strafeSign * 0.4f).normalized;
            PlayAnim(runState, true);
            FaceSprite(away);
            const float runDur = 0.3f;
            for (float t = 0; t < runDur; t += Time.deltaTime) { Move(away * retreatDistance * (Time.deltaTime / runDur)); yield return null; }
        }
        yield return new WaitForSeconds(recoverTime);
        nextAttackAt = Time.time + NextDelay();
        busy = false;
        attackRoutine = null;
    }

    // Попадание героя: короткая белая вспышка и отталкивание (тяжёлых боссов — меньше)
    public void OnHit(Vector3 from, float force)
    {
        if (hp == null) hp = GetComponent<Health>();
        if (rend == null) rend = GetComponentInChildren<Renderer>();
        if (hp == null || hp.IsDead || !gameObject.activeInHierarchy) return;
        if (!noticed) { noticed = true; if (anim) anim.speed = 1f; }   // ударили — сразу заметил
        StartCoroutine(HitFlash());
        Vector3 d = transform.position - from; d.y = 0;
        float push = force * (1f - knockbackResist) / Mathf.Max(1f, transform.lossyScale.x);
        if (d.sqrMagnitude > 0.001f && push > 0f)
            StartCoroutine(Knock(d.normalized * push));
        // короткое оглушение от удара: замах сбивается, враг стоит
        if (hitStunTime > 0f && !IsStunned)
        {
            stunnedUntil = Mathf.Max(stunnedUntil, Time.time + hitStunTime);
            if (stunRoutine == null) stunRoutine = StartCoroutine(HitStun());
        }
    }

    IEnumerator HitStun()
    {
        if (attackRoutine != null) { StopCoroutine(attackRoutine); attackRoutine = null; }   // удар сбил замах
        ReleaseToken();
        IsTelegraphing = false;
        busy = true;
        if (UsesAnim && animState == attackState) { PlayAnim(runState, true); if (anim) anim.speed = 0f; }   // замах сорван: замираем
        if (!tintTelegraph || UsesAnim) SetColor(baseColor);
        while (Time.time < stunnedUntil) yield return null;
        if (anim) anim.speed = 1f;
        nextAttackAt = Time.time + NextDelay();
        if (!IsStunned) { busy = false; SetColor(baseColor); }
        stunRoutine = null;
    }

    IEnumerator HitFlash()
    {
        if (IsStunned) yield break;
        SetColor(hitFlashColor);
        yield return new WaitForSeconds(0.08f);
        if (!IsStunned) SetColor(IsTelegraphing && tintTelegraph ? telegraphColor : baseColor);
    }

    IEnumerator Knock(Vector3 offset)
    {
        const float dur = 0.1f;
        for (float t = 0; t < dur; t += Time.deltaTime)
        {
            Move(offset * (Time.deltaTime / dur));
            yield return null;
        }
    }

    // Оглушить на seconds секунд (вызывают тяжёлые удары героини)
    public void Stun(float seconds)
    {
        if (seconds <= 0f || IsStunned || hp == null || hp.IsDead) return;   // Баг №1: оглушение не повторяется, пока враг оглушён
        StartCoroutine(StunRoutine(seconds));
    }

    IEnumerator StunRoutine(float seconds)
    {
        if (IsStunned) yield break;
        if (attackRoutine != null) { StopCoroutine(attackRoutine); attackRoutine = null; }
        ReleaseToken();
        busy = true; IsStunned = true; IsTelegraphing = false;
        if (anim) anim.speed = 0f;                    // оглушён: замирает
        SetColor(staggerColor);                       // оглушён: жёлтый
        OnAnyStaggered?.Invoke();
        yield return new WaitForSeconds(seconds);
        IsStunned = false; busy = false;
        if (anim) anim.speed = 1f;
        animState = null;                             // после оглушения заново включим бег
        SetColor(baseColor);
    }
}
