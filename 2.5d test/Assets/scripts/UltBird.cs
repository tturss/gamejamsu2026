using UnityEngine;

// Одна птичка ульты. Создаётся из кода (PlayerUltimate), префаб не нужен.
// Explode — бежит вприпрыжку к цели и взрывается; Guard/Heal — кружит вокруг героини.
public class UltBird : MonoBehaviour
{
    public UltimateSO ult;
    public bool IsAlive { get; private set; } = true;

    // все птички ульт на сцене (курапатёнок ищет, кому помешать)
    public static readonly System.Collections.Generic.List<UltBird> All = new System.Collections.Generic.List<UltBird>();
    float stunnedUntil;
    // курапатёнок толкнул птичку: она растерялась и ничего не делает
    public bool Stunned => Time.time < stunnedUntil;
    UltBird chase;            // курапатёнок: за какой птичкой бежит
    float nextPest;           // курапатёнок: когда можно снова приставать

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Stun(float seconds)
    {
        stunnedUntil = Mathf.Max(stunnedUntil, Time.time + seconds);
        DamagePopup.SpawnText(transform.position + Vector3.up * 1.2f, "?!", new Color(1f, 1f, 0.6f));
    }

    Transform owner;          // героиня
    Health target;            // цель взрыва
    LayerMask enemyMask;
    float damage;
    float angle, born, nextHeal;
    SpriteRenderer sr;
    Transform body;           // дочерний объект с картинкой (прыгает и поворачивается к камере)
    Vector3 lastPos;
    float poofT = -1f;        // >= 0 — птичка исчезает (взрыв или приняла удар)

    // Создать птичку с картинкой из ульты
    public static UltBird Spawn(UltimateSO u, Transform owner, Vector3 pos, float angle, Health target, LayerMask mask, float damage)
    {
        var go = new GameObject("UltBird_" + u.kind);
        go.transform.position = pos;
        var b = go.AddComponent<UltBird>();
        b.ult = u; b.owner = owner; b.angle = angle; b.target = target; b.enemyMask = mask; b.damage = damage;
        b.body = new GameObject("Sprite").transform;
        b.body.SetParent(go.transform, false);
        b.sr = b.body.gameObject.AddComponent<SpriteRenderer>();
        b.sr.sprite = u.birdSprite;
        if (u.birdSprite)
        {
            float h = u.birdSprite.bounds.size.y;
            b.body.localScale = Vector3.one * (h > 0 ? u.birdSize / h : 1f);
        }
        b.born = Time.time;
        b.nextHeal = Time.time + u.healInterval * (0.5f + 0.5f * Random.value);   // не все лечат в один момент
        b.lastPos = pos;
        return b;
    }

    void Update()
    {
        if (poofT >= 0f) { Poof(); return; }
        if (!owner) { Destroy(gameObject); return; }
        if (ult.kind == UltimateKind.Explode) Run();
        else if (ult.kind == UltimateKind.Chick) Pester();
        else Orbit();
        StandOnFloor();
    }

    // Птичка всегда на полу: корень — на высоте пола, картинка — ногами на корне
    void StandOnFloor()
    {
        var p = transform.position;
        if (SpriteGrounder.FindFloor(p, transform, ~0, out float floor)) p.y = floor;
        else if (owner) p.y = owner.position.y;
        transform.position = p;
    }

    // Насколько поднять картинку, чтобы низ птички был на полу
    float FeetUp => ult.birdSprite ? -SpriteGrounder.Bottom(ult.birdSprite) * BaseScale.y : ult.birdSize * 0.5f;

    // Высота прыжка в момент t
    float Hop(float t, float height, float perSecond) => Mathf.Abs(Mathf.Sin(t * perSecond * Mathf.PI)) * height;

    void Run()
    {
        float t = Time.time - born;
        Vector3 pos = transform.position;
        if (Stunned) { born += Time.deltaTime; body.localPosition = Vector3.up * FeetUp; return; }   // растерялась: стоит, время до взрыва не идёт
        Vector3 goal = target && !target.IsDead ? target.transform.position : pos + Flat(transform.forward);
        Vector3 to = goal - pos; to.y = 0f;
        if (to.sqrMagnitude > 0.01f) transform.forward = to.normalized;
        transform.position = pos + Flat(transform.forward) * ult.runSpeed * Time.deltaTime;

        // подпрыгивает: высота по модулю синуса
        body.localPosition = Vector3.up * (FeetUp + Hop(t, ult.hopHeight, ult.hopsPerSecond));

        bool reached = target && !target.IsDead && to.magnitude < 0.9f;
        if (reached || t > ult.maxRunTime) Explode();
    }

    void Orbit()
    {
        angle += ult.orbitSpeed * Time.deltaTime;
        Vector3 off = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * ult.orbitRadius;
        transform.position = owner.position + off;
        // бегает по полу маленькими прыжками (у каждой птички свой ритм)
        body.localPosition = Vector3.up * (FeetUp + Hop(Time.time + angle * 0.003f, ult.orbitHopHeight, ult.hopsPerSecond));

        if (ult.kind == UltimateKind.Heal && Time.time >= nextHeal && !Stunned)
        {
            nextHeal = Time.time + ult.healInterval;
            var hp = owner.GetComponent<Health>();
            if (hp) hp.Heal(ult.healAmount);
            poofPulse = 0.25f;
        }
        if (Time.time - born > ult.duration) Vanish();
    }

