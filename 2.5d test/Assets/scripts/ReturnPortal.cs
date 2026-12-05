using UnityEngine;

// Портал в комнате босса (появляется после победы): возвращает героя в лобби
[RequireComponent(typeof(BoxCollider))]
public class ReturnPortal : MonoBehaviour
{
    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider c)
    {
        if (c.CompareTag("Player") && RunManager.I) RunManager.I.ReturnToLobby();
    }
}
