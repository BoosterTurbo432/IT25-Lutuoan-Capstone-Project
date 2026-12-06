using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CookingSystem.KarinderyaMode
{
    /// <summary>
    /// Newbie-friendly Guided Tutorial for Two-Phase Karinderya Mode, bringing back the exact
    /// animated guideline hand cursor + tap ripple + curved Bezier drag trail + pulsing golden target highlight,
    /// paired with a compact, crystal-clear readable guide text box.
    /// Runs automatically on New Game (pausing the 3-minute countdown timers until each phase's first action finishes):
    /// - Kitchen Guide (Steps 1-5): Sangkap -> Hiwa (Safe Chop) -> Halo (Mix) -> Luto (Stove Safety) -> Hugas (Wash Dirty Pan)
    /// - Serving Guide (Step 6): Grab Plate (Plato) -> Scoop Dish -> Optional Kape/Juice -> Click/Drag Serving Tray to Customer!
    /// </summary>
    [DisallowMultipleComponent]
    public class KarinderyaGuidedTutorialController : MonoBehaviour
    {
        private enum CursorMotionMode
        {
            Hidden,
            Tap,
            Drag,
            HoverWait
        }

        private enum GuidePhaseMode
        {
            Inactive,
            KitchenGuide,
            ServingGuide
        }

        [Header("Compact Readable Guide Text Box")]
        [SerializeField] private GameObject guideBoxRoot;
        [SerializeField] private TMP_Text stepBadgeText;
        [SerializeField] private TMP_Text guideMessageText;
        [SerializeField] private Button skipGuideButton;

        [Header("Pulsing Golden Highlight Ring")]
        [SerializeField] private RectTransform highlightRingRect;
        [SerializeField] private Image highlightRingImage;

        [Header("Animated Guideline Hand Cursor (Same System as Legacy Tutorial)")]
        [SerializeField] private RectTransform cursorRoot;
        [SerializeField] private Image cursorImage;
        [SerializeField] private RectTransform cursorTapRing;
        [SerializeField] private Image cursorTapRingImage;
        [SerializeField] private RectTransform[] cursorTrailDots;

        [Header("Scene Controllers")]
        [SerializeField] private KarinderyaKitchenController kitchenController;
        [SerializeField] private DishwashingSinkStation dishwashingSink;
        [SerializeField] private KarinderyaServingController servingController;
        [SerializeField] private GameObject kitchenBannerToHide;
        [SerializeField] private GameObject servingBannerToHide;

        private GuidePhaseMode activeMode = GuidePhaseMode.Inactive;
        private bool isPausedByModal;
        private bool eventsBound;
        private string lastDisplayedBadge;

        public bool IsActive => activeMode != GuidePhaseMode.Inactive;
        public bool IsKitchenGuideActive => activeMode == GuidePhaseMode.KitchenGuide;
        public bool IsServingGuideActive => activeMode == GuidePhaseMode.ServingGuide;

        public event Action OnKitchenGuideFinished;
        public event Action OnServingGuideFinished;

        private void Awake()
        {
            if (skipGuideButton != null)
            {
                skipGuideButton.onClick.AddListener(SkipTutorialEntirely);
            }
            HideAllVisuals();
        }

        private void OnDisable()
        {
            UnbindEvents();
        }

        public void SetModalPaused(bool paused)
        {
            isPausedByModal = paused;
            if (paused)
            {
                if (highlightRingRect != null) highlightRingRect.gameObject.SetActive(false);
                SetCursorVisible(false);
            }
        }

        public void BeginKitchenGuide()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            isPausedByModal = false;
            lastDisplayedBadge = string.Empty;
            BindEvents();
            activeMode = GuidePhaseMode.KitchenGuide;
            if (guideBoxRoot != null)
            {
                guideBoxRoot.SetActive(true);
                KarinderyaUIJuice.PopInScale(this, guideBoxRoot.transform, 0.72f, 1.06f, 0.24f);
            }
            if (kitchenBannerToHide != null) kitchenBannerToHide.SetActive(false);
            if (servingBannerToHide != null) servingBannerToHide.SetActive(true);
        }

        public void BeginServingGuide()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            isPausedByModal = false;
            lastDisplayedBadge = string.Empty;
            BindEvents();
            activeMode = GuidePhaseMode.ServingGuide;
            if (servingController != null) servingController.IsPausedForTutorial = true;
            if (guideBoxRoot != null)
            {
                guideBoxRoot.SetActive(true);
                KarinderyaUIJuice.PopInScale(this, guideBoxRoot.transform, 0.72f, 1.06f, 0.24f);
            }
            if (kitchenBannerToHide != null) kitchenBannerToHide.SetActive(true);
            if (servingBannerToHide != null) servingBannerToHide.SetActive(false);
        }

        public void StopGuideSilent()
        {
            activeMode = GuidePhaseMode.Inactive;
            if (servingController != null) servingController.IsPausedForTutorial = false;
            HideAllVisuals();
        }

        public void SkipTutorialEntirely()
        {
            GuidePhaseMode prev = activeMode;
            activeMode = GuidePhaseMode.Inactive;
            if (servingController != null) servingController.IsPausedForTutorial = false;
            HideAllVisuals();

            GameProgressionManager.EnsureCreated()?.MarkNewGameTutorialCompleted();

            if (prev == GuidePhaseMode.KitchenGuide) OnKitchenGuideFinished?.Invoke();
            else if (prev == GuidePhaseMode.ServingGuide) OnServingGuideFinished?.Invoke();
        }

        private void BindEvents()
        {
            if (eventsBound) return;
            eventsBound = true;
            if (kitchenController != null) kitchenController.OnCookwareWashedClean += HandleFirstPanWashed;
            if (servingController != null) servingController.OnAnyCustomerServed += HandleFirstCustomerServed;
        }

        private void UnbindEvents()
        {
            if (!eventsBound) return;
            eventsBound = false;
            if (kitchenController != null) kitchenController.OnCookwareWashedClean -= HandleFirstPanWashed;
            if (servingController != null) servingController.OnAnyCustomerServed -= HandleFirstCustomerServed;
        }

        private void HandleFirstPanWashed()
        {
            if (activeMode != GuidePhaseMode.KitchenGuide) return;
            activeMode = GuidePhaseMode.Inactive;
            HideAllVisuals();
            OnKitchenGuideFinished?.Invoke();
        }

        private void HandleFirstCustomerServed()
        {
            if (activeMode != GuidePhaseMode.ServingGuide) return;
            activeMode = GuidePhaseMode.Inactive;
            if (servingController != null) servingController.IsPausedForTutorial = false;
            HideAllVisuals();
            GameProgressionManager.EnsureCreated()?.MarkNewGameTutorialCompleted();
            OnServingGuideFinished?.Invoke();
        }

        private void Update()
        {
            if (activeMode == GuidePhaseMode.Inactive || isPausedByModal) return;

            ResolveActiveStep(
                out string badge,
                out string message,
                out CursorMotionMode motionMode,
                out RectTransform highlightTarget,
                out RectTransform fromRect,
                out RectTransform toRect);

            if (stepBadgeText != null && stepBadgeText.text != badge)
            {
                stepBadgeText.text = badge;
                if (badge != lastDisplayedBadge)
                {
                    lastDisplayedBadge = badge;
                    if (guideBoxRoot != null) KarinderyaUIJuice.PunchScale(this, guideBoxRoot.transform, 0.05f, 0.18f);
                }
            }
            if (guideMessageText != null && guideMessageText.text != message) guideMessageText.text = message;

            UpdateHighlightFrame(highlightTarget);
            UpdateGuidelineCursor(motionMode, fromRect, toRect);
        }

        private void ResolveActiveStep(
            out string badge,
            out string message,
            out CursorMotionMode motionMode,
            out RectTransform highlightTarget,
            out RectTransform fromRect,
            out RectTransform toRect)
        {
            badge = "Guide (Timer Paused)";
            message = string.Empty;
            motionMode = CursorMotionMode.Hidden;
            highlightTarget = null;
            fromRect = null;
            toRect = null;

            if (activeMode == GuidePhaseMode.KitchenGuide && kitchenController != null)
            {
                ResolveKitchenStep(out badge, out message, out motionMode, out highlightTarget, out fromRect, out toRect);
                return;
            }

            if (activeMode == GuidePhaseMode.ServingGuide && servingController != null)
            {
                ResolveServingStep(out badge, out message, out motionMode, out highlightTarget, out fromRect, out toRect);
            }
        }

        private void ResolveKitchenStep(
            out string badge,
            out string message,
            out CursorMotionMode motionMode,
            out RectTransform highlightTarget,
            out RectTransform fromRect,
            out RectTransform toRect)
        {
            string dishName = string.IsNullOrEmpty(kitchenController.ActiveDishDisplayName)
                ? "your first dish"
                : kitchenController.ActiveDishDisplayName;

            int code = kitchenController.CurrentStepCode;
            toRect = null;

            // Dedicated 4-Step Rice Cooker Guide (Almusal Kanin -> Sinangag base!)
            RiceCookerStation cooker = kitchenController.RiceCooker;
            if (cooker != null && kitchenController.CurrentDishNeedsCookedKanin)
            {
                RiceCookerState rcState = cooker.CurrentState;
                if (rcState == RiceCookerState.Empty)
                {
                    badge = "Rice Cooker 1/4 • Load Bigas (Timer Paused)";
                    RectTransform bigasBtn = kitchenController.GetPantryRectForIngredient(FilipinoIngredientId.Bigas) ?? cooker.PrimaryActionButtonRect;
                    message = "Raw rice isn't chopped! Tap <b>Bigas</b> in the pantry to load it into the Rice Cooker pot.";
                    motionMode = CursorMotionMode.Tap;
                    highlightTarget = bigasBtn;
                    fromRect = bigasBtn;
                    return;
                }
                if (rcState == RiceCookerState.LoadedNeedsRinse)
                {
                    badge = "Rice Cooker 2/4 • Rinse Rice (Timer Paused)";
                    RectTransform btn = cooker.PrimaryActionButtonRect;
                    message = "Tap <b>2. Hugasan Bigas</b> to rinse the raw rice cleanly at the Lababo Sink!";
                    motionMode = CursorMotionMode.Tap;
                    highlightTarget = btn;
                    fromRect = btn;
                    return;
                }
                if (rcState == RiceCookerState.Rinsing)
                {
                    badge = "Rice Cooker 2/4 • Rinse at Sink (Timer Paused)";
                    RectTransform sinkBtn = dishwashingSink != null ? dishwashingSink.ScrubButtonRect : kitchenController.SinkStationRect;
                    message = "Tap <b>Hugasan! Rinse Bigas</b> (or swirl the sink) until the rice is rinsed clean!";
                    motionMode = CursorMotionMode.Tap;
                    highlightTarget = sinkBtn;
                    fromRect = sinkBtn;
                    return;
                }
                if (rcState == RiceCookerState.RinsedNeedsWater)
                {
                    badge = "Rice Cooker 3/4 • Add Tubig (Timer Paused)";
                    RectTransform btn = cooker.PrimaryActionButtonRect;
                    message = $"Pot is inside the cooker! Tap <b>Add Tubig ({cooker.WaterCupsAdded}/{cooker.RequiredWaterCups})</b> to add water.";
                    motionMode = CursorMotionMode.Tap;
                    highlightTarget = btn;
                    fromRect = btn;
                    return;
                }
                if (rcState == RiceCookerState.WaterAdded)
                {
                    badge = "Rice Cooker 4/4 • Safe Auto-Cook (Timer Paused)";
                    RectTransform btn = cooker.PrimaryActionButtonRect;
                    message = "Tap <b>Start Safe Auto-Cook</b>! Rice cooks safely with NO burning while you prep Bawang & Toyo!";
                    motionMode = CursorMotionMode.Tap;
                    highlightTarget = btn;
                    fromRect = btn;
                    return;
                }
                if (rcState == RiceCookerState.Done && code >= 3)
                {
                    badge = "Rice Cooker Done! • Use Kanin (Timer Paused)";
                    RectTransform btn = cooker.PrimaryActionButtonRect;
                    message = "Kanin is cooked! Tap <b>Use Kanin for Sinangag</b> to combine it with your prepped Bawang & Toyo!";
                    motionMode = CursorMotionMode.Tap;
                    highlightTarget = btn;
                    fromRect = btn;
                    return;
                }
                if (rcState == RiceCookerState.Cooking && code == 3)
                {
                    badge = "Rice Cooker • Auto-Cooking (Timer Paused)";
                    RectTransform btn = cooker.PrimaryActionButtonRect;
                    message = "Great multitasking! Wait a moment for the Rice Cooker to finish cooking your Kanin.";
                    motionMode = CursorMotionMode.HoverWait;
                    highlightTarget = btn;
                    fromRect = btn;
                    return;
                }
            }

            switch (code)
            {
                case 0: // SelectIngredients
                {
                    badge = "Step 1/6 • Add Ingredients (Timer Paused)";
                    RectTransform nextIng = kitchenController.GetNextNeededIngredientRect(out string ingName);
                    string targetLabel = string.IsNullOrEmpty(ingName) ? "the glowing ingredient" : ingName;
                    message = $"Tap <b>{targetLabel}</b> in the Filipino Pantry to add it for {dishName}!";
                    motionMode = nextIng != null ? CursorMotionMode.Tap : CursorMotionMode.Hidden;
                    highlightTarget = nextIng;
                    fromRect = nextIng;
                    return;
                }
                case 1: // ChopWithSafety
                {
                    badge = "Step 2/6 • Safe Chopping (Timer Paused)";
                    RectTransform chopBtn = kitchenController.PrepActionButtonRect;
                    if (kitchenController.IsKnifeHazardActive)
                    {
                        message = "<color=#FCA5A5>WAIT! Red Blade Guard is active — pause until it turns GREEN to avoid cuts!</color>";
                        motionMode = CursorMotionMode.HoverWait;
                    }
                    else
                    {
                        message = "Tap <b>HIWA! Chop</b> when the white bar crosses the green safe zone!";
                        motionMode = CursorMotionMode.Tap;
                    }
                    highlightTarget = chopBtn;
                    fromRect = chopBtn;
                    return;
                }
                case 2: // MixIngredients
                {
                    badge = "Step 3/6 • Mix & Season (Timer Paused)";
                    RectTransform mixBtn = kitchenController.PrepActionButtonRect;
                    message = $"Tap <b>HALO! Mix</b> 3 times to mix all your {dishName} ingredients!";
                    motionMode = CursorMotionMode.Tap;
                    highlightTarget = mixBtn;
                    fromRect = mixBtn;
                    return;
                }
                case 3: // ReadyToCook
                {
                    badge = "Step 4/6 • Cook on Stove (Timer Paused)";
                    RectTransform cookBtn = kitchenController.StartCookButtonRect;
                    message = $"Tap <b>Lutuin</b> to start cooking {dishName} in your clean Kawali!";
                    motionMode = CursorMotionMode.Tap;
                    highlightTarget = cookBtn;
                    fromRect = cookBtn;
                    return;
                }
                case 4: // CookingOnStove
                {
                    badge = "Step 4/6 • Stove Safety (Timer Paused)";
                    if (kitchenController.IsStoveOnFire)
                    {
                        RectTransform extBtn = kitchenController.FireExtinguisherButtonRect;
                        message = "<color=#FCA5A5>Fire! Tap <b>USE FIRE EXTINGUISHER</b> right away to put out the flames!</color>";
                        motionMode = CursorMotionMode.Tap;
                        highlightTarget = extBtn;
                        fromRect = extBtn;
                    }
                    else if (kitchenController.IsHeatWarningActive)
                    {
                        RectTransform heatBtn = kitchenController.LowerHeatButtonRect;
                        message = "<color=#FDE047>Stove is getting hot! Tap <b>HINAAN ANG APOY</b> to lower the flame safely!</color>";
                        motionMode = CursorMotionMode.Tap;
                        highlightTarget = heatBtn;
                        fromRect = heatBtn;
                    }
                    else
                    {
                        RectTransform ware = kitchenController.StoveCookwareRect;
                        message = "Wait for the green cook bar to fill! Watch the heat meter just in case.";
                        motionMode = CursorMotionMode.HoverWait;
                        highlightTarget = ware;
                        fromRect = ware;
                    }
                    return;
                }
                case 5: // TransferToDisplay
                {
                    badge = "Step 4/6 • Dish Cooked! (Timer Paused)";
                    RectTransform transferBtn = kitchenController.StartCookButtonRect;
                    message = $"Awesome! Tap <b>Ilagay sa Bandehado</b> to place hot {dishName} onto the serving tray!";
                    motionMode = CursorMotionMode.Tap;
                    highlightTarget = transferBtn;
                    fromRect = transferBtn;
                    return;
                }
                case 6: // WashDirtyCookware
                {
                    badge = "Step 5/6 • Wash Dirty Pan (Timer Paused)";
                    if (!kitchenController.IsSinkHoldingDirtyCookware)
                    {
                        RectTransform sendBtn = kitchenController.SendToSinkButtonRect;
                        message = "Used pans turn dirty! Tap <b>Send Dirty Pan to Sink</b> to wash it before the next dish.";
                        motionMode = CursorMotionMode.Tap;
                        highlightTarget = sendBtn;
                        fromRect = sendBtn;
                    }
                    else
                    {
                        RectTransform scrubBtn = dishwashingSink != null ? dishwashingSink.ScrubButtonRect : kitchenController.SinkStationRect;
                        message = "Tap <b>Kuskos! Scrub Pan</b> (or rub the sink) until 100% clean — then the shift timer begins!";
                        motionMode = CursorMotionMode.Tap;
                        highlightTarget = scrubBtn;
                        fromRect = scrubBtn;
                    }
                    return;
                }
                default:
                {
                    badge = "Kitchen Guide Complete!";
                    message = "Great job! Continue preparing the rest of your shift menu.";
                    motionMode = CursorMotionMode.Hidden;
                    highlightTarget = null;
                    fromRect = null;
                    return;
                }
            }
        }

        private void ResolveServingStep(
            out string badge,
            out string message,
            out CursorMotionMode motionMode,
            out RectTransform highlightTarget,
            out RectTransform fromRect,
            out RectTransform toRect)
        {
            badge = "Step 6/6 • Serve Customer (Timer Paused)";
            ServingTrayAssemblyStation tray = servingController.TrayAssembly;
            KarinderyaCustomerSeat seat = servingController.GetFirstOccupiedSeat();
            toRect = null;

            if (tray == null || seat == null)
            {
                message = "Waiting for your first customer to arrive at the karinderya counter...";
                motionMode = CursorMotionMode.Hidden;
                highlightTarget = null;
                fromRect = null;
                return;
            }

            // 1. If the assembled Serving Tray ALREADY matches the customer's exact order -> Drag/Click to Serve!
            if (seat.DoesTrayMatchOrder(tray))
            {
                RectTransform trayRect = tray.DraggableTrayRect;
                RectTransform seatRect = seat.transform as RectTransform;
                message = "Order complete! <b>Click or Drag your Serving Tray</b> onto the glowing Customer to serve!";
                motionMode = CursorMotionMode.Drag;
                highlightTarget = seatRect;
                fromRect = trayRect;
                toRect = seatRect;
                return;
            }

            // 2. Check if the player accidentally added a wrong dish or wrong drink -> gently guide to Clear Tray
            if (HasUnwantedItemsOnTray(tray, seat))
            {
                RectTransform clearBtn = tray.ClearTrayButtonRect;
                message = "Oops, that doesn't match the customer's order! Tap <b>Clear Tray</b> to start fresh.";
                motionMode = CursorMotionMode.Tap;
                highlightTarget = clearBtn;
                fromRect = clearBtn;
                return;
            }

            // 3. If customer ordered food and no plate is placed yet -> Tap Grab Plate (Plato)!
            if (seat.OrderedDishes.Count > 0 && !tray.HasPlate)
            {
                RectTransform plateBtn = tray.GrabPlateButtonRect;
                message = "First, tap <b>+ Kunin ang Plato (Plate)</b> to place a clean plate on your Serving Tray!";
                motionMode = CursorMotionMode.Tap;
                highlightTarget = plateBtn;
                fromRect = plateBtn;
                return;
            }

            // 4. Find the next missing dish from Customer 1's order -> Tap that Bandehado Display Tray!
            KarinderyaRecipeEntry nextMissingDish = FindNextMissingDish(tray, seat);
            if (nextMissingDish != null)
            {
                RectTransform dishBtn = servingController.GetDisplayTrayRectForRecipe(nextMissingDish.recipeId);
                message = $"Tap <b>{nextMissingDish.dishName}</b> in the warm Display Trays to scoop it onto your plate!";
                motionMode = CursorMotionMode.Tap;
                highlightTarget = dishBtn;
                fromRect = dishBtn;
                return;
            }

            // 5. If Customer 1 ordered a drink (like Kape!) and tray doesn't have it yet -> Tap Drink Dispenser!
            if (seat.OrderedDrink != KarinderyaDrinkId.None && tray.StagedDrink == KarinderyaDrinkId.None)
            {
                RectTransform drinkBtn = servingController.GetDrinkButtonRect(seat.OrderedDrink);
                string drinkName = KarinderyaRecipeCatalog.GetDrinkDisplayName(seat.OrderedDrink);
                message = $"Tap <b>{drinkName}</b> on the Drink Dispenser to add a drink to your Serving Tray!";
                motionMode = CursorMotionMode.Tap;
                highlightTarget = drinkBtn;
                fromRect = drinkBtn;
                return;
            }

            message = "Assemble the customer's order on your Serving Tray and click or drag it to serve!";
            motionMode = CursorMotionMode.Hidden;
            highlightTarget = null;
            fromRect = null;
        }

        private static KarinderyaRecipeEntry FindNextMissingDish(ServingTrayAssemblyStation tray, KarinderyaCustomerSeat seat)
        {
            var platedCounts = new Dictionary<string, int>();
            for (int i = 0; i < tray.PlatedDishes.Count; i++)
            {
                string id = tray.PlatedDishes[i].recipeId;
                platedCounts[id] = platedCounts.TryGetValue(id, out int c) ? c + 1 : 1;
            }

            for (int i = 0; i < seat.OrderedDishes.Count; i++)
            {
                KarinderyaRecipeEntry req = seat.OrderedDishes[i];
                if (platedCounts.TryGetValue(req.recipeId, out int have) && have > 0)
                {
                    platedCounts[req.recipeId] = have - 1;
                }
                else
                {
                    return req;
                }
            }
            return null;
        }

        private static bool HasUnwantedItemsOnTray(ServingTrayAssemblyStation tray, KarinderyaCustomerSeat seat)
        {
            if (tray.StagedDrink != KarinderyaDrinkId.None && tray.StagedDrink != seat.OrderedDrink)
            {
                return true;
            }

            var reqCounts = new Dictionary<string, int>();
            for (int i = 0; i < seat.OrderedDishes.Count; i++)
            {
                string id = seat.OrderedDishes[i].recipeId;
                reqCounts[id] = reqCounts.TryGetValue(id, out int c) ? c + 1 : 1;
            }

            for (int i = 0; i < tray.PlatedDishes.Count; i++)
            {
                string id = tray.PlatedDishes[i].recipeId;
                if (!reqCounts.TryGetValue(id, out int rem) || rem <= 0) return true;
                reqCounts[id] = rem - 1;
            }
            return false;
        }

        #region Animated Guideline Hand Cursor & Highlight Ring (Preserved from GuidedTutorialController)

        private void HideAllVisuals()
        {
            if (guideBoxRoot != null) guideBoxRoot.SetActive(false);
            if (highlightRingRect != null) highlightRingRect.gameObject.SetActive(false);
            if (kitchenBannerToHide != null) kitchenBannerToHide.SetActive(true);
            if (servingBannerToHide != null) servingBannerToHide.SetActive(true);
            SetCursorVisible(false);
        }

        private void SetCursorVisible(bool visible)
        {
            if (cursorRoot != null) cursorRoot.gameObject.SetActive(visible);
            if (cursorTapRing != null && !visible) cursorTapRing.gameObject.SetActive(false);
            if (!visible) HideTrailDots();
        }

        private void UpdateHighlightFrame(RectTransform target)
        {
            if (highlightRingRect == null) return;
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                highlightRingRect.gameObject.SetActive(false);
                return;
            }

            highlightRingRect.gameObject.SetActive(true);
            Transform ringParent = highlightRingRect.parent;
            if (ringParent != null)
            {
                Vector3[] corners = new Vector3[4];
                target.GetWorldCorners(corners);

                Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 max = new Vector2(float.MinValue, float.MinValue);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 local = ringParent.InverseTransformPoint(corners[i]);
                    min.x = Mathf.Min(min.x, local.x);
                    min.y = Mathf.Min(min.y, local.y);
                    max.x = Mathf.Max(max.x, local.x);
                    max.y = Mathf.Max(max.y, local.y);
                }

                float pulseExpand = 6f + 6f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f));
                highlightRingRect.anchoredPosition = (min + max) * 0.5f;
                highlightRingRect.sizeDelta = new Vector2((max.x - min.x) + pulseExpand * 2f, (max.y - min.y) + pulseExpand * 2f);
            }

            if (highlightRingImage != null)
            {
                highlightRingImage.color = new Color(0.99f, 0.85f, 0.22f, 0.22f + 0.18f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f)));
            }
        }

        private void UpdateGuidelineCursor(CursorMotionMode mode, RectTransform fromRect, RectTransform toRect)
        {
            if (cursorRoot == null) return;
            if (mode == CursorMotionMode.Hidden || fromRect == null || !fromRect.gameObject.activeInHierarchy)
            {
                SetCursorVisible(false);
                return;
            }

            Transform cursorParent = cursorRoot.parent;
            if (cursorParent == null) return;

            cursorRoot.gameObject.SetActive(true);
            Vector2 startPt = GetLocalCenter(fromRect, cursorParent);

            if (mode == CursorMotionMode.Drag && toRect != null && toRect.gameObject.activeInHierarchy)
            {
                Vector2 endPt = GetLocalCenter(toRect, cursorParent);
                AnimateDragCursor(startPt, endPt);
            }
            else if (mode == CursorMotionMode.Tap)
            {
                HideTrailDots();
                AnimateTapCursor(startPt);
            }
            else
            {
                HideTrailDots();
                AnimateHoverWaitCursor(startPt);
            }
        }

        private void AnimateDragCursor(Vector2 startPt, Vector2 endPt)
        {
            const float cycleDur = 1.95f;
            float phase = (Time.unscaledTime % cycleDur) / cycleDur;

            Vector2 midControl = (startPt + endPt) * 0.5f + new Vector2(0f, 54f);
            Vector2 pos;
            float scale = 1f;
            float alpha = 1f;
            float tiltZ = 0f;

            if (phase < 0.18f)
            {
                float t = phase / 0.18f;
                pos = startPt;
                scale = Mathf.Lerp(1.06f, 0.86f, t);
                tiltZ = Mathf.Lerp(4f, -10f, t);
                UpdateTapRing(startPt, t, 0.85f);
            }
            else if (phase < 0.74f)
            {
                float t = Mathf.SmoothStep(0f, 1f, (phase - 0.18f) / 0.56f);
                pos = EvalQuadraticBezier(startPt, midControl, endPt, t);
                scale = 0.88f;
                tiltZ = -10f;
                if (cursorTapRing != null) cursorTapRing.gameObject.SetActive(false);
            }
            else if (phase < 0.90f)
            {
                float t = (phase - 0.74f) / 0.16f;
                pos = endPt;
                scale = Mathf.Lerp(0.88f, 1.04f, t);
                tiltZ = Mathf.Lerp(-10f, 4f, t);
                UpdateTapRing(endPt, t, 0.9f);
            }
            else
            {
                float t = (phase - 0.90f) / 0.10f;
                pos = endPt;
                alpha = Mathf.Lerp(1f, 0f, t);
                if (cursorTapRing != null) cursorTapRing.gameObject.SetActive(false);
            }

            cursorRoot.anchoredPosition = pos + new Vector2(18f, -26f);
            cursorRoot.localScale = new Vector3(scale, scale, 1f);
            cursorRoot.localRotation = Quaternion.Euler(0f, 0f, tiltZ);
            if (cursorImage != null) cursorImage.color = new Color(1f, 1f, 1f, alpha);

            if (cursorTrailDots != null)
            {
                for (int i = 0; i < cursorTrailDots.Length; i++)
                {
                    RectTransform dot = cursorTrailDots[i];
                    if (dot == null) continue;
                    float frac = (i + 1f) / (cursorTrailDots.Length + 1f);
                    dot.gameObject.SetActive(true);
                    dot.anchoredPosition = EvalQuadraticBezier(startPt, midControl, endPt, frac);
                    float pulse = 0.35f + 0.55f * Mathf.Clamp01(Mathf.Sin((Time.unscaledTime * 5f) - frac * 3.2f) * 0.5f + 0.5f);
                    Image dotImg = dot.GetComponent<Image>();
                    if (dotImg != null) dotImg.color = new Color(0.99f, 0.88f, 0.28f, pulse);
                }
            }
        }

        private void AnimateTapCursor(Vector2 targetPt)
        {
            const float cycleDur = 0.95f;
            float phase = (Time.unscaledTime % cycleDur) / cycleDur;

            float pressT = phase < 0.35f ? (phase / 0.35f) : (1f - Mathf.Clamp01((phase - 0.35f) / 0.45f));
            float scale = Mathf.Lerp(1.04f, 0.82f, pressT);
            float liftY = Mathf.Lerp(10f, 0f, pressT);
            float tiltZ = Mathf.Lerp(6f, -12f, pressT);

            cursorRoot.anchoredPosition = targetPt + new Vector2(18f, -26f + liftY);
            cursorRoot.localScale = new Vector3(scale, scale, 1f);
            cursorRoot.localRotation = Quaternion.Euler(0f, 0f, tiltZ);
            if (cursorImage != null) cursorImage.color = Color.white;

            if (phase >= 0.25f && phase <= 0.88f)
            {
                float ringT = (phase - 0.25f) / 0.63f;
                UpdateTapRing(targetPt, ringT, 0.95f);
            }
            else if (cursorTapRing != null)
            {
                cursorTapRing.gameObject.SetActive(false);
            }
        }

        private void AnimateHoverWaitCursor(Vector2 targetPt)
        {
            float bob = Mathf.Sin(Time.unscaledTime * 4.5f) * 8f;
            cursorRoot.anchoredPosition = targetPt + new Vector2(36f, -24f + bob);
            cursorRoot.localScale = Vector3.one * 0.95f;
            cursorRoot.localRotation = Quaternion.Euler(0f, 0f, 6f);
            if (cursorImage != null) cursorImage.color = new Color(1f, 1f, 1f, 0.88f);
            if (cursorTapRing != null) cursorTapRing.gameObject.SetActive(false);
        }

        private void UpdateTapRing(Vector2 centerPt, float progress01, float maxAlpha)
        {
            if (cursorTapRing == null) return;
            cursorTapRing.gameObject.SetActive(true);
            cursorTapRing.anchoredPosition = centerPt;
            float s = Mathf.Lerp(0.45f, 1.35f, progress01);
            cursorTapRing.localScale = new Vector3(s, s, 1f);
            if (cursorTapRingImage != null)
            {
                cursorTapRingImage.color = new Color(1f, 0.90f, 0.28f, (1f - progress01) * maxAlpha);
            }
        }

        private void HideTrailDots()
        {
            if (cursorTrailDots == null) return;
            for (int i = 0; i < cursorTrailDots.Length; i++)
            {
                if (cursorTrailDots[i] != null) cursorTrailDots[i].gameObject.SetActive(false);
            }
        }

        private static Vector2 EvalQuadraticBezier(Vector2 a, Vector2 control, Vector2 b, float t)
        {
            float u = 1f - t;
            return (u * u * a) + (2f * u * t * control) + (t * t * b);
        }

        private static Vector2 GetLocalCenter(RectTransform target, Transform relativeTo)
        {
            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector3 worldCenter = (corners[0] + corners[2]) * 0.5f;
            return relativeTo.InverseTransformPoint(worldCenter);
        }

        #endregion
    }
}
