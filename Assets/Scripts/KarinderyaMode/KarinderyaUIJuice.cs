using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CookingSystem.KarinderyaMode
{
    /// <summary>
    /// Lightweight UI juice & micro-animation helper for Two-Phase Karinderya Mode:
    /// - Tactile punch-scale bounces on taps, scoops, chops, mixes, and completions
    /// - Horizontal shakes for stove heat hazards, dishwashing scrubs, and mismatches
    /// - Floating rising score & Filipino praise popups ("Magaling! +25", "Salamat po! +280")
    /// - Celebratory sequential Star slam-in on the Results Modal
    /// </summary>
    public static class KarinderyaUIJuice
    {
        private static readonly Dictionary<Transform, Coroutine> activeScaleRoutines = new Dictionary<Transform, Coroutine>();
        private static readonly Dictionary<RectTransform, Coroutine> activeShakeRoutines = new Dictionary<RectTransform, Coroutine>();
        private static readonly Dictionary<RectTransform, Vector2> restingAnchoredPositions = new Dictionary<RectTransform, Vector2>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCaches()
        {
            activeScaleRoutines.Clear();
            activeShakeRoutines.Clear();
            restingAnchoredPositions.Clear();
        }

        public static void PunchScale(MonoBehaviour host, Transform target, float punchAmount = 0.16f, float duration = 0.22f)
        {
            if (host == null || target == null || !host.isActiveAndEnabled) return;

            if (activeScaleRoutines.TryGetValue(target, out Coroutine running) && running != null)
            {
                host.StopCoroutine(running);
                target.localScale = Vector3.one;
            }
            activeScaleRoutines[target] = host.StartCoroutine(PunchScaleRoutine(target, punchAmount, duration));
        }

        public static void PopInScale(MonoBehaviour host, Transform target, float startScale = 0.25f, float overshoot = 1.14f, float duration = 0.26f)
        {
            if (host == null || target == null || !host.isActiveAndEnabled) return;

            if (activeScaleRoutines.TryGetValue(target, out Coroutine running) && running != null)
            {
                host.StopCoroutine(running);
            }
            activeScaleRoutines[target] = host.StartCoroutine(PopInScaleRoutine(target, startScale, overshoot, duration));
        }

        public static void ShakeHorizontal(MonoBehaviour host, RectTransform target, float amplitude = 9f, float duration = 0.24f)
        {
            if (host == null || target == null || !host.isActiveAndEnabled) return;

            if (activeShakeRoutines.TryGetValue(target, out Coroutine running) && running != null)
            {
                host.StopCoroutine(running);
                if (restingAnchoredPositions.TryGetValue(target, out Vector2 rest))
                {
                    target.anchoredPosition = rest;
                }
            }
            else
            {
                restingAnchoredPositions[target] = target.anchoredPosition;
            }

            Vector2 origin = restingAnchoredPositions[target];
            activeShakeRoutines[target] = host.StartCoroutine(ShakeRoutine(target, origin, amplitude, duration));
        }

        public static void SpawnFloatingFeedback(
            MonoBehaviour host,
            Transform anchorInCanvas,
            string message,
            Color color,
            float fontSize = 30f,
            float risePixels = 76f,
            float duration = 0.92f)
        {
            if (host == null || anchorInCanvas == null || !host.isActiveAndEnabled || string.IsNullOrEmpty(message)) return;

            Canvas rootCanvas = anchorInCanvas.GetComponentInParent<Canvas>();
            if (rootCanvas == null) return;
            rootCanvas = rootCanvas.rootCanvas;

            GameObject go = new GameObject("FloatingFeedbackPopup", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(CanvasGroup));
            go.transform.SetParent(rootCanvas.transform, false);
            go.transform.SetAsLastSibling();

            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(460f, 64f);
            rt.position = anchorInCanvas.position;

            TMP_Text sourceTmp = anchorInCanvas.GetComponentInChildren<TMP_Text>(true) ?? rootCanvas.GetComponentInChildren<TMP_Text>(true);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (sourceTmp != null && sourceTmp.font != null) tmp.font = sourceTmp.font;
            tmp.text = message;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            host.StartCoroutine(FloatingPopupRoutine(rt, go.GetComponent<CanvasGroup>(), risePixels, duration));
        }

        public static Coroutine PlayStarFanfare(
            MonoBehaviour host,
            Image[] starImages,
            int starsEarned,
            Sprite filledSprite,
            Sprite emptySprite,
            Action onStarLit = null)
        {
            if (host == null || starImages == null || !host.isActiveAndEnabled) return null;
            return host.StartCoroutine(StarFanfareRoutine(starImages, starsEarned, filledSprite, emptySprite, onStarLit));
        }

        private static IEnumerator PunchScaleRoutine(Transform target, float punchAmount, float duration)
        {
            float elapsed = 0f;
            float dur = Mathf.Max(0.08f, duration);
            while (elapsed < dur && target != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                // Quick expand up to 32%, smooth spring settle back to 1.0
                float s = t < 0.32f
                    ? Mathf.Lerp(1f, 1f + punchAmount, t / 0.32f)
                    : Mathf.Lerp(1f + punchAmount, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.32f) / 0.68f));
                target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (target != null)
            {
                target.localScale = Vector3.one;
                activeScaleRoutines.Remove(target);
            }
        }

        private static IEnumerator PopInScaleRoutine(Transform target, float startScale, float overshoot, float duration)
        {
            float elapsed = 0f;
            float dur = Mathf.Max(0.10f, duration);
            while (elapsed < dur && target != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float s = t < 0.65f
                    ? Mathf.Lerp(startScale, overshoot, Mathf.SmoothStep(0f, 1f, t / 0.65f))
                    : Mathf.Lerp(overshoot, 1f, (t - 0.65f) / 0.35f);
                target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (target != null)
            {
                target.localScale = Vector3.one;
                activeScaleRoutines.Remove(target);
            }
        }

        private static IEnumerator ShakeRoutine(RectTransform target, Vector2 origin, float amplitude, float duration)
        {
            float elapsed = 0f;
            float dur = Mathf.Max(0.08f, duration);
            while (elapsed < dur && target != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float decay = 1f - t;
                float offsetX = Mathf.Sin(t * Mathf.PI * 5f) * amplitude * decay;
                target.anchoredPosition = origin + new Vector2(offsetX, 0f);
                yield return null;
            }
            if (target != null)
            {
                target.anchoredPosition = origin;
                activeShakeRoutines.Remove(target);
            }
        }

        private static IEnumerator FloatingPopupRoutine(RectTransform rt, CanvasGroup cg, float risePixels, float duration)
        {
            Vector2 start = rt.anchoredPosition;
            float elapsed = 0f;
            float dur = Mathf.Max(0.35f, duration);
            while (elapsed < dur && rt != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);
                rt.anchoredPosition = start + new Vector2(0f, risePixels * easeOut);

                float scale = t < 0.18f
                    ? Mathf.Lerp(0.45f, 1.16f, t / 0.18f)
                    : (t < 0.34f ? Mathf.Lerp(1.16f, 1.0f, (t - 0.18f) / 0.16f) : 1f);
                rt.localScale = new Vector3(scale, scale, 1f);

                if (cg != null)
                {
                    cg.alpha = t > 0.62f ? Mathf.Lerp(1f, 0f, (t - 0.62f) / 0.38f) : 1f;
                }
                yield return null;
            }

            if (rt != null) UnityEngine.Object.Destroy(rt.gameObject);
        }

        private static IEnumerator StarFanfareRoutine(
            Image[] starImages,
            int starsEarned,
            Sprite filledSprite,
            Sprite emptySprite,
            Action onStarLit)
        {
            for (int i = 0; i < starImages.Length; i++)
            {
                if (starImages[i] == null) continue;
                if (emptySprite != null) starImages[i].sprite = emptySprite;
                starImages[i].color = new Color(0.55f, 0.55f, 0.55f, 0.7f);
                starImages[i].transform.localScale = Vector3.one;
            }

            yield return new WaitForSecondsRealtime(0.18f);

            for (int i = 0; i < starImages.Length && i < starsEarned; i++)
            {
                Image img = starImages[i];
                if (img == null) continue;

                if (filledSprite != null) img.sprite = filledSprite;
                img.color = Color.white;
                onStarLit?.Invoke();

                float elapsed = 0f;
                const float popDur = 0.28f;
                while (elapsed < popDur && img != null)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / popDur);
                    float s = t < 0.58f
                        ? Mathf.Lerp(0.15f, 1.32f, t / 0.58f)
                        : Mathf.Lerp(1.32f, 1.0f, (t - 0.58f) / 0.42f);
                    img.transform.localScale = new Vector3(s, s, 1f);
                    yield return null;
                }
                if (img != null) img.transform.localScale = Vector3.one;

                yield return new WaitForSecondsRealtime(0.12f);
            }
        }
    }
}
