using System.Collections;
using UnityEngine;

// Ворота из ёлок между комнатами. Закрыть — ёлки вырастают из-под земли, открыть — уходят обратно вниз.
// Ёлки — дочерние объекты (обычные модели деревьев без коллайдеров), проход перекрывает BoxCollider на этом объекте.
// EncounterRoom сам вызывает Close() (поле Close On Start) и Open() (поле Open On Clear).
[RequireComponent(typeof(BoxCollider))]
public class TreeGate : MonoBehaviour
{
    [Tooltip("Ворота закрыты с начала игры (выход из комнаты). Выключено — открыты (вход, закроется за спиной)")]
    public bool startClosed = true;
    [Tooltip("На сколько метров ёлки уходят под землю")]
    public float sinkDepth = 7f;
    [Tooltip("Сколько секунд ёлки вырастают")]
    public float riseTime = 0.6f;
    [Tooltip("Сколько секунд ёлки уходят вниз")]
    public float sinkTime = 0.9f;
    [Tooltip("Задержка между соседними ёлками, секунды (растут не все сразу, а волной)")]
    public float stagger = 0.08f;
    [Tooltip("Насколько ёлки трясутся, пока двигаются, метры")]
    public float shake = 0.08f;

    public bool IsClosed { get; private set; }

    BoxCollider box;
    Transform[] trees;
    Vector3[] upPos;

    void Awake()
    {
        box = GetComponent<BoxCollider>();
        trees = new Transform[transform.childCount];
        upPos = new Vector3[trees.Length];
        for (int i = 0; i < trees.Length; i++) { trees[i] = transform.GetChild(i); upPos[i] = trees[i].localPosition; }
        SetInstant(startClosed);
    }

    // сразу, без анимации
    public void SetInstant(bool closed)
    {
        IsClosed = closed;
        box.enabled = closed;
        for (int i = 0; i < trees.Length; i++)
        {
            trees[i].localPosition = closed ? upPos[i] : upPos[i] + Vector3.down * sinkDepth;
            trees[i].gameObject.SetActive(closed);
        }
    }

    public void Close()
    {
        if (IsClosed) return;
        IsClosed = true;
        box.enabled = true;                   // проход перекрыт сразу, пока ёлки ещё растут
        StopAllCoroutines();
        for (int i = 0; i < trees.Length; i++) StartCoroutine(MoveTree(i, true, i * stagger));
    }

    public void Open()
    {
        if (!IsClosed) return;
        IsClosed = false;
        box.enabled = false;
        StopAllCoroutines();
        for (int i = 0; i < trees.Length; i++) StartCoroutine(MoveTree(i, false, i * stagger));
    }

    IEnumerator MoveTree(int i, bool up, float delay)
    {
        var t = trees[i];
        Vector3 down = upPos[i] + Vector3.down * sinkDepth;
        Vector3 from = t.gameObject.activeSelf ? t.localPosition : down;
        Vector3 to = up ? upPos[i] : down;
        t.gameObject.SetActive(true);
        // время без замедления: при входе в комнату игра замедляется ради кубиков, а ёлки должны вырасти
        for (float w = 0f; w < delay; w += Time.unscaledDeltaTime) yield return null;
        float dur = up ? riseTime : sinkTime;
        for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / Mathf.Max(0.01f, dur))
        {
            // вверх — быстро выстреливает и чуть «пружинит», вниз — плавно разгоняется
            float e = up ? 1f - Mathf.Pow(1f - k, 3f) : k * k;
            Vector3 jitter = new Vector3(Random.Range(-shake, shake), 0f, Random.Range(-shake, shake));
            t.localPosition = Vector3.LerpUnclamped(from, to, e) + jitter;
            yield return null;
        }
        t.localPosition = to;
        if (!up) t.gameObject.SetActive(false);
    }
}
