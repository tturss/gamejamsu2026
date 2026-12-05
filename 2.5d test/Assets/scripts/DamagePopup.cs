using TMPro;
using UnityEngine;

public class DamagePopup : MonoBehaviour
{
    static DamagePopup prefab;

    public static void Spawn(Vector3 pos, float amount) =>
        SpawnText(pos + Random.insideUnitSphere * 0.3f, Mathf.RoundToInt(amount).ToString(), Color.white);

    public static void SpawnText(Vector3 pos, string text, Color color)
    {
        if (prefab == null) prefab = Resources.Load<DamagePopup>("DamagePopup");
        if (prefab == null) { Debug.LogWarning("Нет Assets/Resources/DamagePopup.prefab"); return; }
        var p = Instantiate(prefab, pos, Quaternion.identity);
        var t = p.GetComponent<TextMeshPro>();
        t.text = text; t.color = color;
    }

    void Start() => Destroy(gameObject, 0.9f);

    void Update()
    {
        transform.position += Vector3.up * 1.5f * Time.deltaTime;
        if (Camera.main) transform.forward = Camera.main.transform.forward;
    }
}
