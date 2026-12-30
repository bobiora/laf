using UnityEngine;

// Keeps a full-stretch RectTransform inside the safe area.
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    private Rect lastSafeArea;
    private Vector2Int lastScreen;

    void OnEnable() => Apply();

    void Update()
    {
        if (Screen.safeArea != lastSafeArea || Screen.width != lastScreen.x || Screen.height != lastScreen.y)
            Apply();
    }

    private void Apply()
    {
        lastSafeArea = Screen.safeArea;
        lastScreen = new Vector2Int(Screen.width, Screen.height);
        if (lastScreen.x <= 0 || lastScreen.y <= 0) return;

        var rt = (RectTransform)transform;
        rt.anchorMin = new Vector2(lastSafeArea.xMin / lastScreen.x, lastSafeArea.yMin / lastScreen.y);
        rt.anchorMax = new Vector2(lastSafeArea.xMax / lastScreen.x, lastSafeArea.yMax / lastScreen.y);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
