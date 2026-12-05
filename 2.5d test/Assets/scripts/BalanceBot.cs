using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Бот-тестер для проверки баланса и врагов. Вешается на героиню (PlayerRig), по умолчанию выключен.
// F12 в игре — включить/выключить. Бот сам:
//   идёт по комнатам биома (переносится в следующую незачищенную), листает диалоги,
//   расставляет кубики, берёт баффы, бьёт ближайшего врага;
//   уворачивается рывком от замаха врага, от летящей стрелы и от волны босса.
// В Console пишет итог по каждой комнате (время, сколько HP потеряно, сколько раз попали)
// и предупреждения, если враг застрял (долго стоит на месте далеко от героини) или висит в воздухе.
public class BalanceBot : MonoBehaviour
{
    [Tooltip("Бот управляет героиней (F12 — переключить в игре)")]
    public bool botEnabled;
    [Tooltip("Сам переходить в следующую комнату, когда бой закончен")]
    public bool autoRun = true;
    [Tooltip("Бессмертие на время теста (для проверки врагов). Для баланса — выключить")]
    public bool godMode;
    [Tooltip("Какой характеристике отдать кубики: по порядку от большего кубика к меньшему (0 — HP, 1 — ATK, 2 — SPD)")]
    public int[] statPriority = { 0, 1, 2 };
    [Range(0f, 1f), Tooltip("Насколько хорошо уворачивается: 1 — всегда, 0 — никогда")]
    public float dodgeSkill = 0.9f;
    [Tooltip("Время реакции на замах, секунды (живой игрок ~0.2)")]
    public float reactionTime = 0.15f;

    PlayerController pc; PlayerCombat combat; Health hp; PlayerUltimate ult;
    StatRollUI statRoll; BuffScreen buffs;

    // статистика комнаты
    EncounterRoom room; float roomStart, hpLost; int hitsTaken; float lastHp;
    readonly StringBuilder report = new StringBuilder();
    float nextUiAt, nextRoomAt, nextScanAt, nextStuckCheck;
    readonly List<Health> enemies = new List<Health>();
    readonly Dictionary<EnemyAI, Vector3> lastPos = new Dictionary<EnemyAI, Vector3>();
    readonly Dictionary<EnemyAI, int> stillTicks = new Dictionary<EnemyAI, int>();
    readonly HashSet<EnemyAI> reported = new HashSet<EnemyAI>();
    readonly Dictionary<EnemyAI, float> sawTelegraph = new Dictionary<EnemyAI, float>();
    readonly HashSet<EnemyAI> dodgedAi = new HashSet<EnemyAI>();     // от этого замаха уже уворачивались
    readonly HashSet<Object> dodged = new HashSet<Object>();         // от этой стрелы / волны уже уворачивались
    float dodgeUntil; Vector3 dodgeDir;

    void Awake()
    {
        pc = GetComponent<PlayerController>();
        combat = GetComponent<PlayerCombat>();
        hp = GetComponent<Health>();
        ult = GetComponent<PlayerUltimate>();
    }

    void Start()
    {
        statRoll = FindAnyObjectByType<StatRollUI>(FindObjectsInactive.Include);
        buffs = FindAnyObjectByType<BuffScreen>(FindObjectsInactive.Include);
        if (hp) { lastHp = hp.Current; hp.OnHealthChanged += HealthChanged; }
        EncounterRoom.OnRoomStarted += RoomStarted;
        EncounterRoom.OnRoomCleared += RoomCleared;
    }

    void OnDestroy()
    {
        if (hp) hp.OnHealthChanged -= HealthChanged;
        EncounterRoom.OnRoomStarted -= RoomStarted;
        EncounterRoom.OnRoomCleared -= RoomCleared;
        if (pc) pc.botControl = false;
    }

    public void SetEnabled(bool on)
    {
        botEnabled = on;
        if (pc) { pc.botControl = on; pc.botMove = Vector2.zero; }
        if (hp) hp.godMode = on && godMode;
        Debug.Log("[Bot] " + (on ? "включён" : "выключен"));
    }

    void HealthChanged(float k)
    {
        float now = hp.Current;
        if (now < lastHp - 0.001f) { hpLost += lastHp - now; hitsTaken++; }
        lastHp = now;
        if (botEnabled && hp.IsDead && room) Debug.LogWarning("[Bot] героиня погибла в " + Name(room) + " через " + (Time.time - roomStart).ToString("F1") + " с");
    }

