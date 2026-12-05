using System;
using CookingSystem.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CookingSystem.KarinderyaMode
{
    public enum RiceCookerState
    {
        Empty = 0,
        LoadedNeedsRinse = 1,
        Rinsing = 2,
        RinsedNeedsWater = 3,
        WaterAdded = 4,
        Cooking = 5,
        Done = 6,
        DirtyPot = 7
    }

    /// <summary>
    /// Dedicated 4-Step Rice Cooker Station for Kitchen Mode (replaces chopping/mixing for Bigas/Kanin):
    /// 1. Load raw Bigas into removable inner pot (Kaldero)
    /// 2. Rinse Bigas at the Lababo (Sink) water station
    /// 3. Insert rinsed pot & add required cups of water (Tubig)
    /// 4. Auto-Cook safely on its own timer (NEVER burns or catches fire!) while freeing the player to prep viands
    /// After harvesting cooked Kanin, the inner pot becomes DirtyPot and must be washed at the Lababo Sink before reuse.
    /// </summary>
    [DisallowMultipleComponent]
    public class RiceCookerStation : MonoBehaviour
    {
        [Header("Station Tuning")]
        [SerializeField] private int requiredWaterCups = 2;
        [SerializeField] private float autoCookDurationSeconds = 7.5f;

        [Header("UI References")]
        [SerializeField] private Image stationHighlightBorder;
        [SerializeField] private Image cookerVisualImage;
        [SerializeField] private Image[] stepIndicatorDots; // 0=Bigas, 1=Hugas, 2=Tubig, 3=Cook
        [SerializeField] private Image cookProgressFill;
        [SerializeField] private TMP_Text stateBadgeText;
        [SerializeField] private TMP_Text statusDetailText;
        [SerializeField] private Button primaryActionButton;
        [SerializeField] private Image primaryActionButtonImage;
        [SerializeField] private TMP_Text primaryActionButtonLabel;

        [Header("Swappable Placeholder Sprites (Replace with Official 2D Art Anytime)")]
        [SerializeField] private Sprite spriteEmpty;
        [SerializeField] private Sprite spriteRinsing;
        [SerializeField] private Sprite spriteWaterAdded;
        [SerializeField] private Sprite spriteCooking;
        [SerializeField] private Sprite spriteDone;
        [SerializeField] private Sprite spriteDirtyPot;

        [Header("Linked Sink Station (For Rice Rinsing & Dirty Inner Pot Washing)")]
        [SerializeField] private DishwashingSinkStation dishwashingSink;

        private RiceCookerState currentState = RiceCookerState.Empty;
        private int waterCupsAdded;
        private float cookElapsed;
        private bool isForSinangagBase;
        private bool isRunning;
        private float pulseTimer;

        public RiceCookerState CurrentState => currentState;
        public int WaterCupsAdded => waterCupsAdded;
        public int RequiredWaterCups => GameProgressionManager.HasInstance
            ? GameProgressionManager.Instance.GetRiceCookerRequiredWaterCups()
            : requiredWaterCups;
        public float EffectiveAutoCookDuration => Mathf.Max(1.5f, autoCookDurationSeconds * (GameProgressionManager.HasInstance
            ? GameProgressionManager.Instance.GetRiceCookerDurationMultiplier()
            : 1f));
        public bool IsCooking => currentState == RiceCookerState.Cooking;
        public bool IsKaninReady => currentState == RiceCookerState.Done;
        public bool IsPotDirty => currentState == RiceCookerState.DirtyPot;
        public RectTransform PrimaryActionButtonRect => primaryActionButton != null ? primaryActionButton.transform as RectTransform : null;

        public event Action OnKaninCookedReady;
        public event Action OnKaninHarvested;
        public event Action OnStateChanged;

        private void Awake()
        {
            if (primaryActionButton != null)
            {
                primaryActionButton.onClick.AddListener(HandlePrimaryButtonClicked);
            }
            if (dishwashingSink != null)
            {
                dishwashingSink.OnCookwareCleaned += HandleSinkCookwareCleaned;
            }
        }

        private void OnDestroy()
        {
            if (dishwashingSink != null)
            {
                dishwashingSink.OnCookwareCleaned -= HandleSinkCookwareCleaned;
            }
        }

        public void ResetForShift(bool usedAsSinangagBase)
        {
            isForSinangagBase = usedAsSinangagBase;
            isRunning = true;
            currentState = RiceCookerState.Empty;
            waterCupsAdded = 0;
            cookElapsed = 0f;
            RefreshVisuals();
            OnStateChanged?.Invoke();
        }

        public void StopStation()
        {
            isRunning = false;
            if (stationHighlightBorder != null) stationHighlightBorder.enabled = false;
        }

        private void Update()
        {
            if (!isRunning || Time.timeScale <= 0f) return;

            // Safe Auto-Cook Timer: runs independently while player preps viands, NEVER burns or catches fire!
            if (currentState == RiceCookerState.Cooking)
            {
                float targetDur = EffectiveAutoCookDuration;
                cookElapsed += Time.deltaTime;
                float ratio = Mathf.Clamp01(cookElapsed / targetDur);
                if (cookProgressFill != null) cookProgressFill.fillAmount = ratio;

                // Lively steaming simmer bob & gentle lid rock while auto-cooking!
                if (cookerVisualImage != null)
                {
                    float bob = 1f + Mathf.Sin(Time.time * 8.5f) * 0.045f;
                    float tilt = Mathf.Sin(Time.time * 11f) * 3.2f;
                    cookerVisualImage.transform.localScale = new Vector3(bob, 2f - bob, 1f);
                    cookerVisualImage.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
                }

                int secsLeft = Mathf.CeilToInt(Mathf.Max(0f, targetDur - cookElapsed));
                if (statusDetailText != null)
                {
                    statusDetailText.text = $"<color=#FDE047>Auto-Cooking Safely ({secsLeft}s)</color>\nPrep your viands while waiting!";
                }

                if (cookElapsed >= targetDur)
                {
                    currentState = RiceCookerState.Done;
                    if (cookerVisualImage != null)
                    {
                        cookerVisualImage.transform.localRotation = Quaternion.identity;
                        KarinderyaUIJuice.PunchScale(this, cookerVisualImage.transform, 0.22f, 0.30f);
                        KarinderyaUIJuice.SpawnFloatingFeedback(this, cookerVisualImage.transform, "KANIN READY!", new Color(0.29f, 0.92f, 0.50f, 1f), 28f);
                    }
                    GameAudioManager.Instance?.PlayCooked();
                    RefreshVisuals();
                    OnKaninCookedReady?.Invoke();
                    OnStateChanged?.Invoke();
                }
            }
            else if (currentState == RiceCookerState.Done && cookerVisualImage != null)
            {
                // Celebratory gentle bounce while cooked Kanin is ready to harvest
                float s = 1f + Mathf.Sin(Time.time * 5.2f) * 0.04f;
                cookerVisualImage.transform.localScale = new Vector3(s, s, 1f);
                cookerVisualImage.transform.localRotation = Quaternion.identity;
            }
            else if (cookerVisualImage != null)
            {
                cookerVisualImage.transform.localRotation = Quaternion.identity;
            }

            // Gentle highlight pulse whenever player action is needed on the Rice Cooker
            bool needsAttention = currentState == RiceCookerState.LoadedNeedsRinse ||
                                  currentState == RiceCookerState.RinsedNeedsWater ||
                                  currentState == RiceCookerState.WaterAdded ||
                                  currentState == RiceCookerState.Done;

            if (stationHighlightBorder != null)
            {
                stationHighlightBorder.enabled = needsAttention;
                if (needsAttention)
                {
                    pulseTimer += Time.deltaTime * 4.5f;
                    float a = Mathf.Lerp(0.42f, 1.0f, (Mathf.Sin(pulseTimer) + 1f) * 0.5f);
                    stationHighlightBorder.color = currentState == RiceCookerState.Done
                        ? new Color(0.28f, 0.92f, 0.52f, a)
                        : new Color(0.98f, 0.78f, 0.24f, a);
                }
            }
        }

        /// <summary>
        /// Step 1: Load raw Bigas into the clean removable Rice Cooker inner pot.
        /// Can be triggered either by tapping Bigas in the Filipino Pantry OR tapping Load Bigas on the Rice Cooker.
        /// </summary>
        public bool TryLoadRawBigas()
        {
            if (!isRunning) return false;

            if (currentState == RiceCookerState.DirtyPot)
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (statusDetailText != null)
                {
                    statusDetailText.text = "<color=#EF4444>Marumi ang Kaldero!</color>\nWash the dirty inner pot at the Sink first!";
                }
                return false;
            }

            if (currentState != RiceCookerState.Empty)
            {
                return false;
            }

            currentState = RiceCookerState.LoadedNeedsRinse;
            waterCupsAdded = 0;
            cookElapsed = 0f;
            GameAudioManager.Instance?.PlayTapPickup();
            if (cookerVisualImage != null)
            {
                KarinderyaUIJuice.PunchScale(this, cookerVisualImage.transform, 0.18f, 0.24f);
                KarinderyaUIJuice.SpawnFloatingFeedback(this, cookerVisualImage.transform, "Bigas Loaded!", new Color(0.98f, 0.90f, 0.56f, 1f), 26f);
            }
            RefreshVisuals();
            OnStateChanged?.Invoke();
            return true;
        }

        private void HandlePrimaryButtonClicked()
        {
            if (!isRunning) return;

            switch (currentState)
            {
                case RiceCookerState.Empty:
                    TryLoadRawBigas();
                    break;

                case RiceCookerState.LoadedNeedsRinse:
                    StartRinseAtSink();
                    break;

                case RiceCookerState.RinsedNeedsWater:
                    AddWaterCup();
                    break;

                case RiceCookerState.WaterAdded:
                    StartAutoCook();
                    break;

                case RiceCookerState.Done:
                    HarvestCookedKanin();
                    break;

                case RiceCookerState.DirtyPot:
                    SendDirtyInnerPotToSink();
                    break;
            }
        }

        /// <summary>Step 2: Send loaded inner pot to Lababo Sink to rinse Bigas (Hugasan).</summary>
        private void StartRinseAtSink()
        {
            if (dishwashingSink == null)
            {
                // Safe fallback if sink isn't wired
                CompleteRiceRinse();
                return;
            }

            if (dishwashingSink.IsBusy)
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (statusDetailText != null)
                {
                    statusDetailText.text = "<color=#FBBF24>Sink is busy!</color>\nFinish washing the dirty pan at Lababo first.";
                }
                return;
            }

            currentState = RiceCookerState.Rinsing;
            GameAudioManager.Instance?.PlayDrink();
            dishwashingSink.StartRiceRinse(CompleteRiceRinse);
            RefreshVisuals();
            OnStateChanged?.Invoke();
        }

        private void CompleteRiceRinse()
        {
            if (currentState != RiceCookerState.Rinsing) return;
            currentState = RiceCookerState.RinsedNeedsWater;
            waterCupsAdded = 0;
            GameAudioManager.Instance?.PlaySatisfied();
            RefreshVisuals();
            OnStateChanged?.Invoke();
        }

        /// <summary>Step 3: Insert rinsed inner pot & add required cups of water (Tubig).</summary>
        private void AddWaterCup()
        {
            int targetCups = RequiredWaterCups;
            waterCupsAdded = Mathf.Min(targetCups, waterCupsAdded + 1);
            GameAudioManager.Instance?.PlayDrink();
            if (cookerVisualImage != null)
            {
                KarinderyaUIJuice.PunchScale(this, cookerVisualImage.transform, 0.16f, 0.20f);
                KarinderyaUIJuice.SpawnFloatingFeedback(this, cookerVisualImage.transform, $"+Tubig ({waterCupsAdded}/{targetCups})", new Color(0.32f, 0.84f, 1f, 1f), 26f);
            }

            if (waterCupsAdded >= targetCups)
            {
                currentState = RiceCookerState.WaterAdded;
            }

            RefreshVisuals();
            OnStateChanged?.Invoke();
        }

        /// <summary>Step 4: Close lid and start safe auto-cook timer (never burns or catches fire).</summary>
        private void StartAutoCook()
        {
            currentState = RiceCookerState.Cooking;
            cookElapsed = 0f;
            GameAudioManager.Instance?.PlayClick(0.95f, 1.05f);
            if (cookerVisualImage != null)
            {
                KarinderyaUIJuice.PunchScale(this, cookerVisualImage.transform, 0.18f, 0.24f);
                KarinderyaUIJuice.SpawnFloatingFeedback(this, cookerVisualImage.transform, "Safe Auto-Cook!", new Color(0.99f, 0.85f, 0.30f, 1f), 26f);
            }
            RefreshVisuals();
            OnStateChanged?.Invoke();
        }

        /// <summary>Harvest cooked Plain Rice (Kanin) for Sinangag (Almusal) or Display Tray (Lunch/Dinner), leaving a Dirty Inner Pot.</summary>
        public bool HarvestCookedKanin()
        {
            if (currentState != RiceCookerState.Done) return false;

            currentState = RiceCookerState.DirtyPot;
            cookElapsed = 0f;
            waterCupsAdded = 0;
            GameAudioManager.Instance?.PlaySatisfied();
            RefreshVisuals();
            OnKaninHarvested?.Invoke();
            OnStateChanged?.Invoke();
            return true;
        }

        private void SendDirtyInnerPotToSink()
        {
            if (currentState != RiceCookerState.DirtyPot || dishwashingSink == null) return;

            if (dishwashingSink.IsBusy)
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (statusDetailText != null)
                {
                    statusDetailText.text = "<color=#FBBF24>Sink is busy!</color>\nFinish current sink task before washing inner pot.";
                }
                return;
            }

            GameAudioManager.Instance?.PlayTapPickup();
            dishwashingSink.LoadDirtyCookware(KarinderyaCookware.RiceCookerPot);
            RefreshVisuals();
            OnStateChanged?.Invoke();
        }

        private void HandleSinkCookwareCleaned(KarinderyaCookware cleanedWare)
        {
            if (cleanedWare != KarinderyaCookware.RiceCookerPot) return;
            currentState = RiceCookerState.Empty;
            waterCupsAdded = 0;
            cookElapsed = 0f;
            RefreshVisuals();
            OnStateChanged?.Invoke();
        }

        private void RefreshVisuals()
        {
            if (cookerVisualImage != null)
            {
                Sprite targetSprite = currentState switch
                {
                    RiceCookerState.Rinsing => spriteRinsing != null ? spriteRinsing : spriteEmpty,
                    RiceCookerState.RinsedNeedsWater => spriteWaterAdded != null ? spriteWaterAdded : spriteEmpty,
                    RiceCookerState.WaterAdded => spriteWaterAdded != null ? spriteWaterAdded : spriteEmpty,
                    RiceCookerState.Cooking => spriteCooking != null ? spriteCooking : spriteEmpty,
                    RiceCookerState.Done => spriteDone != null ? spriteDone : spriteEmpty,
                    RiceCookerState.DirtyPot => spriteDirtyPot != null ? spriteDirtyPot : spriteEmpty,
                    _ => spriteEmpty
                };
                if (targetSprite != null) cookerVisualImage.sprite = targetSprite;
                cookerVisualImage.color = currentState == RiceCookerState.DirtyPot
                    ? new Color(0.75f, 0.65f, 0.56f, 1f)
                    : Color.white;
            }

            // 4 Step Indicator Dots: 0=Bigas, 1=Hugas, 2=Tubig, 3=Auto-Cook
            int completedSteps = currentState switch
            {
                RiceCookerState.LoadedNeedsRinse => 1,
                RiceCookerState.Rinsing => 1,
                RiceCookerState.RinsedNeedsWater => 2,
                RiceCookerState.WaterAdded => 3,
                RiceCookerState.Cooking => 3,
                RiceCookerState.Done => 4,
                _ => 0
            };
            if (stepIndicatorDots != null)
            {
                for (int i = 0; i < stepIndicatorDots.Length; i++)
                {
                    if (stepIndicatorDots[i] == null) continue;
                    if (i < completedSteps) stepIndicatorDots[i].color = new Color(0.20f, 0.80f, 0.44f, 1f);
                    else if (i == completedSteps && currentState != RiceCookerState.DirtyPot) stepIndicatorDots[i].color = new Color(0.98f, 0.78f, 0.24f, 1f);
                    else stepIndicatorDots[i].color = new Color(0.28f, 0.24f, 0.22f, 0.85f);
                }
            }

            if (cookProgressFill != null)
            {
                cookProgressFill.fillAmount = currentState switch
                {
                    RiceCookerState.Done => 1f,
                    RiceCookerState.WaterAdded => 0.25f,
                    RiceCookerState.Cooking => Mathf.Clamp01(cookElapsed / EffectiveAutoCookDuration),
                    _ => 0f
                };
                cookProgressFill.color = currentState == RiceCookerState.Done
                    ? new Color(0.22f, 0.84f, 0.46f, 1f)
                    : new Color(0.96f, 0.74f, 0.20f, 1f);
            }

            bool sinkWashingInnerPot = currentState == RiceCookerState.DirtyPot &&
                                       dishwashingSink != null &&
                                       dishwashingSink.HasDirtyCookware &&
                                       dishwashingSink.CurrentCookware == KarinderyaCookware.RiceCookerPot;

            int reqCups = RequiredWaterCups;
            if (stateBadgeText != null)
            {
                stateBadgeText.text = currentState switch
                {
                    RiceCookerState.Empty => "<color=#CBD5E1>EMPTY (Clean Pot)</color>",
                    RiceCookerState.LoadedNeedsRinse => "<color=#38BDF8>STEP 2: RINSE RICE</color>",
                    RiceCookerState.Rinsing => "<color=#38BDF8>RINSING AT SINK...</color>",
                    RiceCookerState.RinsedNeedsWater => $"<color=#38BDF8>STEP 3: ADD TUBIG ({waterCupsAdded}/{reqCups})</color>",
                    RiceCookerState.WaterAdded => "<color=#4ADE80>STEP 4: READY TO COOK</color>",
                    RiceCookerState.Cooking => "<color=#FDE047>COOKING (SAFE AUTO)</color>",
                    RiceCookerState.Done => "<color=#4ADE80>DONE — KANIN READY!</color>",
                    RiceCookerState.DirtyPot => "<color=#FCA5A5>DIRTY POT (MARUMI)</color>",
                    _ => "RICE COOKER"
                };
            }

            if (statusDetailText != null && currentState != RiceCookerState.Cooking)
            {
                statusDetailText.text = currentState switch
                {
                    RiceCookerState.Empty => "Step 1: Tap Bigas (or button below) to load inner pot!",
                    RiceCookerState.LoadedNeedsRinse => "Step 2: Rinse Bigas (Hugasan) at the Lababo Sink!",
                    RiceCookerState.Rinsing => "Swirling water at Lababo... Tap Sink to finish rinsing!",
                    RiceCookerState.RinsedNeedsWater => $"Step 3: Pot inserted! Add {Mathf.Max(0, reqCups - waterCupsAdded)} more cup(s) of Tubig.",
                    RiceCookerState.WaterAdded => "Step 4: Close lid & press Start! Auto-cooks safely with no burning.",
                    RiceCookerState.Done => isForSinangagBase
                        ? "<color=#4ADE80>Kanin Ready!</color> Tap to use as Sinangag base!"
                        : "<color=#4ADE80>Kanin Ready!</color> Tap to move to Bandehado!",
                    RiceCookerState.DirtyPot => sinkWashingInnerPot
                        ? "<color=#38BDF8>Scrub the Rice Cooker pot at Lababo below!</color>"
                        : "<color=#FCA5A5>Inner pot is dirty!</color> Wash at Lababo before cooking more rice.",
                    _ => string.Empty
                };
            }

            if (primaryActionButton != null)
            {
                primaryActionButton.interactable = currentState != RiceCookerState.Rinsing &&
                                                   currentState != RiceCookerState.Cooking &&
                                                   !sinkWashingInnerPot;
            }

            if (primaryActionButtonImage != null)
            {
                primaryActionButtonImage.color = currentState switch
                {
                    RiceCookerState.Empty => new Color(0.84f, 0.56f, 0.18f, 1f),
                    RiceCookerState.LoadedNeedsRinse => new Color(0.14f, 0.58f, 0.86f, 1f),
                    RiceCookerState.RinsedNeedsWater => new Color(0.14f, 0.58f, 0.86f, 1f),
                    RiceCookerState.WaterAdded => new Color(0.16f, 0.68f, 0.36f, 1f),
                    RiceCookerState.Done => new Color(0.16f, 0.72f, 0.38f, 1f),
                    RiceCookerState.DirtyPot => new Color(0.64f, 0.28f, 0.20f, 1f),
                    _ => new Color(0.30f, 0.28f, 0.26f, 0.9f)
                };
            }

            if (primaryActionButtonLabel != null)
            {
                primaryActionButtonLabel.text = currentState switch
                {
                    RiceCookerState.Empty => "1. Load Bigas into Pot",
                    RiceCookerState.LoadedNeedsRinse => "2. Hugasan Bigas (Rinse at Sink)",
                    RiceCookerState.Rinsing => "Rinsing at Lababo...",
                    RiceCookerState.RinsedNeedsWater => $"3. Add Tubig ({waterCupsAdded}/{reqCups} Cup{(reqCups == 1 ? "" : "s")})",
                    RiceCookerState.WaterAdded => "4. Start Safe Auto-Cook ✓",
                    RiceCookerState.Cooking => "Auto-Cooking Safely...",
                    RiceCookerState.Done => isForSinangagBase ? "Use Kanin for Sinangag ✓" : "Transfer Kanin to Bandehado ✓",
                    RiceCookerState.DirtyPot => sinkWashingInnerPot ? "Washing at Lababo..." : "Wash Dirty Inner Pot at Sink",
                    _ => "Rice Cooker"
                };
            }
        }
    }
}
