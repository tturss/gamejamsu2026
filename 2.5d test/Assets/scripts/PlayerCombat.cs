using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Бой героя: ЛКМ — удар текущим оружием, удары складываются в комбо (WeaponSO.combo).
// Клик во время удара запоминается (буфер) и следующий удар начинается ровно в окне комбо.
// Оружие одно на весь забег — выбирается в меню классов (Class Weapons). 1/2/3 — ульты, Q — применить ульту (PlayerUltimate).
[RequireComponent(typeof(Health))]
public class PlayerCombat : MonoBehaviour
{
    public static PlayerCombat I;
    const string SaveKey = "owned_weapons";

    public List<WeaponSO> weapons = new List<WeaponSO>();   // [0] — кулаки
    [Tooltip("Все оружия игры: по этому списку восстанавливается сохранение")]
    public WeaponSO[] allWeapons;
    [Tooltip("Оружие каждого класса из первого меню (ClassSelect): 0 — меч, 1 — перчатки, 2 — посох. Весь забег — только оно")]
    public WeaponSO[] classWeapons;
    public LayerMask enemyMask;
    public Animator anim;                                    // Animator на дочернем объекте Sprite

    [Header("Ощущение удара")]
    [Tooltip("Сколько секунд после начала окна комбо ещё помнить клик, нажатый во время удара")]
    public float inputBuffer = 0.35f;
    [Tooltip("Короткая заморозка при попадании, реальные секунды (0 = выкл.)")]
    public float hitStop = 0.03f;
    [Tooltip("Рывок прерывает удар (выключи, если удар всегда должен доигрываться)")]
    public bool dashCancelsAttack = true;
    [Tooltip("Насколько отталкивает врага при попадании, метры")]
    public float knockback = 0.8f;

    public int Current { get; private set; }
    public WeaponSO Weapon => weapons.Count > 0 ? weapons[Current] : null;
    public bool Locked { get; set; }                         // true, пока игрок расставляет кубы

    // Состояние удара — читают PlayerController, PlayerHitReaction и отладка
    public bool IsAttacking { get; private set; }
    public ComboStep CurrentStep => !IsAttacking || !Weapon ? null
        : dashAttacking ? Weapon.dashAttack
        : stepIndex >= 0 && stepIndex < Weapon.combo.Length ? Weapon.combo[stepIndex] : null;
    public bool IsDashAttacking => IsAttacking && dashAttacking;
    public bool InRecovery => IsAttacking && CurrentStep != null && ClipTime >= CurrentStep.chainTime;   // удар уже прошёл
    public float MoveMultiplier => IsAttacking && CurrentStep != null ? CurrentStep.moveWhileAttacking : 1f;   // весь удар почти стоим

    public event Action OnWeaponChanged;
    public event Action<WeaponSO> OnAttack;                  // начало удара (отладка хитбоксов, звук замаха)
    public event Action<WeaponSO> OnStrike;                  // момент удара (hitTime): урон, звук попадания
    public float LastAttackTime { get; private set; } = -10f;
    public float LastHitTime { get; private set; } = -10f;

    int stepIndex, lastStepIndex = -1;
    float stepStartedAt, stepStartClip, lastStepEndedAt = -10f, bufferedUntil = -10f;
    bool hitDone, dashAttacking, lastWasDashAttack;
    [Tooltip("Удар в рывке срабатывает и сразу после рывка, в течение этого времени")]
    public float dashAttackWindow = 0.12f;
    Health hp; PlayerStats stats; PlayerController pc;

    // Время внутри клипа текущего удара (как на шкале окна Animation).
    // Берём его прямо из Animator, чтобы удар и переход к следующему совпадали с кадрами точно.
    float ClipTime
    {
        get
        {
            var step = CurrentStep;
            if (step == null) return 0f;
            if (anim && !anim.IsInTransition(0))
            {
                var info = anim.GetCurrentAnimatorStateInfo(0);
                if (info.IsName(step.state) && Time.time > stepStartedAt) {
                    // секунды клипа (не реальные): берём длину самого клипа, она не зависит от скорости
                    var clips = anim.GetCurrentAnimatorClipInfo(0);
                    float len = clips.Length > 0 && clips[0].clip ? clips[0].clip.length : info.length;
                    return info.normalizedTime * len;
                }
            }
            return stepStartClip + (Time.time - stepStartedAt) * AttackSpeed;   // пока Animator ещё не переключился
        }
    }

