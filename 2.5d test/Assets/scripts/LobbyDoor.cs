using UnityEngine;
using UnityEngine.SceneManagement;

// Дверь в лобби: героиня входит в триггер и попадает в биом.
//   Scene Name задано — загружается сцена биома (лес, джунгли, пляж);
//   пусто — перенос в начало коридора ветки в этой же сцене (Destination).
// Боссов можно проходить снова и снова: двери не закрываются.
[RequireComponent(typeof(BoxCollider))]
public class LobbyDoor : MonoBehaviour
{
    public int branch;                  // 0, 1, 2
    [Tooltip("Сцена биома: Forest (mini), Jungle, Beach. Пусто — Destination в этой сцене")]
    public string sceneName = "";
    public Transform destination;       // начало коридора ветки (если сцена не задана)
    public GameObject lockedVisual;     // не используется: двери больше не закрываются

    bool used;

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider c)
    {
        if (used || !c.CompareTag("Player")) return;
        if (!string.IsNullOrEmpty(sceneName))
        {
            used = true;                // не грузим сцену дважды за один вход
            Time.timeScale = 1f;
            LoadingScreen.Load(sceneName);
            return;
        }
        if (RunManager.I == null || !destination) return;
        RunManager.I.EnterBranch(branch, destination.position);
    }

    public void SetLocked(bool locked)
    {
        if (lockedVisual) lockedVisual.SetActive(locked);
    }
}
