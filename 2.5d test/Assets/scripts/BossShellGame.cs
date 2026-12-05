using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Босс «Угадай, где ракушка» (пляж).
// 1) Сцена с крыльями, сзади появляются 2 клона — все трое одинаковые.
// 2) Раунд: настоящая показывает ракушку, все трое ходят по комнате и путают игрока,
//    потом останавливаются — нужно ударить настоящую.
//    Угадала — у неё отнимается часть жизни. Не угадала — все трое 10 секунд атакуют.
// 3) После всех раундов — обычный бой: она с оставшейся жизнью + столько клонов, сколько было ошибок.
// Пока идёт угадайка, урон по ним не проходит.
[RequireComponent(typeof(Health))]
public class BossShellGame : MonoBehaviour
{
    [Header("Вид")]
    public SpriteRenderer sprite;
    public Animator anim;
    public string sceneState = "scene", idleState = "idle", walkState = "walk", attackState = "attack", showState = "show";
    public float sceneLength = 1.04f;
    public float showLength = 0.8f;
    [Range(0.2f, 1f), Tooltip("Скорость анимации показа ракушки: 1 = как нарисовано, 0.5 = вдвое медленнее (успеть разглядеть)")]
    public float showSpeed = 0.5f;
    [Tooltip("Сколько секунд после показа все стоят, прежде чем начать ходить")]
    public float showPause = 0.8f;
    public float attackLength = 0.64f;
    [Tooltip("Момент удара крылом в клипе атаки, секунды")]
    public float strikeTime = 0.36f;
    [Tooltip("Нарисована ли лицом вправо")]
    public bool spriteFacesRight = false;

    [Header("Вступление")]
    [Tooltip("Что она говорит, когда героиня заходит в комнату (пусто = без слов)")]
    public DialogueSO introDialogue;
    [Tooltip("Что она говорит после того, как показала ракушку, — перед вызовом клонов")]
    public DialogueSO afterShellDialogue;

    [Header("Клоны")]
    [Tooltip("Префаб клона: такой же спрайт, Animator, Health и коллайдер")]
    public GameObject clonePrefab;
    public int cloneCount = 2;
    [Tooltip("Где появляются клоны относительно неё: x — в стороны, z — назад")]
    public Vector2 cloneOffset = new Vector2(2.5f, 1.5f);
    [Tooltip("Через сколько секунд сцены с крыльями клоны вылетают из-за спины")]
    public float cloneEmergeAt = 0.45f;
    [Tooltip("Сколько длится вылет клона, секунды")]
    public float cloneEmergeTime = 0.45f;
    [Tooltip("Сколько оборотов вокруг своей оси делает клон, пока вылетает")]
    public float cloneSpins = 2f;
    [Tooltip("Как часто остаётся след-шлейф во время вылета, секунды (0 = без шлейфа)")]
    public float afterimageEvery = 0f;

    [Header("Раунды")]
    public int rounds = 3;
    [Tooltip("Сколько секунд они ходят и перемешиваются")]
    public float shuffleTime = 5f;
    public float walkSpeed = 4f;
    [Tooltip("Множитель скорости перемешивания по раундам: 1-й, 2-й, 3-й… (1 = обычная скорость)")]
    public float[] roundSpeed = { 1f, 1.5f, 2.1f };
    [Tooltip("Сколько секунд даётся на выбор (потом — как ошибка)")]
    public float guessTime = 8f;
    [Range(0f, 1f), Tooltip("Сколько жизни она теряет за каждый угаданный раунд (доля от максимума)")]
    public float damagePerCorrect = 0.3f;
    [Tooltip("Сколько секунд все трое атакуют после ошибки")]
    public float punishTime = 10f;

    [Header("Бой")]
    public float attackRange = 2.2f;
    public float chaseSpeed = 4.5f;
    public float damage = 2f;
    public float attackCooldown = 0.7f;
    [Tooltip("Жизнь клона в финальном бою")]
    public float cloneHealth = 40f;
    [Tooltip("Отступ от стен комнаты, метры")]
    public float roomInset = 2.5f;

