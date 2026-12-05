using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Экран загрузки между сценами: чёрный экран, в углу крутится Куропатка.
// Вызов: LoadingScreen.Load("Lobby") вместо SceneManager.LoadScene.
// Настройки (картинка, скорость) — в префабе Assets/Resources/LoadingScreen. Нет префаба — просто чёрный экран.
public class LoadingScreen : MonoBehaviour
{
    [Tooltip("Что крутится (спрайт Куропатки)")]
    public Sprite spinner;
    [Tooltip("Размер картинки в пикселях экрана")]
    public float spinnerSize = 260f;
    [Tooltip("Градусов в секунду")]
    public float spinSpeed = 220f;
    [Tooltip("Минимум секунд на экране, чтобы не мигал")]
    public float minTime = 0.6f;

    static LoadingScreen inst;
    public static bool Busy => inst && inst.busy;

    GameObject canvasGo;
    RectTransform spin;
    bool busy;

    public static void Load(string scene) => Get().Begin(() => SceneManager.LoadSceneAsync(scene));
    public static void Load(int buildIndex) => Get().Begin(() => SceneManager.LoadSceneAsync(buildIndex));

    static LoadingScreen Get()
    {
        if (inst) return inst;
        var prefab = Resources.Load<LoadingScreen>("LoadingScreen");
        inst = prefab ? Instantiate(prefab) : new GameObject("LoadingScreen").AddComponent<LoadingScreen>();
        inst.name = "LoadingScreen";
        DontDestroyOnLoad(inst.gameObject);
        inst.Build();
        return inst;
    }

    void Build()
    {
        canvasGo = new GameObject("LoadingCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var c = canvasGo.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 32000;                     // поверх всего
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        var bg = new GameObject("Black", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(canvasGo.transform, false);
        var bgRt = (RectTransform)bg.transform;
        bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = Color.black;   // заодно блокирует клики

        if (spinner)
        {
            var s = new GameObject("Spinner", typeof(RectTransform), typeof(Image));
            s.transform.SetParent(canvasGo.transform, false);
            spin = (RectTransform)s.transform;
            spin.anchorMin = spin.anchorMax = new Vector2(1f, 0f);   // правый нижний угол
            spin.sizeDelta = Vector2.one * spinnerSize;
            spin.anchoredPosition = new Vector2(-spinnerSize * 0.8f, spinnerSize * 0.8f);
            var img = s.GetComponent<Image>();
            img.sprite = spinner;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }
        canvasGo.SetActive(false);
    }

    void Begin(System.Func<AsyncOperation> load)
    {
        if (busy) return;
        StartCoroutine(Run(load));
    }

    IEnumerator Run(System.Func<AsyncOperation> load)
    {
        busy = true;
        canvasGo.SetActive(true);
        float start = Time.unscaledTime;
        yield return null;                          // кадр с чёрным экраном до начала загрузки
        var op = load();
        if (op != null)
        {
            op.allowSceneActivation = false;
            while (op.progress < 0.9f || Time.unscaledTime - start < minTime) yield return null;
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
        }
        yield return null;                          // новая сцена успевает сделать Start
        canvasGo.SetActive(false);
        busy = false;
    }

    void Update()
    {
        if (spin && canvasGo.activeSelf) spin.Rotate(0f, 0f, -spinSpeed * Time.unscaledDeltaTime);
    }
}
