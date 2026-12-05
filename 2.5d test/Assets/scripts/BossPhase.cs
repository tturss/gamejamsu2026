using System;
using UnityEngine;

// Фаза 2 босса: на 50% здоровья один раз возвращает заряды героя и зовёт приспешников
[RequireComponent(typeof(Health))]
public class BossPhase : MonoBehaviour
{
    [Range(0f, 1f)] public float threshold = 0.5f;
    public GameObject minionPrefab;
    public Transform[] points;          // где появятся приспешники

    public static event Action OnPhaseTwo;   // для DM-рассказчика
    bool done;

    void Start()
    {
        GetComponent<Health>().OnHealthChanged += v =>
        {
            if (done || v <= 0f || v > threshold) return;
            done = true;
            foreach (var p in points)
                if (p && minionPrefab) Instantiate(minionPrefab, p.position, Quaternion.identity, transform.parent);
            OnPhaseTwo?.Invoke();
        };
    }
}
