using UnityEngine;

// Эффекты баффов на героине. Вешается на героиню (рядом с PlayerStats).
// Какие баффы взяты — в RunState; тут только как они работают и насколько сильны.
// Каждый повтор баффа (стак) усиливает эффект.
[RequireComponent(typeof(Health))]
public class PlayerBuffs : MonoBehaviour
{
    public static PlayerBuffs I;

    [Header("Ранняя пташка")]
    [Tooltip("Сколько секунд от начала боя действует")]
    public float earlyBirdTime = 10f;
    [Tooltip("Прибавка ко всем характеристикам (за каждый стак)")]
    public int earlyBirdBonus = 4;

    [Header("Ни пуха ни пера")]
    [Range(0f, 1f), Tooltip("Шанс не получить урон (за каждый стак)")]
    public float dodgeChance = 0.1f;
    [Range(0f, 1f), Tooltip("Больше этого шанс не поднимется, сколько ни бери")]
    public float maxDodgeChance = 0.5f;

    [Header("Феникс")]
    [Range(0.1f, 1f), Tooltip("Сколько здоровья (доля от максимума) после воскрешения")]
    public float phoenixHeal = 0.5f;
    [Tooltip("Сколько секунд после воскрешения героиня неуязвима")]
    public float phoenixInvulnerable = 1.5f;

    [Header("Петушиный бой")]
    [Tooltip("Прибавка к урону за каждое попадание в серии (0.08 = +8%), за каждый стак")]
    public float comboDamageStep = 0.08f;
    [Tooltip("Больше этой прибавки не будет (1 = урон вдвое)")]
    public float comboDamageMax = 1f;
    [Tooltip("Серия обрывается, если столько секунд никого не била")]
    public float comboResetTime = 2f;

    [Header("Невидимка")]
    [Tooltip("Сколько секунд от начала боя враги не видят героиню (за каждый стак)")]
    public float invisibleTime = 6f;
    [Range(0f, 1f), Tooltip("Насколько прозрачна героиня, пока невидима")]
    public float invisibleAlpha = 0.4f;

    [Header("Злая птица")]
    [Tooltip("Прибавка к урону при почти нулевом здоровье (0.6 = +60%), за каждый стак")]
    public float angryAttack = 0.6f;
    [Tooltip("Прибавка к скорости при почти нулевом здоровье (0.4 = +40%), за каждый стак")]
    public float angrySpeed = 0.4f;

    [Header("Двух воробьёв одним выстрелом")]
    [Tooltip("Сколько раз снаряд отскакивает к следующему врагу (за каждый стак)")]
    public int ricochetsPerStack = 2;
    [Tooltip("Как далеко снаряд ищет следующего врага, метры")]
    public float ricochetRadius = 10f;

    [Header("Орлиный глаз")]
    [Tooltip("Прибавка к дальности атаки (0.3 = +30%), за каждый стак")]
    public float eagleRange = 0.3f;

    [Header("Попка-дурак")]
    [Tooltip("Угол между снарядами, градусы")]
    public float extraShotSpread = 10f;

    [Header("Синица в руках")]
    [Tooltip("Прибавка к скорости удара (0.25 = +25%), за каждый стак")]
    public float titmouseSpeed = 0.25f;
    [Tooltip("На сколько уменьшается дальность (0.15 = −15%), за каждый стак")]
    public float titmouseRange = 0.15f;

    [Header("Ястребиное пике")]
    [Tooltip("Прибавка к урону удара в рывке (0.5 = +50%), за каждый стак")]
    public float hawkDamage = 0.5f;

    [Header("Птицы одного полёта")]
    [Tooltip("Прибавка к урону по врагу, если рядом есть такие же (0.3 = +30%), за каждый стак")]
    public float flockDamage = 0.3f;

    Health hp;
    PlayerStats stats;
    PlayerController pc;
    SpriteRenderer[] sprites;
    float fightStart = -999f;
    bool earlyOn, invisibleShown;
    int streak;
    float lastHitAt = -10f;

    static int S(BuffKind k) => RunState.I ? RunState.I.Stacks(k) : 0;

    void Awake()
    {
        I = this;
        hp = GetComponent<Health>();
        stats = GetComponent<PlayerStats>();
        pc = GetComponent<PlayerController>();
        sprites = GetComponentsInChildren<SpriteRenderer>(true);
        hp.TryDodge = Dodge;
        hp.TryCheatDeath = CheatDeath;
    }

    // Бой в комнате начался (кубики расставлены): отсчёт для Ранней пташки и Невидимки
    public void FightStarted()
    {
        fightStart = Time.time;
        streak = 0;
    }

    float SinceFight => Time.time - fightStart;