    void RoomStarted(EncounterRoom r)
    {
        room = r; roomStart = Time.time; hpLost = 0f; hitsTaken = 0;
        lastHp = hp ? hp.Current : 0f;
        lastPos.Clear(); stillTicks.Clear(); reported.Clear();
    }

    void RoomCleared(EncounterRoom r)
    {
        var st = PlayerStats.I;
        string line = "[Bot] " + Name(r) + (r.isBoss ? " (босс)" : "") + ": " + (Time.time - roomStart).ToString("F1") + " с, потеряно HP "
                      + hpLost.ToString("F1") + " из " + (hp ? hp.maxHealth.ToString("F0") : "?") + ", попаданий " + hitsTaken
                      + (st ? ", ATK " + st.Attack + " SPD " + st.Speed : "")
                      + ", оружие " + (combat && combat.Weapon ? combat.Weapon.name : "-")
                      + ", баффов " + (RunState.I ? RunState.I.buffs.Count : 0);
        report.AppendLine(line);
        Debug.Log(line);
        room = null;
        nextRoomAt = Time.unscaledTime + 1.5f;
    }

    static string Name(EncounterRoom r) => r ? r.transform.parent ? r.transform.parent.name + "/" + r.name : r.name : "-";

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.f12Key.wasPressedThisFrame) SetEnabled(!botEnabled);
        if (!botEnabled || !pc) return;
        pc.botControl = true;
        if (hp && hp.IsDead) { pc.botMove = Vector2.zero; return; }

        if (HandleUi()) { pc.botMove = Vector2.zero; return; }

        if (Time.unscaledTime >= nextScanAt) { Scan(); nextScanAt = Time.unscaledTime + 0.25f; }
        if (Time.time >= nextStuckCheck) { CheckStuck(); nextStuckCheck = Time.time + 1f; }

        bool fighting = enemies.Count > 0;
        if (!fighting)
        {
            pc.botMove = Vector2.zero;
            if (autoRun && Time.unscaledTime >= nextRoomAt && (room == null || room.IsCleared)) GoToNextRoom();
            return;
        }
        Fight();
    }

    // ---------- интерфейс: диалоги, кубики, баффы ----------
    bool HandleUi()
    {
        bool dlg = DialogueUI.IsOpen;
        bool dice = statRoll && statRoll.IsOpen;
        bool buff = buffs && buffs.gameObject.activeInHierarchy && Time.timeScale == 0f;
        if (!dlg && !dice && !buff) return false;
        if (Time.unscaledTime < nextUiAt) return true;
        nextUiAt = Time.unscaledTime + 0.3f;

        if (dlg)
        {
            // есть варианты ответа — первый, иначе дальше по тексту
            var ui = DialogueUI.I;
            if (ui.choicesRoot && ui.choicesRoot.gameObject.activeInHierarchy)
                foreach (var b in ui.choicesRoot.GetComponentsInChildren<Button>())
                    if (b.gameObject.activeInHierarchy && b.interactable) { b.onClick.Invoke(); return true; }
            ui.SendMessage("Advance", SendMessageOptions.DontRequireReceiver);
            return true;
        }
        if (dice)
        {
            var v = new int[3];
            for (int i = 0; i < 3; i++)
                if (!statRoll.dieLabels[i] || !int.TryParse(statRoll.dieLabels[i].text, out v[i])) return true;   // кубики ещё крутятся
            var order = new List<int> { 0, 1, 2 };
            order.Sort((a, b) => v[b].CompareTo(v[a]));
            for (int k = 0; k < 3; k++)
            {
                int stat = statPriority != null && k < statPriority.Length ? Mathf.Clamp(statPriority[k], 0, 2) : k;
                statRoll.dieButtons[order[k]].onClick.Invoke();
                statRoll.statButtons[stat].onClick.Invoke();
            }
            statRoll.confirmButton.onClick.Invoke();
            return true;
        }
        // бафф: случайное предложение
        var offers = new List<Button>();
        foreach (var b in buffs.offerButtons) if (b && b.gameObject.activeInHierarchy && b.interactable) offers.Add(b);
        if (offers.Count > 0) offers[Random.Range(0, offers.Count)].onClick.Invoke();
        if (buffs.takeButton) buffs.takeButton.onClick.Invoke();
        return true;
    }

    // ---------- переход по комнатам ----------
    void GoToNextRoom()
    {
        EncounterRoom best = null; float bestD = float.MaxValue;
        foreach (var r in FindObjectsByType<EncounterRoom>())
        {
            if (r.Started || r.IsCleared || !r.isActiveAndEnabled) continue;
            float d = (r.transform.position - transform.position).sqrMagnitude + (r.isBoss ? 1e6f : 0f);   // босс — последним
            if (d < bestD) { best = r; bestD = d; }
        }
        if (!best)
        {
            if (report.Length > 0) { Debug.Log("[Bot] ИТОГ\n" + report); report.Clear(); }
            nextRoomAt = Time.unscaledTime + 5f;
            return;
        }
        var box = best.GetComponent<BoxCollider>();
        Vector3 c = box ? box.bounds.center : best.transform.position;
        Vector3 p = c;
        if (Physics.Raycast(c + Vector3.up * 5f, Vector3.down, out var gh, 20f, ~0, QueryTriggerInteraction.Ignore)) p = gh.point + Vector3.up * 0.1f;
        pc.Teleport(p, transform.rotation);
        nextRoomAt = Time.unscaledTime + 3f;
        Debug.Log("[Bot] иду в " + Name(best));
    }

    // ---------- бой ----------
    void Scan()
    {
        enemies.Clear();
        foreach (var h in FindObjectsByType<Health>())
            if (h != hp && !h.isPlayer && !h.IsDead && !h.godMode && h.gameObject.activeInHierarchy
                && (h.GetComponent<EnemyAI>() || h.GetComponentInParent<EncounterRoom>() || (h.TryGetComponent(out BrotherBoss bb) && bb.Fighting))
                && (h.transform.position - transform.position).sqrMagnitude < 35f * 35f)
                enemies.Add(h);
    }

    void Fight()
    {
        Health target = null; float best = float.MaxValue;
        foreach (var e in enemies)
        {
            if (!e || e.IsDead) continue;
            float d = Flat(e.transform.position - transform.position).magnitude;
            // моба мигает красным (босс джунглей сейчас его заберёт) — добить первым
            var sr = e.GetComponentInChildren<SpriteRenderer>();
            if (sr && sr.color.r > 0.8f && sr.color.g < 0.6f) d -= 8f;
            if (d < best) { best = d; target = e; }
        }
        if (!target) return;
        Vector3 to = Flat(target.transform.position - transform.position);
        float dist = to.magnitude;
        Vector3 dirTo = dist > 0.01f ? to / dist : transform.forward;

        // уворот важнее всего
        if (Time.time < dodgeUntil) { Steer(dodgeDir); return; }
        if (FindThreat(out Vector3 away))
        {
            dodgeDir = away;
            dodgeUntil = Time.time + 0.25f;
            Steer(away);
            if (pc.DashCooldownLeft <= 0f) pc.TryDash();
            return;
        }

        // смотрим на цель (удар идёт вперёд)
        if (!combat || !combat.IsAttacking)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dirTo), 20f * Time.deltaTime);

        var w = combat ? combat.Weapon : null;
        float range = w && combat ? combat.Range(w) : 2f;
        bool ranged = w && w.projectilePrefab;
        float want = ranged ? Mathf.Min(range * 0.6f, 9f) : Mathf.Max(1f, range * 0.75f);
        Vector3 move = Vector3.zero;
        if (dist > want) move = dirTo;
        else if (ranged && dist < want * 0.5f) move = -dirTo;                     // посох держит дистанцию
        else move = Vector3.Cross(Vector3.up, dirTo) * 0.4f * Mathf.Sign(Mathf.Sin(Time.time * 0.7f));   // кружим

        Steer(move);
        float facing = Vector3.Dot(transform.forward, dirTo);
        if (dist <= range + 0.3f && facing > 0.8f && !pc.IsDashing) combat.PressAttack();

        // ульта: на боссе или на толпе
        if (ult && ult.Ult && ult.CooldownLeft(ult.Ult) <= 0f && (room && room.isBoss || enemies.Count >= 3)) ult.Cast();
    }

    // Есть ли опасность прямо сейчас: замах рядом, летящая стрела, волна босса
    bool FindThreat(out Vector3 away)
    {
        away = Vector3.zero;
        Vector3 me = transform.position;
        // 1) замах врага ближнего боя
        foreach (var e in enemies)
        {
            if (!e) continue;
            var ai = e.GetComponent<EnemyAI>();
            if (!ai || ai.IsRanged || !ai.IsTelegraphing) { if (ai) sawTelegraph.Remove(ai); continue; }
            float d = Flat(ai.transform.position - me).magnitude;
            if (d > ai.MeleeReach + 1f) continue;
            if (!sawTelegraph.TryGetValue(ai, out float seen)) { sawTelegraph[ai] = Time.time; continue; }
            if (Time.time - seen < reactionTime) continue;                         // ещё не среагировали
            if (dodgedAi.Contains(ai)) continue;
            dodgedAi.Add(ai);
            if (Random.value > dodgeSkill) continue;                               // «прозевал»
            Vector3 from = Flat(me - ai.transform.position).normalized;
            away = (from + Vector3.Cross(Vector3.up, from) * (Random.value < 0.5f ? 0.7f : -0.7f)).normalized;
            return true;
        }
        // забываем замахи, которые закончились
        dodgedAi.RemoveWhere(a => !a || !a.IsTelegraphing);
        dodged.RemoveWhere(o => !o);

        // 2) стрела летит в героиню
        foreach (var p in FindObjectsByType<Projectile>())
        {
            Vector3 rel = Flat(me - p.transform.position);
            float d = rel.magnitude;
            if (d > 4.5f || dodged.Contains(p)) continue;
            Vector3 f = Flat(p.transform.forward).normalized;
            if (Vector3.Dot(f, rel.normalized) < 0.85f) continue;                  // летит мимо
            dodged.Add(p);
            if (Random.value > dodgeSkill) continue;
            away = Vector3.Cross(Vector3.up, f) * (Random.value < 0.5f ? 1f : -1f);
            return true;
        }
        // 3) волна босса (кольцо по полу): рывок сквозь неё, когда она подходит
        foreach (var t in FindObjectsByType<Transform>())
        {
            if (t.name != "Shockwave" || dodged.Contains(t)) continue;
            var r = t.GetComponentInChildren<Renderer>();
            if (!r) continue;
            float radius = r.bounds.extents.x;
            float d = Flat(me - r.bounds.center).magnitude;
            float gap = d - radius;
            if (gap > 1.3f || gap < -0.5f) continue;
            dodged.Add(t);
            if (Random.value > dodgeSkill) continue;
            away = Flat(r.bounds.center - me).normalized;                         // навстречу: проскочить кольцо в рывке
            if (away == Vector3.zero) away = transform.forward;
            return true;
        }
        return false;
    }

    // Мировое направление -> ввод относительно взгляда героини
    void Steer(Vector3 world)
    {
        world = Flat(world);
        pc.botMove = new Vector2(Vector3.Dot(world, Flat(transform.right).normalized), Vector3.Dot(world, Flat(transform.forward).normalized));
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // ---------- проверка врагов: застрял, висит в воздухе ----------
    void CheckStuck()
    {
        foreach (var e in enemies)
        {
            if (!e) continue;
            var ai = e.GetComponent<EnemyAI>();
            if (!ai || ai.stationary || reported.Contains(ai)) continue;
            Vector3 pos = ai.transform.position;
            float toPlayer = Flat(transform.position - pos).magnitude;
            if (lastPos.TryGetValue(ai, out Vector3 prev))
            {
                bool still = Flat(pos - prev).magnitude < 0.15f;
                bool shouldMove = toPlayer > ai.attackRange + 3f && toPlayer < ai.aggroRange && !ai.IsStunned && !ai.IsHitStunned;
                int n = still && shouldMove ? (stillTicks.TryGetValue(ai, out int c) ? c + 1 : 1) : 0;
                stillTicks[ai] = n;
                if (n >= 3)
                {
                    reported.Add(ai);
                    string near = "";
                    foreach (var col in Physics.OverlapSphere(pos + Vector3.up * 0.8f, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                        if (col.transform.root != ai.transform.root && !col.CompareTag("Player")) near += col.name + " ";
                    Debug.LogWarning("[Bot] ЗАСТРЯЛ " + ai.name + " в " + Name(room) + " на " + pos + ", до героини " + toPlayer.ToString("F1") + " м. Рядом: " + near);
                }
            }
            lastPos[ai] = pos;
            // висит в воздухе / провалился
            if (!reported.Contains(ai) && Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out var gh, 6f, ~(1 << ai.gameObject.layer), QueryTriggerInteraction.Ignore))
            {
                var col = ai.GetComponent<Collider>();
                float feet = col ? col.bounds.min.y : pos.y;
                if (Mathf.Abs(feet - gh.point.y) > 0.7f)
                {
                    reported.Add(ai);
                    Debug.LogWarning("[Bot] " + ai.name + " не на земле: ноги " + feet.ToString("F2") + ", земля " + gh.point.y.ToString("F2") + " (" + gh.collider.name + ")");
                }
            }
        }
    }
}