    // Курапатёнок: подбегает к другим птичкам ульт и толкает их — они растерянно стоят и не работают.
    // Если других птичек нет — бегает вокруг героини и иногда клюёт врага рядом (совсем слабо).
    void Pester()
    {
        float t = Time.time - born;
        if (!chase || !chase.IsAlive || chase.Stunned)
        {
            chase = null;
            float best = float.MaxValue;
            if (Time.time >= nextPest)
                foreach (var b in All)
                {
                    if (!b || b == this || !b.IsAlive || b.Stunned || b.ult.kind == UltimateKind.Chick) continue;
                    float d = (b.transform.position - transform.position).sqrMagnitude;
                    if (d < best) { best = d; chase = b; }
                }
        }
        Vector3 pos = transform.position;
        Vector3 goal;
        if (chase) goal = chase.transform.position;
        else
        {
            angle += ult.orbitSpeed * Time.deltaTime;
            goal = owner.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * ult.orbitRadius;
        }
        Vector3 to = goal - pos; to.y = 0f;
        if (to.sqrMagnitude > 0.0025f)
        {
            transform.forward = to.normalized;
            transform.position = pos + to.normalized * Mathf.Min(to.magnitude, ult.runSpeed * Time.deltaTime);
        }
        body.localPosition = Vector3.up * (FeetUp + Hop(t, ult.hopHeight, ult.hopsPerSecond));

        if (chase && to.magnitude < 0.6f)
        {
            chase.Stun(ult.stunTime);
            DamagePopup.SpawnText(transform.position + Vector3.up * 1f, "пип!", Color.white);
            chase = null;
            nextPest = Time.time + 0.4f;
        }
        else if (!chase && Time.time >= nextHeal)
        {
            // клюнуть врага рядом
            nextHeal = Time.time + ult.healInterval;
            foreach (var c in Physics.OverlapSphere(transform.position, ult.explodeRadius, enemyMask))
            {
                var h = c.GetComponentInParent<Health>();
                if (!h || h.IsDead || h.isPlayer) continue;
                h.TakeDamage(damage);
                break;
            }
        }
        if (t > ult.duration) Vanish();
    }

    float poofPulse;   // короткое «дыхание» птички при лечении

    void LateUpdate()
    {
        if (!body) return;
        // во время диалога птичек не видно
        if (sr) sr.enabled = !DialogueUI.IsOpen;
        var cam = Camera.main;
        if (cam) body.rotation = cam.transform.rotation;
        // разворот картинки по направлению движения (на картинке птичка смотрит влево)
        Vector3 move = transform.position - lastPos;
        lastPos = transform.position;
        if (cam && sr && move.sqrMagnitude > 0.000001f)
        {
            float x = Vector3.Dot(move, cam.transform.right);
            if (Mathf.Abs(x) > 0.0005f) sr.flipX = x > 0f;
        }
        if (poofPulse > 0f && poofT < 0f)
        {
            poofPulse -= Time.deltaTime;
            float k = 1f + Mathf.Sin(Mathf.Clamp01(poofPulse / 0.25f) * Mathf.PI) * 0.25f;
            body.localScale = BaseScale * k;
        }
    }

    Vector3 BaseScale => Vector3.one * (ult.birdSprite && ult.birdSprite.bounds.size.y > 0 ? ult.birdSize / ult.birdSprite.bounds.size.y : 1f);

    void Explode()
    {
        if (!IsAlive) return;
        IsAlive = false;
        foreach (var c in Physics.OverlapSphere(transform.position, ult.explodeRadius, enemyMask))
        {
            var h = c.GetComponentInParent<Health>();
            if (!h || h.IsDead || h.isPlayer) continue;
            h.TakeDamage(damage);
        }
        DamagePopup.SpawnText(transform.position + Vector3.up * 1.2f, "BOOM", new Color(1f, 0.6f, 0.2f));
        poofT = 0f;
    }

    // Птичка приняла удар на себя (Guard)
    public void Block()
    {
        if (!IsAlive) return;
        IsAlive = false;
        DamagePopup.SpawnText(transform.position + Vector3.up * 1.6f, "BLOCK", new Color(0.6f, 0.9f, 1f));
        poofT = 0f;
    }

    // Время вышло — тихо исчезает
    public void Vanish()
    {
        if (!IsAlive) return;
        IsAlive = false;
        poofT = 0f;
    }

    // Исчезновение: раздувается и тает за 0.25 с
    void Poof()
    {
        poofT += Time.deltaTime;
        float k = poofT / 0.25f;
        body.localScale = BaseScale * (1f + k * 0.8f);
        if (sr) { var c = sr.color; c.a = 1f - k; sr.color = c; }
        if (k >= 1f) Destroy(gameObject);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward; }
}
