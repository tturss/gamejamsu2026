using System;
using UnityEngine;
using UnityEngine.UI;

// Кубики d20 в окне броска: модель кубика снимает отдельная камера в текстуру,
// а текстура показывается в RawImage на каждой кнопке кубика.
// StatRollUI говорит, когда кубик крутится (Spin), а когда пора остановиться (Land).
// Когда кубик полностью лёг гранью к экрану, срабатывает событие Landed — тогда показывается число.
public class DiceSpinView : MonoBehaviour
{
    [Tooltip("Модель кубика (d20.fbx)")]
    public GameObject dicePrefab;
    [Tooltip("Материал кубика. Пусто — останется материал из самой модели")]
    public Material diceMaterial;
    [Tooltip("Картинки на кнопках кубиков, по одной на кубик")]
    public RawImage[] screens = new RawImage[3];

    [Header("Вращение")]
    [Tooltip("Скорость кувыркания в воздухе, градусов в секунду")]
    public float spinSpeed = 720f;
    [Tooltip("Сколько секунд кубик падает, отскакивает и затихает")]
    public float settleTime = 0.7f;
    [Tooltip("Высота, с которой кубик падает при остановке (в долях кадра)")]
    public float hopHeight = 0.25f;
    [Tooltip("Насколько кубик сплющивается при первом ударе (0 — не сплющивается)")]
    public float squash = 0.05f;
    [Tooltip("Насколько кубик покачивается на грани, когда лёг, градусы")]
    public float rockAngle = 7f;

    [Header("Цвет")]
    [Tooltip("Цвет кубика, когда его выбрали кликом")]
    public Color selectedDiceColor = new Color(0.7f, 0.48f, 0.02f);

    [Header("Кадр")]
    [Tooltip("Размер кубика в кадре (1 = почти во весь квадрат)")]
    public float diceSize = 0.8f;
    [Tooltip("Разрешение картинки одного кубика в пикселях")]
    public int textureSize = 256;
    [Tooltip("Где в мире стоят кубики и их камера (далеко от уровня, чтобы игровая камера их не видела)")]
    public Vector3 rigPosition = new Vector3(0f, -500f, 0f);

    // кубик i лёг гранью к экрану — можно показывать число
    public event Action<int> Landed;

    const float Spacing = 3f;   // расстояние между кубиками перед камерой

    enum State { Idle, Spinning, Settling, Resting }

    Transform[] dice;           // держатель кубика: его вращаем, двигаем и сплющиваем
    Vector3[] basePos;
    Vector3[] axes;
    float[] speed;
    State[] state;
    Quaternion[] settleFrom, settleTo;
    float[] settleT, impactT, rockT, remain;
    Vector3[] faceNormals;      // нормали граней в локальных координатах кубика
    Renderer[][] renderers;     // рендереры каждого кубика (для подсветки выбранного)
    MaterialPropertyBlock block;
    Camera cam;
    RenderTexture rt;
    GameObject rig;

    void Awake() { Build(); }

    void OnEnable() { if (cam) cam.enabled = true; }
    void OnDisable() { if (cam) cam.enabled = false; }

    void OnDestroy()
    {
        if (rig) Destroy(rig);
        if (rt) { rt.Release(); Destroy(rt); }
    }