    void Awake()
    {
        I = this;
        hp = GetComponent<Health>();
        stats = GetComponent<PlayerStats>();
        pc = GetComponent<PlayerController>();
        // одно оружие на весь забег — то, что выбрали в меню классов
        int cls = ClassSelectMenu.SelectedClass;
        if (classWeapons != null && cls >= 0 && cls < classWeapons.Length && classWeapons[cls])
        {
            weapons.Clear();
            weapons.Add(classWeapons[cls]);
            Current = 0;
        }
        else LoadOwned();
    }

    void LoadOwned()
    {
        if (allWeapons == null) return;
        var saved = PlayerPrefs.GetString(SaveKey, "");
        foreach (var n in saved.Split('|'))
            foreach (var w in allWeapons)
                if (w && w.name == n && !weapons.Contains(w)) weapons.Add(w);
    }

    void SaveOwned()
    {
        var names = new List<string>();
        foreach (var w in weapons) if (w) names.Add(w.name);
        PlayerPrefs.SetString(SaveKey, string.Join("|", names));
        PlayerPrefs.Save();
    }

    // Отладка: забыть сохранённое оружие (F9)
    public static void ClearSaved()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }

    public void AddWeapon(WeaponSO w)
    {
        if (w == null) return;
        if (!weapons.Contains(w)) weapons.Add(w);
        Select(weapons.IndexOf(w));
        SaveOwned();
    }

    public void Select(int i)
    {
        if (weapons.Count == 0) return;
        int next = ((i % weapons.Count) + weapons.Count) % weapons.Count;
        if (next == Current) { OnWeaponChanged?.Invoke(); return; }   // то же оружие — удар не сбиваем
        Current = next;
        CancelAttack();
        lastStepIndex = -1;
        OnWeaponChanged?.Invoke();
    }

    // Прервать удар (рывок, смена оружия, смерть)
    public void CancelAttack()
    {
        IsAttacking = false;
        dashAttacking = false;
        bufferedUntil = -10f;
        if (anim) anim.speed = 1f;
    }

    void Update()
    {
        if (hp && hp.IsDead) { CancelAttack(); return; }
        if (Time.timeScale == 0f || Locked) return;

        var mouse = Mouse.current;
        if (mouse != null)
        {
            // у быстрого оружия (Hold To Repeat) можно просто держать ЛКМ — удары идут сами
            // во время рывка зажатая ЛКМ ждёт его конца, чтобы рывок успел пролететь (новый клик бьёт сразу)
            bool hold = Weapon && Weapon.holdToRepeat && mouse.leftButton.isPressed && !(pc && pc.IsDashing);
            if (mouse.leftButton.wasPressedThisFrame || hold) PressAttack();
        }
        TickAttack();
        // скорость удара оружия: ускоряем Animator только пока идёт удар
        if (anim) anim.speed = IsAttacking ? AttackSpeed : 1f;
    }

    float AttackSpeed => Weapon ? Mathf.Max(0.1f, Weapon.attackSpeed * (PlayerBuffs.I ? PlayerBuffs.I.AttackSpeedMul : 1f)) : 1f;

    // Дальность оружия с учётом баффов (Орлиный глаз, Синица в руках)
    public float Range(WeaponSO w) => w.range * (PlayerBuffs.I ? PlayerBuffs.I.RangeMul : 1f);

    // Нажали ЛКМ (публичный — можно вызвать с кнопки или из теста)
    public void PressAttack()
    {
        var w = Weapon;
        if (w == null || w.combo == null || w.combo.Length == 0) return;
        // удар в рывке: во время рывка или сразу после него
        if (!IsAttacking && pc && w.dashAttack != null && !string.IsNullOrEmpty(w.dashAttack.state)
            && (pc.IsDashing || Time.time - pc.DashEndedAt <= dashAttackWindow))
        {
            pc.EndDash();
            StartDashAttack();
            return;
        }
        if (IsAttacking)
        {
            // запомним клик: он сработает в окне комбо, даже если нажат в самом начале удара
            var cur = CurrentStep;
            float chainAt = stepStartedAt + (cur.chainTime - stepStartClip) / AttackSpeed;
            bufferedUntil = Mathf.Max(Time.time, chainAt) + inputBuffer;
            return;
        }
        // продолжаем комбо, если с конца прошлого удара прошло мало времени
        bool cont = (lastStepIndex >= 0 || lastWasDashAttack) && Time.time - lastStepEndedAt <= w.comboResetTime;
        int next = cont ? NextIndex(lastStepIndex) : 0;
        StartStep(next, cont);
    }

    void StartDashAttack()
    {
        // после удара в рывке комбо продолжается с Loop From Step (у меча — с первого удара,
        // у быстрого оружия — сразу с серии, без замаха)
        stepIndex = Mathf.Clamp(Weapon.loopFromStep, 0, Weapon.combo.Length - 1) - 1;
        dashAttacking = true;
        BeginStep(Weapon.dashAttack, false);
    }

    void StartStep(int index, bool chained)
    {
        stepIndex = index;
        dashAttacking = false;
        BeginStep(Weapon.combo[index], chained);
    }

    void BeginStep(ComboStep step, bool chained)
    {
        var w = Weapon;
        IsAttacking = true;
        hitDone = false;
        bufferedUntil = -10f;
        stepStartedAt = Time.time;
        // продолжение комбо может начинаться с середины клипа (без медленной стойки в начале)
        stepStartClip = chained && step.chainedStartTime >= 0f ? step.chainedStartTime : step.startTime;
        LastAttackTime = Time.time;
        // анимация с нужного момента клипа, без плавного перехода (у спрайтов он не нужен)
        if (anim) { anim.speed = AttackSpeed; anim.CrossFadeInFixedTime(step.state, 0f, 0, stepStartClip); }
        OnAttack?.Invoke(w);
    }

    void TickAttack()
    {
        var step = CurrentStep;
        if (step == null) return;
        float t = ClipTime;

        if (!hitDone && t >= step.hitTime)
        {
            hitDone = true;
            OnStrike?.Invoke(Weapon);
            DoHit(Weapon, step);
        }

        // был второй клик — в точке перехода (chainTime) сразу следующий удар цепочки;
        // без клика удар доигрывается до конца (endTime)
        // (+ deltaTime: переключаемся в последнем кадре игры перед chainTime, чтобы следующий кадр клипа не мелькнул)
        if (t + Time.deltaTime >= step.chainTime && Time.time <= bufferedUntil) { StartStep(NextIndex(stepIndex), true); return; }

        if (t >= step.endTime) EndStep();
    }

    void EndStep()
    {
        lastWasDashAttack = dashAttacking;
        dashAttacking = false;
        IsAttacking = false;
        lastStepIndex = stepIndex;
        lastStepEndedAt = Time.time;
    }

    // Следующий удар комбо; после последнего — с loopFromStep
    int NextIndex(int i)
    {
        var w = Weapon;
        return i + 1 < w.combo.Length ? i + 1 : Mathf.Clamp(w.loopFromStep, 0, w.combo.Length - 1);
    }

    void DoHit(WeaponSO w, ComboStep step)
    {
        LastHitTime = Time.time;
        if (w.projectilePrefab) { Shoot(w, step); return; }
        if (pc && step.lunge > 0f) pc.Push(transform.forward * step.lunge, 0.08f);   // шаг вперёд вместе с ударом

        float bonus = RunState.I ? RunState.I.weaponBonus : 0f;
        float atk = stats ? stats.Attack : 10f;
        float dmg = (atk * w.damageScale + bonus) * step.damageMultiplier;
        var buffs = PlayerBuffs.I;
        if (buffs) dmg *= buffs.OutgoingMul(dashAttacking);
        var hitSet = new HashSet<Health>();
        foreach (var c in Physics.OverlapSphere(transform.position, Range(w), enemyMask))
        {
            if (!InArc(c, w)) continue;
            var h = c.GetComponentInParent<Health>();
            if (!h || h.IsDead || !hitSet.Add(h)) continue;
            h.TakeDamage(buffs ? dmg * buffs.TargetMul(h) : dmg);
            var ai = h.GetComponent<EnemyAI>();
            if (ai)
            {
                ai.OnHit(transform.position, knockback);
                if (step.stunTime > 0f) ai.Stun(step.stunTime);   // тяжёлый удар оглушает
            }
        }
        if (hitSet.Count > 0 && buffs) buffs.RegisterHit();
        if (hitSet.Count > 0 && HitStopTime(w) > 0f) StartCoroutine(HitStop(HitStopTime(w)));
    }

    // Выстрел посоха: снаряд летит вперёд или в ближайшего врага в секторе прицела
    void Shoot(WeaponSO w, ComboStep step)
    {
        float bonus = RunState.I ? RunState.I.weaponBonus : 0f;
        float atk = stats ? stats.Attack : 10f;
        float dmg = (atk * w.damageScale + bonus) * step.damageMultiplier;
        var buffs = PlayerBuffs.I;
        if (buffs) dmg *= buffs.OutgoingMul(dashAttacking);
        Vector3 origin = transform.TransformPoint(w.muzzleOffset);
        Vector3 fwd = transform.forward; fwd.y = 0; fwd.Normalize();
        Vector3 dir = fwd;
        if (w.autoAim)
        {
            var target = FindTarget(out Collider col);
            if (target) dir = (col.bounds.center - origin).normalized;
        }
        // Попка-дурак: несколько снарядов веером; Орлиный глаз: летят дальше; Двух воробьёв: рикошет
        int shots = 1 + (buffs ? buffs.ExtraShots : 0);
        float spread = buffs ? buffs.extraShotSpread : 0f;
        float life = w.projectileLife * (buffs ? buffs.RangeMul : 1f);
        for (int i = 0; i < shots; i++)
        {
            Vector3 d = Quaternion.AngleAxis((i - (shots - 1) * 0.5f) * spread, Vector3.up) * dir;
            var go = Instantiate(w.projectilePrefab, origin, Quaternion.LookRotation(d));
            if (go.TryGetComponent(out PlayerProjectile p))
            {
                p.Launch(d, dmg, step.stunTime, knockback * 0.5f, w.projectileSpeed, life, enemyMask);
                if (buffs) { p.bounces = buffs.Ricochets; p.bounceRadius = buffs.ricochetRadius; }
            }
        }
        if (pc && step.lunge > 0f) pc.Push(-fwd * step.lunge * 0.5f, 0.08f);   // лёгкая отдача назад
    }

    // своя пауза при попадании у оружия (Hit Stop >= 0) или общая
    float HitStopTime(WeaponSO w) => w && w.hitStop >= 0f ? w.hitStop : hitStop;

    IEnumerator HitStop(float time)
    {
        if (Time.timeScale != 1f) yield break;      // не мешаем замедлению кубов и паузе
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(time);
        if (Mathf.Approximately(Time.timeScale, 0.05f)) Time.timeScale = 1f;
    }

    // Враг, по которому сейчас попадёт оружие (в зоне удара или в прицеле посоха).
    // Его подсвечивает прицел (CrosshairUI). Выбираем ближе к центру взгляда и к герою.
    public Health FindTarget() => FindTarget(out _);

    public Health FindTarget(out Collider targetCollider)
    {
        targetCollider = null;
        var w = Weapon;
        if (!w) return null;
        Vector3 fwd = transform.forward; fwd.y = 0; fwd.Normalize();
        Health best = null; float bestScore = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(transform.position, Range(w), enemyMask))
        {
            if (!InArc(c, w)) continue;
            var h = c.GetComponentInParent<Health>();
            if (!h || h.IsDead) continue;
            Vector3 to = c.bounds.center - transform.position;
            float score = Vector3.Angle(fwd, new Vector3(to.x, 0, to.z)) + to.magnitude;
            if (score < bestScore) { bestScore = score; best = h; targetCollider = c; }
        }
        return best;
    }

    // Попадает ли коллайдер в сектор удара перед героем
    public bool InArc(Collider c, WeaponSO w)
    {
        if (w.arc >= 359f) return true;
        Vector3 to = c.ClosestPoint(transform.position) - transform.position; to.y = 0;
        if (to.sqrMagnitude < 0.0001f) return true;           // враг вплотную — попадаем
        Vector3 fwd = transform.forward; fwd.y = 0;
        return Vector3.Angle(fwd, to) <= w.arc * 0.5f;
    }
}
