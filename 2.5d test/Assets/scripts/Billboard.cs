using UnityEngine;

// Поворачивает объект к камере только по оси Y
public class Billboard : MonoBehaviour
{
    void LateUpdate()
    {
        var cam = Camera.main;
        if (!cam) return;
        Vector3 f = cam.transform.forward; f.y = 0;
        if (f.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(f);
    }
}
