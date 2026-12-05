using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Босс «Гонка убийств» (как Танатос в Hades): босс стоит в углу, бить её нельзя.
// Каждая волна — она щелчком вызывает мобов. Через Claim Start Delay секунд она начинает «забирать»
// мобов: помеченный моб мигает красным и через Mark Duration исчезает — очко ей.
// Успела добить помеченного — очко тебе. В конце: твоих очков столько же или больше — победа, меньше — смерть.
[RequireComponent(typeof(Health))]
public class BossKillRace : MonoBehaviour
{
    [Header("Вид")]
    public SpriteRenderer sprite;
    public Animator anim;
    public string idleState = "idle";
    public string attackState = "attack";
    [Tooltip("Момент щелчка в клипе атаки, секунды: тут появляются мобы. Атака играет только при вызове волны, остальное время — idle")]
    public float spawnTime = 0.52f;
    [Tooltip("Длина клипа атаки, секунды")]
    public float attackLength = 0.96f;
    [Tooltip("Нарисована ли лицом вправо")]
    public bool spriteFacesRight = true;

    [Header("Волны")]
    public GameObject[] minionPrefabs;
    public int waves = 3;
    public int mobsPerWave = 3;
    [Tooltip("Пауза перед первой волной, секунды")]
    public float startDelay = 1.5f;
    [Tooltip("Пауза между волнами, секунды")]
    public float wavePause = 2f;
    [Tooltip("Мобы появляются не ближе этого к героине, метры")]
    public float minSpawnDistance = 4f;
    [Tooltip("Отступ от стен комнаты при появлении мобов, метры")]
    public float spawnInset = 3f;
    [Range(0.1f, 2f), Tooltip("Здоровье мобов гонки от обычного (0.6 = 60%): гонка — на скорость, а не на долгое избиение")]
    public float minionHealthScale = 0.6f;

    [Header("Как босс забирает мобов")]
    [Tooltip("Через сколько секунд после начала волны босс начинает забирать мобов")]
    public float claimStartDelay = 6f;
    [Tooltip("Как часто она помечает следующего моба, секунды")]
    public float claimInterval = 3f;
    [Tooltip("Сколько секунд помеченный моб мигает, прежде чем исчезнуть (успей добить!)")]
    public float markDuration = 1.5f;
    public Color markColor = new Color(1f, 0.15f, 0.15f, 1f);

    public int PlayerKills { get; private set; }
    public int BossKills { get; private set; }
    public int Wave { get; private set; }
    public bool Finished { get; private set; }

    Health hp, playerHp;
    Transform player;
    Bounds area;
    readonly List<Health> waveMobs = new List<Health>();
    readonly HashSet<Health> claimed = new HashSet<Health>();
    readonly HashSet<Health> marked = new HashSet<Health>();
    float waveStartedAt;

    void Start()
    {
        hp = GetComponent<Health>();
        hp.godMode = true;                                 // бить её бесполезно
        if (PlayerStats.I) { player = PlayerStats.I.transform; playerHp = PlayerStats.I.GetComponent<Health>(); }

        // зона появления мобов — комната босса
        var room = GetComponentInParent<EncounterRoom>();
        var box = room ? room.GetComponent<BoxCollider>() : null;
        area = box ? new Bounds(box.transform.TransformPoint(box.center), Vector3.Scale(box.size, box.transform.lossyScale)) : new Bounds(transform.position, new Vector3(20f, 4f, 20f));   // из размеров коллайдера: работает, даже если он выключен
        area.Expand(new Vector3(-spawnInset * 2f, 0f, -spawnInset * 2f));

        Play(idleState);
        StartCoroutine(Fight());
    }

    void Update()
    {
        // смотрит на героиню
        if (!sprite || !player || !Camera.main) return;
        float side = Vector3.Dot(player.position - transform.position, Camera.main.transform.right);
        if (Mathf.Abs(side) > 0.1f) sprite.flipX = spriteFacesRight ? side < 0f : side > 0f;
    }

    void Play(string state)
    {
        if (anim && !string.IsNullOrEmpty(state)) anim.CrossFadeInFixedTime(state, 0f, 0, 0f);
    }

    IEnumerator Fight()
    {
        // ждём, пока закончатся кубики и героиня сможет двигаться
        while (PlayerCombat.I && PlayerCombat.I.Locked) yield return null;
        yield return new WaitForSeconds(startDelay);
        if (KillRaceUI.I) KillRaceUI.I.Show(true);
        UpdateUI();

        for (Wave = 1; Wave <= waves; Wave++)
        {
            UpdateUI();
            // щелчок — мобы появляются
            Play(attackState);
            yield return new WaitForSeconds(spawnTime);
            if (TryGetComponent(out AttackSound snd)) snd.Play();
            SpawnWave();
            yield return new WaitForSeconds(Mathf.Max(0f, attackLength - spawnTime));
            Play(idleState);

            waveStartedAt = Time.time;
            var claim = StartCoroutine(ClaimLoop());
            while (AliveCount() > 0) yield return null;   // волна закончится, когда мобов не останется
            StopCoroutine(claim);
            if (playerHp && playerHp.IsDead) yield break;
            if (Wave < waves) yield return new WaitForSeconds(wavePause);
        }

        Wave = waves;
        Finished = true;
        if (PlayerKills > BossKills) Win(); else Lose();   // победа — только если мобов убито больше, чем у босса (ничья = поражение)
    }

