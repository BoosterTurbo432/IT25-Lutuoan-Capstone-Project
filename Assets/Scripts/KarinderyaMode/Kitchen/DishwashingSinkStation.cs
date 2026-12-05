using System;
using CookingSystem.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CookingSystem.KarinderyaMode
{
    /// <summary>
    /// Kitchen-Mode-only Dishwashing Sink Station (Lababo).
    /// After a dish finishes cooking, the used Kawali (Pan) or Kaldero (Pot) becomes dirty and must be
    /// scrubbed clean here (via clicking Scrub or dragging/rubbing with mouse/touch) before reuse.
    /// </summary>
    [DisallowMultipleComponent]
    public class DishwashingSinkStation : MonoBehaviour, IDragHandler, IPointerDownHandler
    {
        [Header("Sink UI References")]
        [SerializeField] private Image sinkHighlightBorder;
        [SerializeField] private Image cookwarePreviewImage;
        [SerializeField] private Image dirtyOverlayTint;
        [SerializeField] private Image soapBubblesOverlay;
        [SerializeField] private UISpriteSheetAnimator soapFoamAnimator;
        [SerializeField] private Image washProgressFill;
        [SerializeField] private TMP_Text sinkStatusText;
        [SerializeField] private TMP_Text washPercentText;
        [SerializeField] private Button scrubActionButton;
        [SerializeField] private TMP_Text scrubButtonLabel;

        [Header("Visual Sprites")]
        [SerializeField] private Sprite dirtyPanSprite;
        [SerializeField] private Sprite dirtyPotSprite;
        [SerializeField] private Sprite ricePotSprite;

        [Header("Wash Tuning (Newbie-Friendly)")]
        [SerializeField] private float progressPerClick = 0.25f;
        [SerializeField] private float progressPerDragPixel = 0.0022f;

        private bool hasDirtyCookware;
        private bool isRinsingRice;
        private Action onRiceRinseComplete;
        private KarinderyaCookware currentCookware;
        private float washProgress;
        private float lastSfxTime = -10f;
        private float pulseTimer;

        public bool HasDirtyCookware => hasDirtyCookware;
        public bool IsRinsingRice => isRinsingRice;
        public bool IsBusy => hasDirtyCookware || isRinsingRice;
        public KarinderyaCookware CurrentCookware => currentCookware;
        public RectTransform ScrubButtonRect => scrubActionButton != null ? scrubActionButton.transform as RectTransform : null;

        public event Action<KarinderyaCookware> OnCookwareCleaned;

        private void Awake()
        {
            if (scrubActionButton != null)
            {
                scrubActionButton.onClick.AddListener(HandleScrubClick);
            }
            ResetToIdle();
        }

        private void Update()
        {
            if (!IsBusy)
            {
                if (sinkHighlightBorder != null) sinkHighlightBorder.enabled = false;
                return;
            }

            pulseTimer += Time.deltaTime * 4.5f;
            if (sinkHighlightBorder != null)
            {
                sinkHighlightBorder.enabled = true;
                float alpha = Mathf.Lerp(0.45f, 1.0f, (Mathf.Sin(pulseTimer) + 1f) * 0.5f);
                sinkHighlightBorder.color = new Color(0.24f, 0.80f, 0.98f, alpha);
            }
        }

        public void ResetToIdle()
        {
            hasDirtyCookware = false;
            isRinsingRice = false;
            onRiceRinseComplete = null;
            washProgress = 0f;

            if (sinkHighlightBorder != null) sinkHighlightBorder.enabled = false;
            if (cookwarePreviewImage != null) cookwarePreviewImage.enabled = false;
            if (dirtyOverlayTint != null) dirtyOverlayTint.enabled = false;
            if (soapBubblesOverlay != null) soapBubblesOverlay.enabled = false;
            if (soapFoamAnimator != null) soapFoamAnimator.StopAndHide();
            if (washProgressFill != null) washProgressFill.fillAmount = 0f;
            if (washPercentText != null) washPercentText.text = "Malinis";
            if (sinkStatusText != null) sinkStatusText.text = "Lababo (Sink)\nReady for rinsing & dishwashing";
            if (scrubActionButton != null) scrubActionButton.interactable = false;
            if (scrubButtonLabel != null) scrubButtonLabel.text = "Sink Idle";
        }

        public void StartRiceRinse(Action onComplete)
        {
            hasDirtyCookware = false;
            isRinsingRice = true;
            onRiceRinseComplete = onComplete;
            washProgress = 0f;

            if (cookwarePreviewImage != null)
            {
                cookwarePreviewImage.enabled = true;
                Sprite spr = ricePotSprite != null ? ricePotSprite : dirtyPotSprite;
                if (spr != null) cookwarePreviewImage.sprite = spr;
                cookwarePreviewImage.color = Color.white;
            }

            if (dirtyOverlayTint != null) dirtyOverlayTint.enabled = false;
            if (soapBubblesOverlay != null)
            {
                soapBubblesOverlay.enabled = true;
                soapBubblesOverlay.color = new Color(0.50f, 0.86f, 1f, 0.55f);
            }
            if (soapFoamAnimator != null)
            {
                soapFoamAnimator.gameObject.SetActive(true);
                soapFoamAnimator.PlayLoop();
            }

            if (scrubActionButton != null) scrubActionButton.interactable = true;
            if (scrubButtonLabel != null) scrubButtonLabel.text = "Hugasan! Rinse Bigas";
            RefreshWashVisuals();
        }

        public void LoadDirtyCookware(KarinderyaCookware cookware)
        {
            isRinsingRice = false;
            onRiceRinseComplete = null;
            hasDirtyCookware = true;
            currentCookware = cookware;
            washProgress = 0f;

            string wareName = GetCookwareDisplayName(cookware);
            if (cookwarePreviewImage != null)
            {
                cookwarePreviewImage.enabled = true;
                Sprite spr = cookware switch
                {
                    KarinderyaCookware.Kawali => dirtyPanSprite,
                    KarinderyaCookware.RiceCookerPot => ricePotSprite != null ? ricePotSprite : dirtyPotSprite,
                    _ => dirtyPotSprite
                };
                if (spr != null) cookwarePreviewImage.sprite = spr;
                cookwarePreviewImage.color = new Color(0.72f, 0.62f, 0.54f, 1f);
            }

            if (dirtyOverlayTint != null)
            {
                dirtyOverlayTint.enabled = true;
                dirtyOverlayTint.color = new Color(0.36f, 0.24f, 0.14f, 0.65f);
            }

            if (soapBubblesOverlay != null)
            {
                soapBubblesOverlay.enabled = false;
            }

            if (scrubActionButton != null) scrubActionButton.interactable = true;
            if (scrubButtonLabel != null) scrubButtonLabel.text = $"Kuskos! Scrub {wareName}";

            RefreshWashVisuals();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsBusy) return;
            AddWashProgress(progressPerClick * 0.6f);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsBusy) return;
            float dist = eventData.delta.magnitude;
            if (dist > 1f)
            {
                AddWashProgress(dist * progressPerDragPixel);
            }
        }

        private void HandleScrubClick()
        {
            if (!IsBusy) return;
            AddWashProgress(isRinsingRice ? 0.34f : progressPerClick);
        }

        private void AddWashProgress(float amount)
        {
            if (!IsBusy || amount <= 0f) return;

            float speedMult = GameProgressionManager.HasInstance
                ? GameProgressionManager.Instance.GetDishwashingSpeedMultiplier()
                : 1f;
            washProgress = Mathf.Clamp01(washProgress + amount * speedMult);
            if (soapFoamAnimator != null && !soapFoamAnimator.gameObject.activeSelf)
            {
                soapFoamAnimator.gameObject.SetActive(true);
                soapFoamAnimator.PlayLoop();
            }
            if (cookwarePreviewImage != null)
            {
                KarinderyaUIJuice.PunchScale(this, cookwarePreviewImage.transform, 0.14f, 0.16f);
                float tilt = Mathf.Sin(Time.unscaledTime * 28f) * 9f;
                cookwarePreviewImage.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }
            if (Time.unscaledTime - lastSfxTime >= 0.16f)
            {
                lastSfxTime = Time.unscaledTime;
                if (isRinsingRice) GameAudioManager.Instance?.PlayDrink();
                else GameAudioManager.Instance?.PlayMix();
            }

            RefreshWashVisuals();

            if (washProgress >= 0.999f)
            {
                if (isRinsingRice)
                {
                    Action callback = onRiceRinseComplete;
                    GameAudioManager.Instance?.PlaySatisfied();
                    KarinderyaUIJuice.SpawnFloatingFeedback(this, transform, "Bigas Nahugasan!", new Color(0.36f, 0.88f, 1f, 1f), 26f);
                    ResetToIdle();
                    if (sinkStatusText != null)
                    {
                        sinkStatusText.text = "<color=#4ADE80>Bigas Nahugasan na!</color>\nAdd Tubig at Rice Cooker";
                    }
                    callback?.Invoke();
                    return;
                }

                KarinderyaCookware cleaned = currentCookware;
                GameAudioManager.Instance?.PlaySatisfied();
                KarinderyaUIJuice.SpawnFloatingFeedback(this, transform, "Malinis na!", new Color(0.29f, 0.92f, 0.50f, 1f), 28f);
                ResetToIdle();
                if (sinkStatusText != null)
                {
                    string wareName = GetCookwareDisplayName(cleaned);
                    sinkStatusText.text = $"<color=#4ADE80>{wareName} Malinis na!</color>\nReady for next dish";
                }
                OnCookwareCleaned?.Invoke(cleaned);
            }
        }

        private void RefreshWashVisuals()
        {
            if (washProgressFill != null) washProgressFill.fillAmount = washProgress;
            int pct = Mathf.RoundToInt(washProgress * 100f);
            if (washPercentText != null) washPercentText.text = $"{pct}%";

            if (isRinsingRice)
            {
                if (sinkStatusText != null)
                {
                    sinkStatusText.text = $"<color=#38BDF8>Hinuhugasan ang Bigas!</color>\nTap Rinse or swirl ({pct}%)";
                }
                if (soapBubblesOverlay != null)
                {
                    soapBubblesOverlay.enabled = true;
                    soapBubblesOverlay.color = new Color(0.42f, 0.85f, 1f, Mathf.Lerp(0.35f, 0.85f, washProgress));
                }
                return;
            }

            string wareName = GetCookwareDisplayName(currentCookware);
            if (sinkStatusText != null)
            {
                sinkStatusText.text = $"<color=#38BDF8>Hugasan ang {wareName}!</color>\nTap Scrub or rub sink ({pct}%)";
            }

            if (dirtyOverlayTint != null)
            {
                dirtyOverlayTint.color = new Color(0.36f, 0.24f, 0.14f, Mathf.Lerp(0.65f, 0f, washProgress));
            }

            if (soapBubblesOverlay != null)
            {
                soapBubblesOverlay.enabled = washProgress > 0.05f;
                soapBubblesOverlay.color = new Color(0.75f, 0.95f, 1f, Mathf.Clamp01(washProgress * 0.85f));
            }

            if (cookwarePreviewImage != null)
            {
                cookwarePreviewImage.color = Color.Lerp(new Color(0.70f, 0.60f, 0.52f, 1f), Color.white, washProgress);
            }
        }

        private static string GetCookwareDisplayName(KarinderyaCookware ware)
        {
            return ware switch
            {
                KarinderyaCookware.Kawali => "Kawali (Pan)",
                KarinderyaCookware.RiceCookerPot => "Rice Cooker Pot",
                _ => "Kaldero (Pot)"
            };
        }
    }
}