    public int Round { get; private set; }
    public int Correct { get; private set; }
    public int Wrong { get; private set; }
    public string Phase { get; private set; } = "intro";

    // одна фигура: настоящая или клон
    class Figure
    {
        public Transform t; public SpriteRenderer sr; public Animator an; public Health hp;
        public bool real; public string state; public Vector3 target; public float nextAttack; public bool attacking;
    }

    readonly List<Figure> figures = new List<Figure>();
    Figure me;
    Health playerHp; Transform player;
    Bounds area;
    Figure guessed; bool guessing;
    bool fighting;            // фигуры гонятся за героиней и бьют

    void Start()
    {
        if (PlayerStats.I) { player = PlayerStats.I.transform; playerHp = PlayerStats.I.GetComponent<Health>(); }
        var room = GetComponentInParent<EncounterRoom>();
        var box = room ? room.GetComponent<BoxCollider>() : null;
        area = box ? new Bounds(box.transform.TransformPoint(box.center), Vector3.Scale(box.size, box.transform.lossyScale)) : new Bounds(transform.position, new Vector3(20f, 4f, 20f));   // из размеров коллайдера: работает, даже если он выключен
        area.Expand(new Vector3(-roomInset * 2f, 0f, -roomInset * 2f));

        me = MakeFigure(transform, sprite, anim, GetComponent<Health>(), true);
        me.hp.godMode = true; me.hp.quietInvulnerable = true;
        me.hp.OnDied += OnBossDied;
        Play(me, idleState);
        StartCoroutine(Fight());
    }

    Figure MakeFigure(Transform t, SpriteRenderer sr, Animator an, Health hp, bool real)
    {
        var f = new Figure { t = t, sr = sr, an = an, hp = hp, real = real };
        figures.Add(f);
        if (hp) hp.OnHitAttempt += () => OnFigureHit(f);
        return f;
    }

    void Play(Figure f, string state, bool restart = false)
    {
        if (f == null || !f.an || string.IsNullOrEmpty(state)) return;
        if (!restart && f.state == state) return;
        f.an.CrossFade(state, 0f, 0, f.real ? 0f : Random.value * 0.5f * (state == walkState || state == idleState ? 1f : 0f));
        f.state = state;
    }

    void Face(Figure f, Vector3 dir)
    {
        if (!f.sr || !Camera.main) return;
        float side = Vector3.Dot(dir, Camera.main.transform.right);
        if (Mathf.Abs(side) > 0.05f) f.sr.flipX = spriteFacesRight ? side < 0f : side > 0f;
    }

