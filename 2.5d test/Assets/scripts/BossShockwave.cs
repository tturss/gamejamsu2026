using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Босс леса: лежит в центре комнаты и не двигается.
// По очереди: несколько звуковых волн (кольцо по полу, его нужно пройти рывком) → призыв мобов → снова волны…
// Её можно бить, у неё обычное здоровье.
[RequireComponent(typeof(Health))]
public class BossShockwave : MonoBehaviour
{
    [Header("Вид")]
    public SpriteRenderer sprite;
    public Animator anim;
    public string idleState = "idle", attackState = "attack";
    [Tooltip("Момент хлопка крылом в клипе атаки, секунды: тут выходит волна или появляются мобы")]
    public float strikeTime = 0.76f;
    public float attackLength = 0.84f;
    [Tooltip("Ставить босса в центр комнаты")]
    public bool moveToRoomCenter = true;

    [Header("Ритм")]
    [Tooltip("Пауза между действиями, секунды")]
    public float pause = 1.6f;
    [Tooltip("Пауза перед первым действием, секунды")]
    public float startDelay = 1f;

    [Header("Звуковая волна")]
    [Tooltip("Скорость, с которой кольцо расходится, м/с")]
    public float waveSpeed = 8f;
    [Tooltip("Толщина кольца, метры (чем толще, тем сложнее проскочить)")]
    public float waveThickness = 1.2f;
    [Tooltip("До какого радиуса доходит кольцо, метры")]
    public float waveMaxRadius = 18f;
    public float waveDamage = 2f;
    [Tooltip("Твоя картинка кольца (можно несколько кадров — будут сменяться). Пусто = кольцо рисуется кодом")]
    public Sprite[] waveSprites;
    [Tooltip("Толщина нарисованного кольца как доля радиуса (0.18 = кольцо занимает 18% радиуса). Это и есть зона урона")]
    [Range(0.02f, 1f)] public float spriteRingWidth = 0.18f;
    [Tooltip("Кадров в секунду для картинок кольца")]
    public float spriteFps = 10f;
    [Tooltip("Цвет заливки кольца (полупрозрачный)")]
    public Color waveColor = new Color(1f, 0.92f, 0.7f, 0.35f);
    [Tooltip("Цвет контура кольца — как обводка в твоём арте")]
    public Color inkColor = new Color(0.48f, 0.09f, 0.09f, 1f);
    [Tooltip("Толщина контура, метры")]
    public float inkWidth = 0.12f;
    [Tooltip("Насколько кольцо неровное, метры (0 = идеальный круг)")]
    public float wobble = 0.18f;
    [Tooltip("Сколько раз в секунду линия «дрожит», как рисованная анимация")]
    public float boilFps = 10f;

    [Header("Призыв")]
    public GameObject[] minionPrefabs;
    public int minionsPerSummon = 2;
    [Tooltip("Больше этого числа мобов живыми одновременно не будет")]
    public int maxMinions = 3;
    [Tooltip("Сколько волн подряд перед одним призывом мобов")]
    public int wavesPerSummon = 2;
    [Tooltip("На каком расстоянии от неё появляются мобы, метры")]
    public float summonDistance = 4f;

    Health hp, playerHp;
    Transform player;
    float floorY;
    readonly List<Health> minions = new List<Health>();
    Color baseColor = Color.white;

    void Start()
    {
        hp = GetComponent<Health>();
        if (PlayerStats.I) { player = PlayerStats.I.transform; playerHp = PlayerStats.I.GetComponent<Health>(); }
        var room = GetComponentInParent<EncounterRoom>();
        var box = room ? room.GetComponent<BoxCollider>() : null;
        if (box && moveToRoomCenter)
        {
            Vector3 c = box.transform.TransformPoint(box.center);
            transform.position = new Vector3(c.x, transform.position.y, c.z);
        }
        floorY = FindFloor() + 0.05f;
        if (sprite) baseColor = sprite.color;
        hp.OnHealthChanged += _ => { if (sprite && gameObject.activeInHierarchy) StartCoroutine(Flash()); };
        hp.OnDied += OnDied;
        Play(idleState);
        StartCoroutine(Fight());
    }

