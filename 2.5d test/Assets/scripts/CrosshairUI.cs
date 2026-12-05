using UnityEngine;
using UnityEngine.UI;

// Метка над врагом, который стоит в зоне удара оружия (появляется только в бою).
// Прицел в центре экрана выключен (showCenterCrosshair), его можно вернуть галочкой.
// Картинки — обычные Image внутри объектов crosshair и targetMarker: замени их своими спрайтами,
// скрипт просто перекрашивает все Image/Text внутри и двигает метку.
public class CrosshairUI : MonoBehaviour
{
    public RectTransform crosshair;          // прицел в центре (по умолчанию скрыт)
    public bool showCenterCrosshair = false;
    public RectTransform targetMarker;       // метка над целью (можно оставить пустым)

    public Color normalColor = new Color(1f, 1f, 1f, 0.8f);
    public Color onTargetColor = new Color(1f, 0.25f, 0.25f, 1f);
    [Tooltip("Насколько увеличивается прицел, когда враг в зоне удара")]
    public float onTargetScale = 1.3f;
    [Tooltip("Насколько выше центра врага ставить метку, в долях его высоты")]
    public float markerHeight = 0.6f;
    public float smooth = 18f;

    Graphic[] crossParts, markerParts;
    RectTransform canvasRect;
    float scale = 1f;

    void Awake()
    {
        if (crosshair) crossParts = crosshair.GetComponentsInChildren<Graphic>(true);
        if (targetMarker) markerParts = targetMarker.GetComponentsInChildren<Graphic>(true);
        var canvas = GetComponentInParent<Canvas>();
        if (canvas) canvasRect = canvas.transform as RectTransform;
    }

    void LateUpdate()
    {
        var combat = PlayerCombat.I;
        bool gameplay = combat && !combat.Locked && Time.timeScale > 0f
                        && !(RunManager.I && RunManager.I.IsOver)
                        && !(PlayerStats.I && PlayerStats.I.GetComponent<Health>().IsDead);
        if (crosshair) crosshair.gameObject.SetActive(gameplay && showCenterCrosshair);

        Collider col = null;
        var target = gameplay ? combat.FindTarget(out col) : null;

        // прицел краснеет и чуть растёт, когда враг в зоне удара
        float wantScale = target ? onTargetScale : 1f;
        scale = Mathf.Lerp(scale, wantScale, 1f - Mathf.Exp(-smooth * Time.unscaledDeltaTime));
        if (crosshair) crosshair.localScale = Vector3.one * scale;
        Tint(crossParts, target ? onTargetColor : normalColor);

        // метка над целью
        if (!targetMarker) return;
        bool show = target && col && Camera.main;
        if (show)
        {
            var b = col.bounds;
            Vector3 world = b.center + Vector3.up * b.extents.y * markerHeight * 2f;
            Vector3 screen = Camera.main.WorldToScreenPoint(world);
            show = screen.z > 0f;
            if (show && canvasRect && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local))
                targetMarker.anchoredPosition = local;
        }
        targetMarker.gameObject.SetActive(show);
        if (show) Tint(markerParts, onTargetColor);
    }

    static void Tint(Graphic[] parts, Color c)
    {
        if (parts == null) return;
        foreach (var g in parts) if (g) g.color = c;
    }
}
