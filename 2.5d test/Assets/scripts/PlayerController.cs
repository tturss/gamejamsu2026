using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Движение от третьего лица: мышь поворачивает героя (камера всегда сзади),
// WASD — движение относительно взгляда, Space/Shift — рывок.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float speed = 10f, gravity = -20f;   // скорость м/с; в бою её задаёт кубик SPD (PlayerStats)
    public SpriteRenderer sprite;
    public Animator anim;                 // Animator на дочернем объекте Sprite
    public string moveParam = "Speed";    // параметр бега в Animator (float или bool)

    [Header("Поворот мышью")]
    public float mouseSensitivity = 0.15f;    // градусов на пиксель движения мыши
    public float stickTurnSpeed = 180f;       // градусов в секунду для правого стика геймпада
    public bool lockCursor = true;            // курсор прячется, пока идёт бой (Esc — показать)

    [Header("Рывок (Space или Shift)")]
    public float dashDistance = 5f;
    public float dashTime = 0.15f;        // сколько длится рывок
    public float dashCooldown = 0.8f;
    public bool dashInvulnerable = true;  // неуязвимость во время рывка
    public string dashAnimState = "";     // имя состояния Animator для рывка, пусто = без анимации

    [Header("Анимации движения (имена состояний в Animator)")]
    public string idleState = "idle";
    public string runState = "run";
    [Tooltip("При какой скорости (м/с) анимация бега играет в обычном темпе. Быстрее — ноги двигаются быстрее")]
    public float runAnimReferenceSpeed = 7f;
    [Tooltip("Пределы темпа анимации бега: x — самый медленный, y — самый быстрый")]
    public Vector2 runAnimSpeedLimits = new Vector2(0.5f, 2f);
    [Tooltip("Параметр Animator, который задаёт темп бега (Multiplier у состояния run)")]
    public string runSpeedParam = "RunSpeed";
    [Tooltip("Нажатие Space раньше времени запоминается на столько секунд")]
    public float dashBuffer = 0.15f;
    [Range(1f, 4f), Tooltip("Плавность: 1 = ровная скорость, 2–3 = резкий старт и мягкое торможение")]
    public float dashEase = 2.5f;

    public bool IsDashing => Time.time < dashEndAt;
    public float DashEndedAt => dashEndAt;          // когда закончился (или закончится) последний рывок
    public float DashCooldownLeft => Mathf.Max(0f, nextDashAt - Time.time);
    public Vector3 Facing => transform.forward;   // куда смотрит герой (и куда бьёт)
    public bool HasMoveInput => lastInput.sqrMagnitude > 0.01f;   // игрок жмёт WASD
    public event Action OnDash;
    // Управление ботом-тестером (BalanceBot): вместо WASD берётся Bot Move (x — вправо, y — вперёд)
    [NonSerialized] public bool botControl;
    [NonSerialized] public Vector2 botMove;

    CharacterController cc;
    InputAction move;
    Health hp;
    float vy, dashEndAt, dashStartAt, nextDashAt, pushEndAt, dashQueuedUntil = -10f;
    Vector3 dashDir, pushVel;
    Vector2 lastInput;
    bool paramIsBool, paramFound, cursorReleased, runSpeedParamFound;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        hp = GetComponent<Health>();
        fallbackPoint = transform.position;   // пока не было телепорта — страхуемся местом старта
        fallbackRot = transform.rotation;
        move = new InputAction("Move");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddBinding("<Gamepad>/leftStick");

        // определяем тип параметра бега сами
        if (anim)
            foreach (var p in anim.parameters)
            {
                if (p.name == moveParam) { paramFound = true; paramIsBool = p.type == AnimatorControllerParameterType.Bool; }
                if (p.name == runSpeedParam && p.type == AnimatorControllerParameterType.Float) runSpeedParamFound = true;
            }
    }
    void OnEnable() => move.Enable();
    void OnDisable() { move.Disable(); Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

    public void SetMove(float amount)
    {
        if (!anim || !paramFound) return;
        if (paramIsBool) anim.SetBool(moveParam, amount > 0.1f);
        else anim.SetFloat(moveParam, amount);
    }

    // Открыт ли сейчас какой-то экран (кубы, улучшения, победа/поражение)
    bool UiOpen => Time.timeScale == 0f || (PlayerCombat.I && PlayerCombat.I.Locked)
                   || (hp && hp.IsDead) || (RunManager.I && RunManager.I.IsOver);

    // Снова спрятать курсор (например, после закрытия меню паузы)
    public void RelockCursor() => cursorReleased = false;

    void UpdateCursor()
    {
        var kb = Keyboard.current; var mouse = Mouse.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) cursorReleased = true;
        if (cursorReleased && mouse != null && mouse.leftButton.wasPressedThisFrame && !UiOpen) cursorReleased = false;
        bool locked = lockCursor && !UiOpen && !cursorReleased;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void Update()
    {
        UpdateCursor();
        bool dead = hp && hp.IsDead;
        bool frozen = UiOpen;

        // поворот героя: мышь (когда курсор захвачен) или правый стик
        if (!frozen)
        {
            float yaw = 0f;
            if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
                yaw += Mouse.current.delta.ReadValue().x * mouseSensitivity;
            if (Gamepad.current != null)
                yaw += Gamepad.current.rightStick.ReadValue().x * stickTurnSpeed * Time.unscaledDeltaTime;
            if (Mathf.Abs(yaw) > 0f) transform.Rotate(0f, yaw, 0f, Space.World);
        }

        Vector2 i = dead || frozen ? Vector2.zero : botControl ? Vector2.ClampMagnitude(botMove, 1f) : move.ReadValue<Vector2>();
        lastInput = i;
        var combat = PlayerCombat.I;
        bool attacking = combat && combat.IsAttacking;
        Vector3 f = transform.forward; f.y = 0; f.Normalize();
        Vector3 r = transform.right;   r.y = 0; r.Normalize();
        Vector3 dir = Vector3.ClampMagnitude(f * i.y + r * i.x, 1f);

        // рывок: в сторону движения, без движения — вперёд
        var kb = Keyboard.current;
        if (!dead && !frozen && kb != null && (kb.spaceKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame))
            dashQueuedUntil = Time.time + dashBuffer;   // запомним нажатие
        if (!dead && !frozen && Time.time <= dashQueuedUntil && !IsDashing
            && Time.time >= nextDashAt && !(attacking && combat && !combat.dashCancelsAttack))   // если удар нельзя прервать — ждём конца удара
        {
            dashQueuedUntil = -10f;
            dashDir = dir.sqrMagnitude > 0.01f ? dir.normalized : f;
            dashStartAt = Time.time;
            dashEndAt = Time.time + dashTime;
            if (sprite && Mathf.Abs(i.x) > 0.1f) sprite.flipX = i.x < 0;
            nextDashAt = Time.time + dashCooldown;
            if (dashInvulnerable && hp) hp.MakeInvulnerable(dashTime);
            if (combat && combat.dashCancelsAttack) combat.CancelAttack();   // рывок прерывает удар
            attacking = false;
            if (anim && !string.IsNullOrEmpty(dashAnimState)) anim.CrossFadeInFixedTime(dashAnimState, 0f);
            OnDash?.Invoke();
        }

        vy = cc.isGrounded ? -1f : vy + gravity * Time.deltaTime;
        // во время удара почти стоим (MoveMultiplier), шаг удара даёт Push
        float moveMul = combat ? combat.MoveMultiplier : 1f;
        Vector3 horizontal = IsDashing ? dashDir * DashSpeedNow() : dir * speed * moveMul;
        if (Time.time < pushEndAt) horizontal += pushVel;
        cc.Move((horizontal + Vector3.up * vy) * Time.deltaTime);

        // в Animator — реальный ввод (раньше 0.1 во время удара не подходил ни под «бег», ни под «стойку»)
        SetMove(dir.magnitude);
        // темп анимации бега зависит от реальной скорости (кубик SPD, улучшения)
        if (anim && runSpeedParamFound && !IsDashing)
        {
            float actual = new Vector3(horizontal.x, 0f, horizontal.z).magnitude;
            float k = actual / Mathf.Max(0.1f, runAnimReferenceSpeed);
            anim.SetFloat(runSpeedParam, Mathf.Clamp(k, runAnimSpeedLimits.x, runAnimSpeedLimits.y));
        }
        UpdateLocomotionAnim(attacking, dir.magnitude);
        // страховка: провалился под пол — на 20 м ниже точки появления (уровни стоят на разной высоте, лобби — около -199)
        if (transform.position.y < fallbackPoint.y - 20f) Teleport(fallbackPoint, fallbackRot);

        if (sprite && !attacking && Mathf.Abs(i.x) > 0.1f) sprite.flipX = i.x < 0;   // во время удара не разворачиваем спрайт
    }

    // Вне удара и рывка герой всегда в idle или run — код сам переключает анимацию,
    // поэтому спрайт не «залипает» на последнем кадре удара или рывка
    void UpdateLocomotionAnim(bool attacking, float moveAmount)
    {
        if (!anim || attacking || IsDashing || anim.IsInTransition(0)) return;
        if (hp && hp.IsDead) return;
        var st = anim.GetCurrentAnimatorStateInfo(0);
        if (st.IsName("hit") && st.normalizedTime < 1f) return;     // даём доиграть реакцию на урон
        // анимация рывка доигрывается до конца, даже если само движение рывка уже закончилось
        if (!string.IsNullOrEmpty(dashAnimState) && st.IsName(dashAnimState) && st.normalizedTime < 1f) return;
        string want = moveAmount > 0.1f ? runState : idleState;
        if (!st.IsName(want)) anim.CrossFadeInFixedTime(want, 0f);
    }

    // Рывок по команде (кнопка, тест). Работает так же, как Space
    public void TryDash() => dashQueuedUntil = Time.time + dashBuffer;

    // Оборвать рывок раньше времени (удар в рывке)
    public void EndDash() => dashEndAt = Mathf.Min(dashEndAt, Time.time);
    public Vector3 DashDirection => dashDir;

    // Скорость рывка сейчас: быстрый старт и мягкое торможение (ease-out), в сумме ровно dashDistance
    float DashSpeedNow()
    {
        float u = Mathf.Clamp01((Time.time - dashStartAt) / dashTime);
        return dashEase * Mathf.Pow(1f - u, dashEase - 1f) * dashDistance / dashTime;
    }

    // Короткий толчок (шаг вперёд при ударе): offset метров за duration секунд
    public void Push(Vector3 offset, float duration)
    {
        offset.y = 0;
        pushVel = offset / Mathf.Max(0.01f, duration);
        pushEndAt = Time.time + duration;
    }

    // Телепорт: CharacterController нужно выключить, иначе Unity откатит позицию.
    // Герой разворачивается лицом на +Z (вглубь коридора / к дверям лобби).
    // rot — куда смотреть после телепорта (без него — на +Z)
    Vector3 fallbackPoint = new Vector3(0, 1, -6);
    Quaternion fallbackRot = Quaternion.identity;

    public void Teleport(Vector3 pos) => Teleport(pos, Quaternion.identity);

    public void Teleport(Vector3 pos, Quaternion rot)
    {
        fallbackPoint = pos;
        fallbackRot = rot;
        cc.enabled = false;
        transform.position = pos;
        transform.rotation = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
        cc.enabled = true;
        vy = 0;
        dashEndAt = 0;
        pushEndAt = 0;
        if (PlayerCombat.I) PlayerCombat.I.CancelAttack();
    }
}