    void Build()
    {
        if (rig || !dicePrefab) return;
        int n = screens.Length;
        rig = new GameObject("DiceRig");
        rig.transform.position = rigPosition;

        // камера смотрит вдоль +Z на ряд кубиков, фон прозрачный
        var camGo = new GameObject("DiceCamera");
        camGo.transform.SetParent(rig.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
        cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = Spacing * 0.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 20f;
        rt = new RenderTexture(textureSize * n, textureSize, 16, RenderTextureFormat.ARGB32) { name = "DiceRT" };
        cam.targetTexture = rt;

        dice = new Transform[n];
        basePos = new Vector3[n];
        axes = new Vector3[n];
        speed = new float[n];
        state = new State[n];
        settleFrom = new Quaternion[n];
        settleTo = new Quaternion[n];
        settleT = new float[n];
        impactT = new float[n];
        rockT = new float[n];
        remain = new float[n];
        renderers = new Renderer[n][];
        block = new MaterialPropertyBlock();
        for (int i = 0; i < n; i++)
        {
            var holder = new GameObject("Die" + (i + 1)).transform;
            holder.SetParent(rig.transform, false);
            holder.localPosition = new Vector3((i - (n - 1) * 0.5f) * Spacing, 0f, 0f);
            var model = Instantiate(dicePrefab, holder);
            model.transform.localPosition = Vector3.zero;
            if (diceMaterial)
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = diceMaterial;
            // подгоняем размер модели под квадрат кадра
            var b = Bounds(model);
            float s = diceSize * Spacing / Mathf.Max(0.0001f, Mathf.Max(b.size.x, b.size.y, b.size.z));
            model.transform.localScale *= s;
            model.transform.position += holder.position - Bounds(model).center;

            // свой свет перед каждым кубиком, чтобы все три были освещены одинаково
            var lightGo = new GameObject("DiceLight");
            lightGo.transform.SetParent(holder.parent, false);
            lightGo.transform.localPosition = holder.localPosition + new Vector3(-1.2f, 1.8f, -4f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 8f;
            light.intensity = 12f;

            renderers[i] = model.GetComponentsInChildren<Renderer>();
            dice[i] = holder;
            basePos[i] = holder.localPosition;
            axes[i] = UnityEngine.Random.onUnitSphere;
            speed[i] = spinSpeed;
            rockT[i] = 1f;
            impactT[i] = 1f;

            if (screens[i])
            {
                screens[i].texture = rt;
                screens[i].uvRect = new Rect((float)i / n, 0f, 1f / n, 1f);
            }
        }
        faceNormals = CollectNormals(dice[0]);
        cam.enabled = isActiveAndEnabled;
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // нормали граней модели в системе координат holder
    static Vector3[] CollectNormals(Transform holder)
    {
        var mf = holder.GetComponentInChildren<MeshFilter>();
        if (!mf || !mf.sharedMesh) return new[] { Vector3.back };
        var mesh = mf.sharedMesh;
        if (!mesh.isReadable)
        {
            // без галочки Read/Write грани не прочитать — кубик будет ложиться одной гранью
            Debug.LogWarning("DiceSpinView: включи Read/Write в настройках импорта модели кубика (" + mesh.name + ")");
            return new[] { Vector3.back };
        }
        var v = mesh.vertices;
        var t = mesh.triangles;
        var list = new System.Collections.Generic.List<Vector3>();
        for (int k = 0; k < t.Length; k += 3)
        {
            Vector3 a = mf.transform.TransformPoint(v[t[k]]), b = mf.transform.TransformPoint(v[t[k + 1]]), c = mf.transform.TransformPoint(v[t[k + 2]]);
            Vector3 nrm = Vector3.Cross(b - a, c - a).normalized;
            Vector3 center = (a + b + c) / 3f - holder.position;
            if (Vector3.Dot(nrm, center) < 0f) nrm = -nrm;   // наружу
            list.Add(holder.InverseTransformDirection(nrm));
        }
        return list.Count > 0 ? list.ToArray() : new[] { Vector3.back };
    }

    // начать кувыркаться: как брошенный кубик — вокруг почти постоянной оси
    public void Spin(int i)
    {
        if (dice == null || i < 0 || i >= dice.Length) return;
        if (state[i] == State.Spinning) return;
        // ось в основном горизонтальная: кубик катится «от нас» или «к нам», чуть вбок
        float a = UnityEngine.Random.Range(-35f, 35f) * Mathf.Deg2Rad;
        axes[i] = new Vector3(Mathf.Cos(a), UnityEngine.Random.Range(-0.25f, 0.25f), Mathf.Sin(a)).normalized;
        if (UnityEngine.Random.value < 0.5f) axes[i] = -axes[i];
        speed[i] = spinSpeed * UnityEngine.Random.Range(0.8f, 1.2f);
        state[i] = State.Spinning;
        impactT[i] = 1f;
    }

    // упасть, пару раз отскочить и лечь случайной гранью к экрану; по окончании — событие Landed(i)
    public void Land(int i)
    {
        if (dice == null || i < 0 || i >= dice.Length) return;
        Vector3 nrm = RandomFace();
        Quaternion face = Quaternion.FromToRotation(nrm, Vector3.back);           // грань к камере
        Quaternion twist = Quaternion.AngleAxis(UnityEngine.Random.Range(-20f, 20f), Vector3.back);
        settleTo[i] = twist * face;
        // сколько ещё докрутится по инерции: зависит от скорости вращения
        remain[i] = speed[i] * settleTime * 0.35f;
        settleFrom[i] = Quaternion.AngleAxis(-remain[i], axes[i]) * dice[i].localRotation;
        settleT[i] = 0f;
        state[i] = State.Settling;
    }

    // сразу положить кубик гранью к экрану, без анимации (запасной случай)
    public void Snap(int i)
    {
        if (dice == null || i < 0 || i >= dice.Length) return;
        if (state[i] != State.Settling && state[i] != State.Resting)
        {
            Vector3 nrm = RandomFace();
            settleTo[i] = Quaternion.FromToRotation(nrm, Vector3.back);
        }
        dice[i].localRotation = settleTo[i];
        dice[i].localPosition = basePos[i];
        dice[i].localScale = Vector3.one;
        state[i] = State.Resting;
        rockT[i] = 1f;
        impactT[i] = 1f;
    }

    Vector3 RandomFace() =>
        faceNormals != null && faceNormals.Length > 0 ? faceNormals[UnityEngine.Random.Range(0, faceNormals.Length)] : Vector3.back;

    // подсветка кубика (выбран / использован)
    public void Tint(int i, Color c)
    {
        if (i >= 0 && i < screens.Length && screens[i]) screens[i].color = c;
    }

    // выбранный кубик перекрашивается в selectedDiceColor, остальные — в свой обычный цвет
    public void SetSelected(int i, bool on)
    {
        if (renderers == null || i < 0 || i >= renderers.Length) return;
        foreach (var r in renderers[i])
        {
            if (!r) continue;
            if (on)
            {
                block.Clear();
                block.SetColor("_BaseColor", selectedDiceColor);   // URP Lit
                block.SetColor("_Color", selectedDiceColor);       // на случай другого шейдера
                r.SetPropertyBlock(block);
            }
            else r.SetPropertyBlock(null);
        }
    }

    void Update()
    {
        if (dice == null) return;
        float dt = Time.unscaledDeltaTime;   // во время броска время замедлено или стоит
        for (int i = 0; i < dice.Length; i++)
        {
            var d = dice[i];
            Vector3 pos = basePos[i];
            float w = 0f;

            switch (state[i])
            {
                case State.Spinning:
                    // кувыркается в воздухе
                    d.localRotation = Quaternion.AngleAxis(speed[i] * dt, axes[i]) * d.localRotation;
                    pos.y += hopHeight;
                    break;

                case State.Settling:
                {
                    float prev = settleT[i];
                    settleT[i] = Mathf.Min(1f, settleT[i] + dt / Mathf.Max(0.01f, settleTime));
                    float k = settleT[i];
                    // вращение гаснет от трения, к концу кубик уже почти стоит
                    float left = (1f - k) * (1f - k);
                    float align = Mathf.SmoothStep(0f, 1f, k);
                    d.localRotation = Quaternion.AngleAxis(remain[i] * left, axes[i]) * Quaternion.Slerp(settleFrom[i], settleTo[i], align);
                    pos.y += Bounce(k) * hopHeight;
                    if (prev < FirstHit && k >= FirstHit) impactT[i] = 0f;   // первый удар о стол
                    if (k >= 1f)
                    {
                        d.localRotation = settleTo[i];
                        state[i] = State.Resting;
                        rockT[i] = 0f;
                        Landed?.Invoke(i);
                    }
                    break;
                }

                case State.Resting:
                    // качнулся на грани пару раз и замер
                    if (rockT[i] < 1f)
                    {
                        rockT[i] = Mathf.Min(1f, rockT[i] + dt / 0.4f);
                        float r = Mathf.Sin(rockT[i] * Mathf.PI * 3f) * (1f - rockT[i]) * (1f - rockT[i]) * rockAngle;
                        d.localRotation = Quaternion.AngleAxis(r, axes[i]) * settleTo[i];
                    }
                    break;
            }

            // удар о стол: короткое сплющивание
            if (impactT[i] < 1f)
            {
                impactT[i] = Mathf.Min(1f, impactT[i] + dt / 0.15f);
                w = Mathf.Sin(impactT[i] * Mathf.PI) * squash;
            }

            d.localPosition = pos;
            d.localScale = new Vector3(1f + w, 1f - w, 1f + w);
        }
    }

    const float FirstHit = 0.3f;   // доля времени до первого касания стола

    // высота над столом: падение, затем два отскока, каждый ниже и короче
    static float Bounce(float k)
    {
        if (k < FirstHit) { float x = k / FirstHit; return 1f - x * x; }
        if (k < 0.6f) { float x = (k - FirstHit) / 0.3f; return 4f * x * (1f - x) * 0.3f; }
        if (k < 0.75f) { float x = (k - 0.6f) / 0.15f; return 4f * x * (1f - x) * 0.08f; }
        return 0f;
    }
}
