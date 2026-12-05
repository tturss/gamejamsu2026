using UnityEngine;

public class AutoDestroy : MonoBehaviour
{
    public float time = 0.6f;
    void Start() => Destroy(gameObject, time);
}