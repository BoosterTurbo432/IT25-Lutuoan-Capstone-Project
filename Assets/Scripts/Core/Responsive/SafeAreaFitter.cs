using UnityEngine;

namespace CookingSystem.Core.Responsive
{
    /// <summary>
    /// Adapts a UI container RectTransform to Screen.safeArea on mobile devices
    /// (notches, Dynamic Island, punch-hole cameras, gesture bars) while leaving
    /// full-bleed background art behind it untouched.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        [SerializeField] private bool conformX = true;
        [SerializeField] private bool conformY = true;

        private RectTransform rectTransform;
        private Rect lastSafeArea = Rect.zero;
        private Vector2Int lastScreenSize = Vector2Int.zero;

        private void Awake()
        {
            rectTransform = GetComponent<RectTransform>();
            ApplySafeArea(force: true);
        }

        private void OnEnable()
        {
            ResponsiveViewportManager mgr = ResponsiveViewportManager.GetOrCreate();
            if (mgr != null)
            {
                mgr.OnViewportChanged += HandleViewportChanged;
            }
            ApplySafeArea(force: true);
        }

        private void OnDisable()
        {
            if (ResponsiveViewportManager.Instance != null)
            {
                ResponsiveViewportManager.Instance.OnViewportChanged -= HandleViewportChanged;
            }
        }

        private void HandleViewportChanged(ViewportProfile profile)
        {
            ApplySafeArea(force: false);
        }

        public void ApplySafeArea(bool force = false)
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
            if (rectTransform == null) return;

            int screenW = Mathf.Max(1, Screen.width);
            int screenH = Mathf.Max(1, Screen.height);
            Rect safe = Screen.safeArea;

            if (!force &&
                safe == lastSafeArea &&
                lastScreenSize.x == screenW &&
                lastScreenSize.y == screenH)
            {
                return;
            }

            lastSafeArea = safe;
            lastScreenSize = new Vector2Int(screenW, screenH);

            Vector2 anchorMin = safe.position;
            Vector2 anchorMax = safe.position + safe.size;

            anchorMin.x = conformX ? Mathf.Clamp01(anchorMin.x / screenW) : 0f;
            anchorMin.y = conformY ? Mathf.Clamp01(anchorMin.y / screenH) : 0f;
            anchorMax.x = conformX ? Mathf.Clamp01(anchorMax.x / screenW) : 1f;
            anchorMax.y = conformY ? Mathf.Clamp01(anchorMax.y / screenH) : 1f;

            // Guard against degenerate safe area values in some simulator/headless frames
            if (anchorMax.x - anchorMin.x < 0.5f || anchorMax.y - anchorMin.y < 0.5f)
            {
                anchorMin = Vector2.zero;
                anchorMax = Vector2.one;
            }

            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }
    }
}