    // Высота пола под боссом: луч вниз до земли (террейн, пол комнаты).
    // Раньше бралась высота объекта комнаты — если он висит над полом, волна летела в воздухе
    float FindFloor()
    {
        float best = float.NegativeInfinity;
        var hits = Physics.RaycastAll(transform.position + Vector3.up * 3f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform) || h.collider.CompareTag("Player")) continue;
            if (h.collider.GetComponentInParent<Health>()) continue;      // не враги и не героиня
            if (h.point.y > best) best = h.point.y;
        }
        if (!float.IsNegativeInfinity(best)) return best;
        return transform.parent ? transform.parent.position.y : 0f;
    }

    // Смерть: убираем волны, прячем полоску сверху, исчезаем (как обычные враги)
    void OnDied()
    {
        StopAllCoroutines();
        foreach (var w in waves) if (w) Destroy(w);
        waves.Clear();
        if (sprite) sprite.color = baseColor;
        if (KillRaceUI.I) KillRaceUI.I.Show(false);
        Destroy(gameObject, 0.1f);
    }

    readonly List<GameObject> waves = new List<GameObject>();

    void Play(string state) { if (anim && !string.IsNullOrEmpty(state)) anim.CrossFadeInFixedTime(state, 0f, 0, 0f); }

    IEnumerator Fight()
    {
        while (PlayerCombat.I && PlayerCombat.I.Locked) yield return null;     // ждём кубики
        // свиток с процентами HP не нужен: у босса есть полоска здоровья в BossHUD
        yield return new WaitForSeconds(startDelay);
        int wavesDone = 0;
        while (!hp.IsDead)
        {
            if (playerHp && playerHp.IsDead) yield break;
            // после нескольких волн — призыв, но только если мобов не слишком много
            minions.RemoveAll(m => m == null || m.IsDead);
            bool summon = wavesDone >= Mathf.Max(1, wavesPerSummon) && minions.Count < maxMinions;
            // хлопок крылом: волна или призыв
            Play(attackState);
            yield return new WaitForSeconds(strikeTime);
            if (TryGetComponent(out AttackSound snd)) snd.Play();
            if (summon) { Summon(); wavesDone = 0; }
            else { StartCoroutine(Wave()); wavesDone++; }
            yield return new WaitForSeconds(Mathf.Max(0f, attackLength - strikeTime));
            Play(idleState);
            yield return new WaitForSeconds(pause);
        }
    }

    LineRenderer MakeLine(Transform parent, Color color, float width, int order)
    {
        var go = new GameObject("Line");
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = RingSegments; lr.loop = true; lr.useWorldSpace = true;
        lr.alignment = LineAlignment.TransformZ;      // лежит на полу, а не ленточкой к камере
        lr.widthMultiplier = width;
        lr.startColor = lr.endColor = color;
        lr.sortingOrder = order;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = lineMat;
        return lr;
    }

    const int RingSegments = 64;
    static Material lineMat;

    // Случайная толщина вдоль линии — как мазок кистью
    static AnimationCurve BrushCurve()
    {
        var c = new AnimationCurve();
        for (int i = 0; i <= 8; i++) c.AddKey(i / 8f, Random.Range(0.55f, 1.25f));
        return c;
    }

    // Кольцо расходится от неё по полу. Задевает героиню, только если она не в рывке.
    // Выглядит как рисованное: неровный круг с тёмной обводкой, линия «дрожит» несколько раз в секунду
    IEnumerator Wave()
    {
        if (!lineMat)
        {
            var shader = Shader.Find("Sprites/Default");
            lineMat = shader ? new Material(shader) : (sprite ? sprite.sharedMaterial : null);
        }
        if (waveSprites != null && waveSprites.Length > 0 && waveSprites[0]) { yield return SpriteWave(); yield break; }
        var go = new GameObject("Shockwave");
        waves.Add(go);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var fill = MakeLine(go.transform, waveColor, waveThickness, 0);
        var inner = MakeLine(go.transform, inkColor, inkWidth, 1);
        var outer = MakeLine(go.transform, inkColor, inkWidth * 1.4f, 1);
        bool hit = false;
        Vector3 center = new Vector3(transform.position.x, floorY, transform.position.z);
        float seed = 0f, nextBoil = 0f;
        for (float r = 0.5f; r < waveMaxRadius; r += waveSpeed * Time.deltaTime)
        {
            // новая «дрожь» линии — как перерисованный кадр
            if (Time.time >= nextBoil)
            {
                nextBoil = Time.time + 1f / Mathf.Max(1f, boilFps);
                seed = Random.Range(0f, 100f);
                inner.widthCurve = BrushCurve();
                outer.widthCurve = BrushCurve();
            }
            float half = waveThickness * 0.5f;
            for (int i = 0; i < RingSegments; i++)
            {
                float a = i * Mathf.PI * 2f / RingSegments;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float n1 = (Mathf.PerlinNoise(seed + ca * 1.5f, seed + sa * 1.5f) - 0.5f) * 2f * wobble;
                float n2 = (Mathf.PerlinNoise(seed + 40f + ca * 2.5f, seed + sa * 2.5f) - 0.5f) * wobble;
                Vector3 dirA = new Vector3(ca, 0f, sa);
                fill.SetPosition(i, center + dirA * (r + n1));
                inner.SetPosition(i, center + dirA * Mathf.Max(0.05f, r - half + n1 + n2) + Vector3.up * 0.01f);
                outer.SetPosition(i, center + dirA * (r + half + n1 - n2) + Vector3.up * 0.01f);
            }
            float fade = 1f - r / waveMaxRadius * 0.75f;                     // к краю бледнеет
            Color cf = waveColor; cf.a *= fade; fill.startColor = fill.endColor = cf;
            Color ci = inkColor; ci.a *= fade; inner.startColor = inner.endColor = outer.startColor = outer.endColor = ci;

            // героиня на кольце и не в рывке — получает урон (один раз за волну)
            if (!hit && player && playerHp && !playerHp.IsDead)
            {
                Vector3 d = player.position - center; d.y = 0f;
                if (Mathf.Abs(d.magnitude - r) < waveThickness * 0.5f && !playerHp.IsInvulnerable)
                {
                    playerHp.TakeDamage(waveDamage);
                    hit = true;
                }
            }
            yield return null;
        }
        waves.Remove(go);
        Destroy(go);
    }

    // Волна из нарисованной картинки: кольцо лежит на полу и растёт целиком.
    // Внешний край картинки = радиус волны, урон — на всей толщине нарисованного кольца
    IEnumerator SpriteWave()
    {
        var go = new GameObject("Shockwave");
        waves.Add(go);
        Vector3 center = new Vector3(transform.position.x, floorY, transform.position.z);
        go.transform.SetPositionAndRotation(center, Quaternion.Euler(90f, 0f, 0f));
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sharedMaterial = lineMat;
        sr.sprite = waveSprites[0];
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        float size = Mathf.Max(0.01f, waveSprites[0].bounds.size.x);   // диаметр картинки при масштабе 1
        bool hit = false;
        float t = 0f;
        for (float r = 0.5f; r < waveMaxRadius; r += waveSpeed * Time.deltaTime)
        {
            t += Time.deltaTime;
            var frame = waveSprites[(int)(t * spriteFps) % waveSprites.Length];
            if (frame) sr.sprite = frame;
            go.transform.localScale = Vector3.one * (2f * r / size);
            sr.color = new Color(1f, 1f, 1f, 1f - r / waveMaxRadius * 0.75f);   // к краю бледнеет

            if (!hit && player && playerHp && !playerHp.IsDead)
            {
                Vector3 d = player.position - center; d.y = 0f;
                float dist = d.magnitude;
                if (dist <= r && dist >= r * (1f - spriteRingWidth) && !playerHp.IsInvulnerable)
                {
                    playerHp.TakeDamage(waveDamage);
                    hit = true;
                }
            }
            yield return null;
        }
        waves.Remove(go);
        Destroy(go);
    }

    void Summon()
    {
        minions.RemoveAll(m => m == null || m.IsDead);
        if (minionPrefabs == null || minionPrefabs.Length == 0) return;
        int count = Mathf.Min(minionsPerSummon, maxMinions - minions.Count);
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector3 pos = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * summonDistance;
            pos.y = floorY - 0.05f + 1f;
            var prefab = minionPrefabs[Random.Range(0, minionPrefabs.Length)];
            var go = Instantiate(prefab, pos, Quaternion.identity, transform.parent);
            if (go.TryGetComponent(out Health h)) minions.Add(h);
        }
    }

    IEnumerator Flash()
    {
        if (!sprite) yield break;
        sprite.color = new Color(1f, 0.45f, 0.45f, baseColor.a);
        yield return new WaitForSeconds(0.08f);
        if (sprite) sprite.color = baseColor;
    }
}
