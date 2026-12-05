using System;
using System.Collections.Generic;
using CookingSystem.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CookingSystem.KarinderyaMode
{
    /// <summary>
    /// New Serving Tray & Plate Assembly Station (Plato & Serving Tray) for Phase 2 Serving Mode.
    /// Players assemble a complete karinderya order (Clean Plate + 1-2 scooped dishes + optional Kape/Juice)
    /// and deliver it smoothly to a customer via click-to-serve OR drag-and-drop.
    /// </summary>
    [DisallowMultipleComponent]
    public class ServingTrayAssemblyStation : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public const int BaseMaxDishesOnPlate = 2;

        [Header("Assembly UI References")]
        [SerializeField] private RectTransform draggableTrayVisual;
        [SerializeField] private RectTransform dragOverlayLayer;
        [SerializeField] private CanvasGroup draggableCanvasGroup;
        [SerializeField] private Image plateIconImage;
        [SerializeField] private Image[] platedDishBadges;
        [SerializeField] private Image[] platedDishIcons;
        [SerializeField] private TMP_Text[] platedDishLabels;
        [SerializeField] private Image drinkCupBadgeImage;
        [SerializeField] private TMP_Text drinkBadgeLabel;
        [SerializeField] private Image secondDrinkCupBadgeImage;
        [SerializeField] private TMP_Text secondDrinkBadgeLabel;
        [SerializeField] private TMP_Text traySummaryText;
        [SerializeField] private Button grabPlateButton;
        [SerializeField] private Button clearTrayButton;

        [Header("2D Kitchen Drink & Trash Sprites")]
        [SerializeField] private Sprite kapeMugSprite;
        [SerializeField] private Sprite kalamansiCupSprite;
        [SerializeField] private Sprite berryCupSprite;
        [SerializeField] private Image clearTrashIconImage;
        [SerializeField] private Sprite trashClosedSprite;
        [SerializeField] private Sprite trashOpenSprite;

        private float trashOpenTimer;

        private readonly List<KarinderyaRecipeEntry> platedDishes = new List<KarinderyaRecipeEntry>();
        private readonly List<KarinderyaDrinkId> stagedDrinks = new List<KarinderyaDrinkId>();
        private bool hasPlate;

        private Canvas rootCanvas;
        private Transform originalParent;
        private Vector2 originalAnchoredPos;
        private bool isDragging;

        public int MaxDishesCapacity => GameProgressionManager.HasInstance
            ? GameProgressionManager.Instance.GetServingTrayDishCapacity()
            : BaseMaxDishesOnPlate;
        public int MaxDrinksCapacity => GameProgressionManager.HasInstance
            ? GameProgressionManager.Instance.GetServingTrayDrinkCapacity()
            : 1;
        public bool HasPlate => hasPlate;
        public IReadOnlyList<KarinderyaRecipeEntry> PlatedDishes => platedDishes;
        public IReadOnlyList<KarinderyaDrinkId> StagedDrinks => stagedDrinks;
        public KarinderyaDrinkId StagedDrink => stagedDrinks.Count > 0 ? stagedDrinks[0] : KarinderyaDrinkId.None;
        public bool CanAddDrink => stagedDrinks.Count < MaxDrinksCapacity;
        public bool HasAnyItem => platedDishes.Count > 0 || stagedDrinks.Count > 0;
        public RectTransform GrabPlateButtonRect => grabPlateButton != null ? grabPlateButton.transform as RectTransform : null;
        public RectTransform ClearTrayButtonRect => clearTrayButton != null ? clearTrayButton.transform as RectTransform : null;
        public RectTransform DraggableTrayRect => draggableTrayVisual;

        public event Action OnTrayContentsChanged;
        public event Action<int> OnTrayDiscardedWithItems;

        private void Awake()
        {
            if (grabPlateButton != null) grabPlateButton.onClick.AddListener(PlacePlateOnTray);
            if (clearTrayButton != null) clearTrayButton.onClick.AddListener(ClearTrayWithFeedback);

            if (draggableTrayVisual != null)
            {
                originalParent = draggableTrayVisual.parent;
                originalAnchoredPos = draggableTrayVisual.anchoredPosition;
            }
            Canvas c = GetComponentInParent<Canvas>();
            if (c != null) rootCanvas = c.rootCanvas;

            ClearTraySilent();
        }

        private void Update()
        {
            if (trashOpenTimer > 0f)
            {
                trashOpenTimer -= Time.unscaledDeltaTime;
                if (trashOpenTimer <= 0f && clearTrashIconImage != null && trashClosedSprite != null)
                {
                    clearTrashIconImage.sprite = trashClosedSprite;
                }
            }
        }

        public void PlacePlateOnTray()
        {
            if (hasPlate) return;
            hasPlate = true;
            GameAudioManager.Instance?.PlayTapPickup();
            RefreshVisuals();
            if (plateIconImage != null) KarinderyaUIJuice.PopInScale(this, plateIconImage.transform, 0.35f, 1.15f, 0.24f);
            OnTrayContentsChanged?.Invoke();
        }

        public bool TryAddDishToPlate(KarinderyaRecipeEntry dish)
        {
            if (dish == null) return false;

            // Newbie-friendly auto-plate: if player forgot to grab a plate first, place one automatically!
            if (!hasPlate)
            {
                hasPlate = true;
            }

            if (platedDishes.Count >= MaxDishesCapacity)
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (draggableTrayVisual != null) KarinderyaUIJuice.ShakeHorizontal(this, draggableTrayVisual, 8f, 0.22f);
                return false;
            }

            platedDishes.Add(dish);
            GameAudioManager.Instance?.PlayTapPickup();
            RefreshVisuals();
            int idx = platedDishes.Count - 1;
            if (platedDishBadges != null && idx >= 0 && idx < platedDishBadges.Length && platedDishBadges[idx] != null)
            {
                KarinderyaUIJuice.PopInScale(this, platedDishBadges[idx].transform, 0.35f, 1.18f, 0.22f);
            }
            if (draggableTrayVisual != null) KarinderyaUIJuice.PunchScale(this, draggableTrayVisual, 0.08f, 0.18f);
            OnTrayContentsChanged?.Invoke();
            return true;
        }

        public bool TryAddDrinkToTray(KarinderyaDrinkId drink)
        {
            if (drink == KarinderyaDrinkId.None) return false;
            if (stagedDrinks.Count >= MaxDrinksCapacity)
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                if (draggableTrayVisual != null) KarinderyaUIJuice.ShakeHorizontal(this, draggableTrayVisual, 8f, 0.22f);
                return false;
            }

            stagedDrinks.Add(drink);
            GameAudioManager.Instance?.PlayDrink();
            RefreshVisuals();
            Image targetCup = stagedDrinks.Count == 1 ? drinkCupBadgeImage : secondDrinkCupBadgeImage;
            if (targetCup != null) KarinderyaUIJuice.PopInScale(this, targetCup.transform, 0.35f, 1.22f, 0.24f);
            if (draggableTrayVisual != null) KarinderyaUIJuice.PunchScale(this, draggableTrayVisual, 0.08f, 0.18f);
            OnTrayContentsChanged?.Invoke();
            return true;
        }

        public void ClearTrayWithFeedback()
        {
            if (!hasPlate && !HasAnyItem) return;
            int discardedItems = platedDishes.Count + stagedDrinks.Count;
            GameAudioManager.Instance?.PlayClick(0.9f, 0.85f);
            if (clearTrashIconImage != null && trashOpenSprite != null)
            {
                clearTrashIconImage.sprite = trashOpenSprite;
                trashOpenTimer = 0.45f;
                KarinderyaUIJuice.PunchScale(this, clearTrashIconImage.transform, 0.22f, 0.24f);
            }
            ClearTraySilent();
            if (discardedItems > 0)
            {
                OnTrayDiscardedWithItems?.Invoke(discardedItems);
            }
            OnTrayContentsChanged?.Invoke();
        }

        public void ConsumeDeliveredTray()
        {
            ClearTraySilent();
            OnTrayContentsChanged?.Invoke();
        }

        /// <summary>
        /// Used by the Large Fiesta Tray upgrade: consumes ONLY the dishes & drink required by the served customer,
        /// leaving any extra pre-scooped dishes or drinks right on the tray ready for the next customer!
        /// </summary>
        public void ConsumeMatchedItems(IReadOnlyList<KarinderyaRecipeEntry> matchedDishes, KarinderyaDrinkId matchedDrink)
        {
            if (matchedDishes != null)
            {
                for (int i = 0; i < matchedDishes.Count; i++)
                {
                    string targetId = matchedDishes[i] != null ? matchedDishes[i].recipeId : null;
                    if (string.IsNullOrEmpty(targetId)) continue;
                    for (int j = 0; j < platedDishes.Count; j++)
                    {
                        if (platedDishes[j] != null && platedDishes[j].recipeId == targetId)
                        {
                            platedDishes.RemoveAt(j);
                            break;
                        }
                    }
                }
            }

            if (matchedDrink != KarinderyaDrinkId.None)
            {
                int drinkIdx = stagedDrinks.IndexOf(matchedDrink);
                if (drinkIdx >= 0) stagedDrinks.RemoveAt(drinkIdx);
            }

            if (platedDishes.Count == 0 && stagedDrinks.Count == 0)
            {
                hasPlate = false;
            }

            ReturnVisualToDock();
            RefreshVisuals();
            OnTrayContentsChanged?.Invoke();
        }

        public void ConsumeSingleDrink(KarinderyaDrinkId drink)
        {
            int idx = stagedDrinks.IndexOf(drink);
            if (idx >= 0) stagedDrinks.RemoveAt(idx);
            if (platedDishes.Count == 0 && stagedDrinks.Count == 0) hasPlate = false;
            ReturnVisualToDock();
            RefreshVisuals();
            OnTrayContentsChanged?.Invoke();
        }

        public void ClearTraySilent()
        {
            hasPlate = false;
            platedDishes.Clear();
            stagedDrinks.Clear();
            ReturnVisualToDock();
            RefreshVisuals();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!HasAnyItem || draggableTrayVisual == null) return;
            isDragging = true;
            GameAudioManager.Instance?.PlayTapPickup();

            if (rootCanvas == null)
            {
                Canvas c = GetComponentInParent<Canvas>();
                if (c != null) rootCanvas = c.rootCanvas;
            }

            if (originalParent == null)
            {
                originalParent = draggableTrayVisual.parent;
                originalAnchoredPos = draggableTrayVisual.anchoredPosition;
            }

            if (dragOverlayLayer != null)
            {
                draggableTrayVisual.SetParent(dragOverlayLayer, true);
                draggableTrayVisual.SetAsLastSibling();
            }
            else if (rootCanvas != null)
            {
                draggableTrayVisual.SetParent(rootCanvas.transform, true);
                draggableTrayVisual.SetAsLastSibling();
            }
            if (draggableCanvasGroup != null)
            {
                draggableCanvasGroup.blocksRaycasts = false;
                draggableCanvasGroup.alpha = 0.85f;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isDragging || draggableTrayVisual == null) return;
            float scale = rootCanvas != null ? rootCanvas.scaleFactor : 1f;
            draggableTrayVisual.anchoredPosition += eventData.delta / scale;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!isDragging) return;
            isDragging = false;
            ReturnVisualToDock();
        }

        private void ReturnVisualToDock()
        {
            if (draggableTrayVisual != null && originalParent != null)
            {
                draggableTrayVisual.SetParent(originalParent, false);
                draggableTrayVisual.anchoredPosition = originalAnchoredPos;
            }
            if (draggableCanvasGroup != null)
            {
                draggableCanvasGroup.blocksRaycasts = true;
                draggableCanvasGroup.alpha = 1f;
            }
        }

        private void RefreshVisuals()
        {
            if (plateIconImage != null)
            {
                plateIconImage.enabled = hasPlate;
            }

            if (platedDishBadges != null)
            {
                for (int i = 0; i < platedDishBadges.Length; i++)
                {
                    bool hasDish = i < platedDishes.Count;
                    if (platedDishBadges[i] != null)
                    {
                        platedDishBadges[i].gameObject.SetActive(hasDish);
                        if (hasDish)
                        {
                            platedDishBadges[i].color = platedDishes[i].dishIcon != null
                                ? new Color(0.98f, 0.94f, 0.86f, 0.96f)
                                : platedDishes[i].dishAccentColor;
                        }
                    }
                    if (platedDishIcons != null && i < platedDishIcons.Length && platedDishIcons[i] != null)
                    {
                        Sprite spr = hasDish ? (platedDishes[i].platedDishSprite != null ? platedDishes[i].platedDishSprite : platedDishes[i].dishIcon) : null;
                        platedDishIcons[i].sprite = spr;
                        platedDishIcons[i].enabled = hasDish && spr != null;
                        platedDishIcons[i].preserveAspect = true;
                        platedDishIcons[i].color = Color.white;
                    }
                    if (platedDishLabels != null && i < platedDishLabels.Length && platedDishLabels[i] != null)
                    {
                        platedDishLabels[i].text = hasDish ? platedDishes[i].dishName : string.Empty;
                    }
                }
            }

            ApplyDrinkBadgeVisual(0, drinkCupBadgeImage, drinkBadgeLabel);
            ApplyDrinkBadgeVisual(1, secondDrinkCupBadgeImage, secondDrinkBadgeLabel);

            if (clearTrayButton != null)
            {
                clearTrayButton.interactable = hasPlate || HasAnyItem;
            }

            if (traySummaryText != null)
            {
                if (!hasPlate && !HasAnyItem)
                {
                    string capHint = MaxDishesCapacity > 2 ? " (Fiesta Tray: 3 Dishes + 2 Drinks!)" : string.Empty;
                    traySummaryText.text = $"Empty Serving Tray{capHint}\nTap a Plate (Plato) or Display Dish to start!";
                }
                else if (hasPlate && !HasAnyItem)
                {
                    traySummaryText.text = "<color=#FDE047>Clean Plate Ready!</color>\nTap a Display Dish or Drink Dispenser.";
                }
                else
                {
                    var parts = new List<string>();
                    for (int i = 0; i < platedDishes.Count; i++) parts.Add(platedDishes[i].dishName);
                    for (int i = 0; i < stagedDrinks.Count; i++) parts.Add(KarinderyaRecipeCatalog.GetDrinkDisplayName(stagedDrinks[i]));
                    traySummaryText.text = $"<color=#4ADE80>Ready ({platedDishes.Count}/{MaxDishesCapacity} Dishes):</color> {string.Join(" + ", parts)}\nDrag Tray or Click Matching Customer!";
                }
            }
        }

        private void ApplyDrinkBadgeVisual(int index, Image badgeImage, TMP_Text label)
        {
            bool hasDrink = index < stagedDrinks.Count;
            KarinderyaDrinkId drinkId = hasDrink ? stagedDrinks[index] : KarinderyaDrinkId.None;
            if (badgeImage != null)
            {
                badgeImage.gameObject.SetActive(hasDrink);
                if (hasDrink)
                {
                    Sprite cupSpr = GetDrinkSprite(drinkId);
                    if (cupSpr != null)
                    {
                        badgeImage.sprite = cupSpr;
                        badgeImage.color = Color.white;
                        badgeImage.preserveAspect = true;
                    }
                    else
                    {
                        badgeImage.color = KarinderyaRecipeCatalog.GetDrinkColor(drinkId);
                    }
                }
            }
            if (label != null)
            {
                label.text = hasDrink ? KarinderyaRecipeCatalog.GetDrinkDisplayName(drinkId) : string.Empty;
            }
        }

        private Sprite GetDrinkSprite(KarinderyaDrinkId drink)
        {
            return drink switch
            {
                KarinderyaDrinkId.Kape => kapeMugSprite,
                KarinderyaDrinkId.Kalamansi => kalamansiCupSprite,
                KarinderyaDrinkId.Berry => berryCupSprite,
                _ => null
            };
        }
    }
}