    // Ранняя пташка: прибавка ко всем характеристикам прямо сейчас (её читает PlayerStats)
    public int TempStatBonus => earlyOn ? earlyBirdBonus * S(BuffKind.EarlyBird) : 0;

    // Невидимка: враги не замечают героиню
    public bool Invisible
    {
        get
        {
            int n = S(BuffKind.Invisible);
            return n > 0 && SinceFight >= 0f && SinceFight < invisibleTime * n;
        }
    }

    void Update()
    {
        // Ранняя пташка включилась или кончилась — пересчитать характеристики
        bool early = S(BuffKind.EarlyBird) > 0 && SinceFight >= 0f && SinceFight < earlyBirdTime;
        if (early != earlyOn)
        {
            earlyOn = early;
            if (stats) stats.Refresh();
        }

        // невидимую героиню видно полупрозрачной
        bool inv = Invisible;
        if (inv != invisibleShown)
        {
            invisibleShown = inv;
            foreach (var s in sprites)
            {
                if (!s) continue;
                var c = s.color; c.a = inv ? invisibleAlpha : 1f; s.color = c;
            }
        }

        // серия ударов обрывается, если долго никого не била
        if (streak > 0 && Time.time - lastHitAt > comboResetTime) streak = 0;

        // Злая птица: скорость растёт, когда здоровья мало
        if (pc && stats) pc.speed = stats.Speed * SpeedMul;
    }

    float Missing => hp && hp.maxHealth > 0f ? Mathf.Clamp01(1f - hp.Current / hp.maxHealth) : 0f;

    // Удар попал (хотя бы по одному врагу) — серия растёт
    public void RegisterHit()
    {
        streak++;
        lastHitAt = Time.time;
    }

    // Множитель урона в момент удара или выстрела
    public float OutgoingMul(bool dashAttack)
    {
        float m = 1f;
        int c = S(BuffKind.CockOfTheWalk);
        if (c > 0) m *= 1f + Mathf.Min(comboDamageMax, streak * comboDamageStep * c);
        int a = S(BuffKind.AngryBird);
        if (a > 0) m *= 1f + Missing * angryAttack * a;
        int h = S(BuffKind.HawkDive);
        if (h > 0 && dashAttack) m *= 1f + hawkDamage * h;
        return m;
    }

    // Множитель урона по конкретному врагу (Птицы одного полёта)
    public float TargetMul(Health target)
    {
        int f = S(BuffKind.BirdsOfFeather);
        if (f == 0 || !target) return 1f;
        string kind = Kind(target.name);
        int same = 0;
        foreach (var e in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
        {
            var h = e.GetComponent<Health>();
            if (h && !h.IsDead && Kind(e.name) == kind) same++;
        }
        return same >= 2 ? 1f + flockDamage * f : 1f;
    }

    // у копий врага имя «Враг(Clone)» — сравниваем без хвоста
    static string Kind(string n) => n.Replace("(Clone)", "").Trim();

    // Дальность атаки (Орлиный глаз — больше, Синица в руках — меньше)
    public float RangeMul => (1f + eagleRange * S(BuffKind.EagleEye)) * Mathf.Pow(1f - titmouseRange, S(BuffKind.Titmouse));
    // Скорость удара (Синица в руках)
    public float AttackSpeedMul => 1f + titmouseSpeed * S(BuffKind.Titmouse);
    // Сколько дополнительных снарядов (Попка-дурак)
    public int ExtraShots => S(BuffKind.DoubleShot);
    // Сколько раз снаряд отскакивает (Двух воробьёв одним выстрелом)
    public int Ricochets => S(BuffKind.Ricochet) * ricochetsPerStack;
    // Скорость бега (Злая птица)
    public float SpeedMul => 1f + Missing * angrySpeed * S(BuffKind.AngryBird);

    Vector3 PopupPos => transform.position + Vector3.up * (hp ? hp.popupHeight : 1f);

    // Ни пуха ни пера: урон не прошёл
    bool Dodge()
    {
        int n = S(BuffKind.NoFeather);
        if (n == 0) return false;
        if (Random.value >= Mathf.Min(maxDodgeChance, dodgeChance * n)) return false;
        DamagePopup.SpawnText(PopupPos, "МИМО!", new Color(0.6f, 0.8f, 1f));
        return true;
    }

    // Феникс: вместо смерти — снова на ногах. Возвращает долю здоровья (0 — умерла по-настоящему)
    float CheatDeath()
    {
        var r = RunState.I;
        if (!r || r.phoenixUsed >= S(BuffKind.Phoenix)) return 0f;
        r.phoenixUsed++;
        hp.MakeInvulnerable(phoenixInvulnerable);
        DamagePopup.SpawnText(PopupPos, "ФЕНИКС!", new Color(1f, 0.6f, 0.2f));
        return phoenixHeal;
    }
}