    void SpawnWave()
    {
        waveMobs.Clear();
        if (minionPrefabs == null || minionPrefabs.Length == 0) return;
        for (int i = 0; i < mobsPerWave; i++)
        {
            var prefab = minionPrefabs[Random.Range(0, minionPrefabs.Length)];
            var pos = RandomSpawnPoint();
            var go = Instantiate(prefab, pos, Quaternion.identity, transform.parent);
            if (!go.TryGetComponent(out Health h)) continue;
            if (!Mathf.Approximately(minionHealthScale, 1f)) h.SetMax(h.maxHealth * minionHealthScale, false);
            waveMobs.Add(h);
            var mob = h;
            h.OnDied += () => OnMobDied(mob);
        }
    }

    // Высота точки появления: земля под точкой + 1 м (как точки появления в комнатах),
    // иначе мобы висят в воздухе, если комната стоит не на нуле. NaN — над точкой камень/дерево
    static float GroundY(Vector3 p, float fallback)
    {
        var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 6f, p.z), Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, z) => x.distance.CompareTo(z.distance));
        foreach (var h in hits)
        {
            if (h.collider.CompareTag("Player") || h.collider.GetComponentInParent<Health>()) continue;   // враг или героиня
            if (h.collider is TerrainCollider || Terrain.activeTerrains.Length == 0) return h.point.y + 1f;
            return float.NaN;                                   // сверху камень или дерево — сюда нельзя
        }
        return fallback;
    }

    // Точка внутри дерева/камня (земля и враги не считаются)
    static bool InsideObstacle(Vector3 p)
    {
        foreach (var c in Physics.OverlapCapsule(p, p + Vector3.up, 0.6f, ~0, QueryTriggerInteraction.Ignore))
            if (!(c is TerrainCollider) && !c.CompareTag("Player") && !c.GetComponentInParent<Health>()) return true;
        return false;
    }

    Vector3 RandomSpawnPoint()
    {
        float y = (transform.parent ? transform.parent.position.y : 0f) + 1f;
        Vector3 best = new Vector3(area.center.x, y, area.center.z);
        for (int tries = 0; tries < 20; tries++)
        {
            var p = new Vector3(Random.Range(area.min.x, area.max.x), y, Random.Range(area.min.z, area.max.z));
            float gy = GroundY(p, y);
            if (float.IsNaN(gy)) { if (tries < 19) continue; gy = y; }
            p.y = gy;
            if (InsideObstacle(p) && tries < 19) continue;      // в дереве или камне — ищем другое место
            best = p;
            if (!player) break;
            Vector3 d = p - player.position; d.y = 0f;
            if (d.magnitude >= minSpawnDistance) break;
        }
        return best;
    }

    // Моб умер от удара героини (если его забрала босс — не считаем)
    void OnMobDied(Health mob)
    {
        if (claimed.Contains(mob)) return;
        PlayerKills++;
        UpdateUI();
    }

    int AliveCount()
    {
        int n = 0;
        foreach (var h in waveMobs) if (h && !h.IsDead && !claimed.Contains(h)) n++;
        return n;
    }

    // Босс по очереди помечает мобов и забирает их себе
    IEnumerator ClaimLoop()
    {
        while (Time.time < waveStartedAt + claimStartDelay) yield return null;
        while (true)
        {
            Health target = null;
            var candidates = new List<Health>();
            foreach (var h in waveMobs) if (h && !h.IsDead && !claimed.Contains(h) && !marked.Contains(h)) candidates.Add(h);
            if (candidates.Count > 0) target = candidates[Random.Range(0, candidates.Count)];
            if (target) yield return StartCoroutine(Mark(target));
            yield return new WaitForSeconds(claimInterval);
        }
    }

    IEnumerator Mark(Health mob)
    {
        marked.Add(mob);
        var ai = mob.GetComponent<EnemyAI>();
        var sr = ai && ai.sprite ? ai.sprite : mob.GetComponentInChildren<SpriteRenderer>();
        float t = 0f;
        while (t < markDuration)
        {
            if (!mob || mob.IsDead) yield break;            // героиня успела добить — очко ей
            if (sr) sr.color = Color.Lerp(Color.white, markColor, 0.5f + 0.5f * Mathf.Sin(t * 25f));   // мигает красным
            t += Time.deltaTime;
            yield return null;
        }
        if (!mob || mob.IsDead) yield break;
        // не успела — моб исчезает, очко боссу
        claimed.Add(mob);
        BossKills++;
        UpdateUI();
        DamagePopup.SpawnText(mob.transform.position + Vector3.up * 1.5f, "+1", markColor);   // очко ей
        Destroy(mob.gameObject);
    }

    void UpdateUI()
    {
        if (KillRaceUI.I) KillRaceUI.I.Set(PlayerKills, BossKills, Mathf.Clamp(Wave, 1, waves), waves);
    }

    void Win()
    {
        if (KillRaceUI.I) KillRaceUI.I.Message("ПОБЕДА! Ты быстрее босса!");
        if (DungeonMaster.I) DungeonMaster.I.Say("Гонка выиграна. Босс считает трупы и плачет.");
        StartCoroutine(HideUISoon());
        hp.godMode = false;
        hp.Kill();                                          // комната засчитает победу и выдаст оружие
    }

    void Lose()
    {
        if (KillRaceUI.I) KillRaceUI.I.Message("Босс оказался шустрее...");
        StartCoroutine(HideUISoon());
        if (playerHp) playerHp.Kill();                      // проиграла гонку — героиня погибает
    }

    IEnumerator HideUISoon()
    {
        yield return new WaitForSecondsRealtime(2.5f);
        if (KillRaceUI.I) KillRaceUI.I.Show(false);
    }

    void OnDestroy()
    {
        if (!Finished && KillRaceUI.I) KillRaceUI.I.Show(false);
    }
}