    IEnumerator Fight()
    {
        while (PlayerCombat.I && PlayerCombat.I.Locked) yield return null;     // ждём кубики
        yield return new WaitForSeconds(0.5f);

        // 0) говорит → показывает ракушку → снова говорит
        Phase = "intro";
        foreach (var f in figures) FacePlayer(f);
        yield return StartCoroutine(Say(introDialogue));
        yield return StartCoroutine(ShowShell());
        yield return new WaitForSeconds(0.3f);
        yield return StartCoroutine(Say(afterShellDialogue));
        if (KillRaceUI.I) { KillRaceUI.I.Show(true); KillRaceUI.I.SetLines("Найди настоящую!", ""); }

        // 1) сцена с крыльями, потом сзади появляются клоны
        Play(me, sceneState, true);
        yield return new WaitForSeconds(Mathf.Min(cloneEmergeAt, sceneLength));
        SpawnClones();                                                   // вылетают из-за спины, пока она раскрывает крылья
        yield return new WaitForSeconds(Mathf.Max(sceneLength - cloneEmergeAt, cloneEmergeTime + 0.1f * cloneCount));
        Play(me, idleState);
        yield return new WaitForSeconds(0.6f);

        // 2) раунды угадайки
        for (Round = 1; Round <= rounds; Round++)
        {
            UI();
            // настоящая показывает ракушку
            Phase = "show";
            foreach (var f in figures) { Play(f, idleState); FacePlayer(f); }
            yield return StartCoroutine(ShowShell());
            yield return new WaitForSeconds(showPause);
            Play(me, idleState);

            // все ходят и путают
            Phase = "shuffle";
            yield return StartCoroutine(Shuffle());

            // угадывай
            Phase = "guess";
            foreach (var f in figures) { Play(f, idleState); FacePlayer(f); }
            if (KillRaceUI.I) KillRaceUI.I.Message("Кто с ракушкой? Бей!");
            guessed = null; guessing = true;
            float until = Time.time + guessTime;
            while (guessed == null && Time.time < until) yield return null;
            guessing = false;

            if (guessed != null && guessed.real)
            {
                // угадала — она теряет жизнь
                Correct++;
                me.hp.godMode = false;
                me.hp.TakeDamage(me.hp.maxHealth * damagePerCorrect);
                me.hp.godMode = true;
                if (KillRaceUI.I) KillRaceUI.I.Message("Угадала! Наследница в ярости.");
                UI();
                yield return new WaitForSeconds(1.2f);
            }
            else
            {
                // ошибка — показываем, кто был настоящей, и все трое атакуют
                Wrong++;
                if (KillRaceUI.I) KillRaceUI.I.Message("Мимо! Это был клон.");
                yield return StartCoroutine(ShowShell());
                Phase = "punish";
                fighting = true;
                yield return new WaitForSeconds(punishTime);
                fighting = false;
                if (playerHp && playerHp.IsDead) yield break;
                foreach (var f in figures) Play(f, idleState);
                yield return new WaitForSeconds(0.8f);
            }
            if (KillRaceUI.I) KillRaceUI.I.Message("");
        }

        // 3) финальный бой: она + столько клонов, сколько было ошибок
        Phase = "final";
        // в финальном бою свиток не нужен: HP босса видно в BossHUD
        if (KillRaceUI.I) KillRaceUI.I.Show(false);
        int keep = Mathf.Min(Wrong, figures.Count - 1);
        for (int i = figures.Count - 1; i >= 0; i--)
        {
            var f = figures[i];
            if (f.real) continue;
            if (keep > 0) { keep--; f.hp.godMode = false; f.hp.quietInvulnerable = false; f.hp.SetMax(cloneHealth, false); continue; }
            DamagePopup.SpawnText(f.t.position + Vector3.up * 2f, "*", Color.white);
            Destroy(f.t.gameObject);
            figures.RemoveAt(i);
        }
        me.hp.godMode = false; me.hp.quietInvulnerable = false;
        UI();
        if (KillRaceUI.I) KillRaceUI.I.Message("");
        fighting = true;
    }

    // Реплика через окно диалога; ждём, пока игрок его закроет
    IEnumerator Say(DialogueSO dialogue)
    {
        if (dialogue == null || DialogueUI.I == null) yield break;
        DialogueUI.I.Play(dialogue);
        while (DialogueUI.IsOpen) yield return null;
        yield return null;
        while (PlayerCombat.I && PlayerCombat.I.Locked) yield return null;
    }

    // Настоящая показывает ракушку — медленнее, чтобы игрок успел заметить, кто это
    IEnumerator ShowShell()
    {
        if (me.an) me.an.speed = Mathf.Max(0.1f, showSpeed);
        Play(me, showState, true);
        yield return new WaitForSeconds(showLength / Mathf.Max(0.1f, showSpeed));
        if (me.an) me.an.speed = 1f;
        Play(me, idleState);
    }

