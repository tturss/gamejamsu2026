using System.Collections;
using TMPro;
using UnityEngine;

// Рассказчик: короткие реплики внизу экрана (заглушки PLACEHOLDER не показываются)
public class DungeonMaster : MonoBehaviour
{
    public static DungeonMaster I;
    public TMP_Text text;
    public float showTime = 2.5f;

    Coroutine routine;

    void Awake() { I = this; if (text) text.text = ""; }

    void OnEnable()
    {
        EnemyAI.OnAnyStaggered += OnStagger;
        BossPhase.OnPhaseTwo += OnPhase;
    }

    void OnDisable()
    {
        EnemyAI.OnAnyStaggered -= OnStagger;
        BossPhase.OnPhaseTwo -= OnPhase;
    }

    void OnStagger() => Say("Оглушён! Звёздочки над головой.", "Враг потерял ход.", "Бонус к атаке по лежачему!");
    void OnPhase() => Say("Босс злится. Вторая фаза!", "Он только разогревался.");

    // Случайная реплика из вариантов
    public void Say(params string[] variants)
    {
        if (!text || variants.Length == 0) return;
        string line = variants[Random.Range(0, variants.Length)];
        if (TextStub.Is(line)) return;                  // реплика ещё не написана — молчим
        text.text = line.Trim();
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Hide());
    }

    IEnumerator Hide()
    {
        yield return new WaitForSecondsRealtime(showTime);
        text.text = "";
    }
}