    void SpawnClones()
    {
        if (!clonePrefab) return;
        Vector3 back = transform.position - (player ? player.position : transform.position - Vector3.forward);
        back.y = 0f; back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, back);
        for (int i = 0; i < cloneCount; i++)
        {
            float s = (i % 2 == 0 ? -1f : 1f) * cloneOffset.x * (1 + i / 2);
            var pos = Clamp(transform.position + side * s + back * cloneOffset.y);
            // появляется прямо за её спиной и оттуда вылетает на своё место
            var go = Instantiate(clonePrefab, transform.position + back * 0.4f, Quaternion.identity, transform.parent);
            var hp = go.GetComponent<Health>();
            if (hp) { hp.godMode = true; hp.quietInvulnerable = true; }
            var f = MakeFigure(go.transform, go.GetComponentInChildren<SpriteRenderer>(), go.GetComponentInChildren<Animator>(), hp, false);
            if (hp) hp.OnDied += () => { figures.Remove(f); Destroy(go, 0.1f); };
            Play(f, sceneState, true);    // появляются с той же сценой
            StartCoroutine(Emerge(f, pos, i * 0.1f));
        }
    }

    // Эффектный вылет клона: из-за спины на место, с вращением вокруг своей оси и шлейфом
    IEnumerator Emerge(Figure f, Vector3 to, float delay)
    {
        if (f.sr) f.sr.enabled = false;
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (f.t == null) yield break;
        if (f.sr) f.sr.enabled = true;
        Transform spr = f.sr ? f.sr.transform : null;
        Vector3 baseScale = spr ? spr.localScale : Vector3.one;
        Vector3 from = f.t.position;
        float nextGhost = 0f;
        for (float t = 0f; t < cloneEmergeTime; t += Time.deltaTime)
        {
            if (f.t == null) yield break;
            float k = t / cloneEmergeTime;
            float e = 1f - Mathf.Pow(1f - k, 3f);                         // быстро вылетает и мягко тормозит
            Vector3 p = Vector3.Lerp(from, to, e);
            p.y = from.y + Mathf.Sin(k * Mathf.PI) * 0.6f;                 // небольшой прыжок по дуге
            f.t.position = p;
            if (spr)
            {
                // вращение вокруг вертикальной оси: ширина спрайта сжимается и разворачивается
                float spin = Mathf.Cos(e * cloneSpins * Mathf.PI * 2f);
                float grow = Mathf.Lerp(0.6f, 1f, e);
                spr.localScale = new Vector3(baseScale.x * grow * (Mathf.Abs(spin) < 0.08f ? 0.08f * Mathf.Sign(spin + 0.0001f) : spin), baseScale.y * grow, baseScale.z);
            }
            if (afterimageEvery > 0f && t >= nextGhost) { nextGhost = t + afterimageEvery; Ghost(f.sr); }
            yield return null;
        }
        if (f.t == null) yield break;
        f.t.position = to;
        if (spr) spr.localScale = baseScale;
        Play(f, idleState);
    }

    // Полупрозрачный след: копия текущего кадра, которая быстро тает
    void Ghost(SpriteRenderer src)
    {
        if (!src || !src.sprite) return;
        var g = new GameObject("Afterimage");
        g.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
        g.transform.localScale = src.transform.lossyScale;
        var sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = src.sprite; sr.flipX = src.flipX; sr.sharedMaterial = src.sharedMaterial;
        sr.sortingOrder = src.sortingOrder - 1;
        sr.color = new Color(0.75f, 0.85f, 1f, 0.55f);
        StartCoroutine(FadeGhost(sr, 0.3f));
    }

    IEnumerator FadeGhost(SpriteRenderer sr, float time)
    {
        Color c = sr.color;
        for (float t = 0f; t < time && sr; t += Time.deltaTime)
        {
            sr.color = new Color(c.r, c.g, c.b, c.a * (1f - t / time));
            yield return null;
        }
        if (sr) Destroy(sr.gameObject);
    }

    // Множитель скорости для текущего раунда (если раундов больше, чем чисел, — берётся последнее)
    float RoundSpeed()
    {
        if (roundSpeed == null || roundSpeed.Length == 0) return 1f;
        return Mathf.Max(0.1f, roundSpeed[Mathf.Clamp(Round - 1, 0, roundSpeed.Length - 1)]);
    }

    IEnumerator Shuffle()
    {
        float end = Time.time + shuffleTime;
        float mul = RoundSpeed();
        foreach (var f in figures) { f.target = RandomPoint(); if (f.an) f.an.speed = mul; }   // и шагают быстрее
        while (Time.time < end)
        {
            foreach (var f in figures)
            {
                Vector3 d = f.target - f.t.position; d.y = 0f;
                if (d.magnitude < 0.4f) { f.target = RandomPoint(); continue; }
                Vector3 step = d.normalized * walkSpeed * mul * Time.deltaTime;
                f.t.position = Clamp(f.t.position + step);
                Face(f, d);
                Play(f, walkState);
            }
            yield return null;
        }
        foreach (var f in figures) if (f.an) f.an.speed = 1f;
    }

    void Update()
    {
        if (!fighting || player == null) return;
        if (playerHp && playerHp.IsDead) return;
        for (int i = 0; i < figures.Count; i++)
        {
            var f = figures[i];
            if (f.t == null || f.attacking || (f.hp && f.hp.IsDead)) continue;
            Vector3 to = player.position - f.t.position; to.y = 0f;
            Face(f, to);
            if (to.magnitude > attackRange)
            {
                // бежим к героине, не слипаясь с остальными
                Vector3 move = to.normalized;
                foreach (var o in figures)
                {
                    if (o == f || o.t == null) continue;
                    Vector3 away = f.t.position - o.t.position; away.y = 0f;
                    if (away.magnitude < 1.5f && away.sqrMagnitude > 0.0001f) move += away.normalized * (1.5f - away.magnitude);
                }
                f.t.position = Clamp(f.t.position + move.normalized * chaseSpeed * Time.deltaTime);
                Play(f, walkState);
            }
            else if (Time.time >= f.nextAttack) StartCoroutine(Attack(f));
            else Play(f, idleState);
        }
    }

    IEnumerator Attack(Figure f)
    {
        f.attacking = true;
        Play(f, attackState, true);
        yield return new WaitForSeconds(strikeTime);
        if (f.t && TryGetComponent(out AttackSound snd)) snd.Play();
        if (f.t && player && playerHp)
        {
            Vector3 d = player.position - f.t.position; d.y = 0f;
            if (d.magnitude <= attackRange + 0.6f) playerHp.TakeDamage(damage);
        }
        yield return new WaitForSeconds(Mathf.Max(0f, attackLength - strikeTime));
        f.nextAttack = Time.time + attackCooldown * Random.Range(0.8f, 1.3f);
        f.attacking = false;
    }

    void OnFigureHit(Figure f)
    {
        if (guessing && guessed == null) guessed = f;
    }

    void OnBossDied()
    {
        fighting = false;
        // клоны исчезают вместе с ней
        foreach (var f in figures) if (!f.real && f.t) Destroy(f.t.gameObject);
        if (KillRaceUI.I) KillRaceUI.I.Show(false);
    }

    void UI()
    {
        if (!KillRaceUI.I) return;
        if (Phase == "final") return;
        KillRaceUI.I.SetLines("ROUND " + Mathf.Clamp(Round, 1, rounds) + "/" + rounds, "OK " + Correct + "   X " + Wrong);
    }

    void FacePlayer(Figure f) { if (player) Face(f, player.position - f.t.position); }

    Vector3 RandomPoint() => new Vector3(Random.Range(area.min.x, area.max.x), transform.position.y, Random.Range(area.min.z, area.max.z));

    Vector3 Clamp(Vector3 p) => new Vector3(Mathf.Clamp(p.x, area.min.x, area.max.x), transform.position.y, Mathf.Clamp(p.z, area.min.z, area.max.z));

    void OnDestroy()
    {
        if (KillRaceUI.I && Phase != "final") KillRaceUI.I.Show(false);
    }
}
