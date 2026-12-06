using System;
using System.Collections;
using System.Collections.Generic;
using CookingSystem.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CookingSystem.KarinderyaMode
{
    [Serializable]
    public class CustomerOrderRowUI
    {
        public GameObject rowRoot;
        public GameObject emptyMask;
        public Image rowCardTint;
        public Image itemIcon;
        public TMP_Text titleText;
        public TMP_Text subtitleText;
        public Image categoryPillBg;
        public TMP_Text categoryPillText;
        public Image checkCircleBg;
        public Image checkMarkIcon;
    }

    /// <summary>
    /// Diner Dash-inspired customer seat for Phase 2 Serving Mode with all proven legacy CustomerSlotUI mechanics migrated:
    /// - Cropped half-body customer portraits & clear Filipino order bubbles
    /// - Depleting patience meters + cyan frozen state during Hospitality Drink rescue (+35% restore, 14s freeze, +12% satisfaction)
    /// - Live low-patience mood emoji (<30%) & bouncy scale pop-in animation using Satisfaction.png
    /// - Fair on-time satisfaction floor (>=78%, or >=88% with drink boost)
    /// - Supports both drag-and-drop from ServingTrayAssemblyStation AND simple 1-click serving.
    /// </summary>
    [DisallowMultipleComponent]
    public class KarinderyaCustomerSeat : MonoBehaviour, IDropHandler, IPointerClickHandler
    {
        [Header("Seat Visuals")]
        [SerializeField] private int seatIndex = 1;
        [SerializeField] private Image seatBackground;
        [SerializeField] private Image matchGlowBorder;
        [SerializeField] private GameObject customerContentRoot;
        [SerializeField] private Image portraitImage;
        [SerializeField] private TMP_Text customerNameText;
        [Header("Remade 3-Row Order Card (Customer Order.png)")]
        [SerializeField] private CustomerOrderRowUI[] orderRows;

        [Header("Legacy Fallback Fields (Optional)")]
        [SerializeField] private TMP_Text orderDishesText;
        [SerializeField] private TMP_Text orderDrinkText;
        [SerializeField] private Image[] orderDishIcons;
        [SerializeField] private Image orderDrinkIcon;
        [SerializeField] private Sprite kapeOrderSprite;
        [SerializeField] private Sprite kalamansiOrderSprite;
        [SerializeField] private Sprite berryOrderSprite;
        [SerializeField] private Image patienceBarFill;
        [SerializeField] private TMP_Text patienceText;

        [Header("Satisfaction Emojis (Satisfaction.png)")]
        [SerializeField] private GameObject emojiRoot;
        [SerializeField] private Image emojiImage;
        [SerializeField] private Sprite happyEmojiSprite;
        [SerializeField] private Sprite neutralEmojiSprite;
        [SerializeField] private Sprite angryEmojiSprite;

        [Header("Hospitality Drink Tuning (Migrated from CustomerSlotUI)")]
        [SerializeField] private float drinkFreezeDuration = 14f;
        [SerializeField] [Range(0.05f, 0.5f)] private float drinkRestoreFraction = 0.35f;

        private readonly List<KarinderyaRecipeEntry> orderedDishes = new List<KarinderyaRecipeEntry>();
        private KarinderyaDrinkId orderedDrink = KarinderyaDrinkId.None;
        private readonly string[] rowItemRecipeIds = new string[3];
        private readonly KarinderyaDrinkId[] rowItemDrinks = new KarinderyaDrinkId[3];
        private readonly bool[] rowLastCheckedState = new bool[3];
        private bool isOccupied;
        private bool isLeaving;
        private bool receivedDrinkBoost;
        private float patienceTotal = 75f;
        private float patienceRemaining = 75f;
        private float patienceFreezeTimer;
        private bool isShowingTempEmoji;

        private Coroutine leaveRoutine;
        private Coroutine emojiRoutine;

        public bool IsOccupied => isOccupied && !isLeaving;
        public int SeatIndex => seatIndex;
        public IReadOnlyList<KarinderyaRecipeEntry> OrderedDishes => orderedDishes;
        public KarinderyaDrinkId OrderedDrink => orderedDrink;

        // (seat, baseOrderPoints, satisfaction01, isComboOrder, dishesCount, hadDrink)
        public event Action<KarinderyaCustomerSeat, int, float, bool, int, bool> OnOrderServed;
        // (seat, hospitalityPoints, satisfaction01)
        public event Action<KarinderyaCustomerSeat, int, float> OnHospitalityDrinkServed;
        public event Action<KarinderyaCustomerSeat> OnCustomerExpired;
        public event Action<KarinderyaCustomerSeat> OnSeatClicked;

        private void Awake()
        {
            NormalizeSatisfactionEmojiOrder();
            InitializeEmpty();
        }

        /// <summary>
        /// Guarantees Satisfaction.png slices map accurately left-to-right:
        /// Left (lowest rect.x) = Happy (green smile), Middle = Neutral (sweat), Right = Angry (red frown).
        /// Prevents AssetDatabase.LoadAllAssetsAtPath unordered array bugs from ever showing Neutral on Happy serves.
        /// </summary>
        private void NormalizeSatisfactionEmojiOrder()
        {
            if (happyEmojiSprite == null || neutralEmojiSprite == null || angryEmojiSprite == null) return;
            if (happyEmojiSprite.texture == null ||
                happyEmojiSprite.texture != neutralEmojiSprite.texture ||
                happyEmojiSprite.texture != angryEmojiSprite.texture)
            {
                return;
            }

            var ordered = new[] { happyEmojiSprite, neutralEmojiSprite, angryEmojiSprite };
            Array.Sort(ordered, (a, b) => a.rect.x.CompareTo(b.rect.x));
            happyEmojiSprite = ordered[0];
            neutralEmojiSprite = ordered[1];
            angryEmojiSprite = ordered[2];
        }

        public void InitializeEmpty()
        {
            isOccupied = false;
            isLeaving = false;
            receivedDrinkBoost = false;
            patienceFreezeTimer = 0f;
            isShowingTempEmoji = false;
            orderedDishes.Clear();
            orderedDrink = KarinderyaDrinkId.None;

            if (leaveRoutine != null) { StopCoroutine(leaveRoutine); leaveRoutine = null; }
            if (emojiRoutine != null) { StopCoroutine(emojiRoutine); emojiRoutine = null; }

            if (customerContentRoot != null) customerContentRoot.SetActive(false);
            if (emojiRoot != null) emojiRoot.SetActive(false);
            if (matchGlowBorder != null) matchGlowBorder.enabled = false;
            if (patienceBarFill != null) patienceBarFill.fillAmount = 0f;
            if (patienceText != null) patienceText.text = "Bukas na Upuan";
            if (seatBackground != null) seatBackground.color = new Color(0.15f, 0.12f, 0.10f, 0.45f);
        }

        public void AssignOrder(
            string customerName,
            Sprite portrait,
            List<KarinderyaRecipeEntry> dishes,
            KarinderyaDrinkId drink,
            float patienceSeconds)
        {
            InitializeEmpty();

            isOccupied = true;
            isLeaving = false;
            orderedDishes.Clear();
            if (dishes != null) orderedDishes.AddRange(dishes);
            orderedDrink = drink;

            patienceTotal = Mathf.Max(30f, patienceSeconds);
            patienceRemaining = patienceTotal;

            if (customerContentRoot != null) customerContentRoot.SetActive(true);
            if (portraitImage != null)
            {
                portraitImage.sprite = portrait;
                portraitImage.enabled = portrait != null;
                portraitImage.preserveAspect = true;
            }
            if (customerNameText != null)
            {
                customerNameText.text = string.IsNullOrEmpty(customerName) ? $"Suki #{seatIndex}" : customerName;
            }
            if (orderDishesText != null)
            {
                var names = new List<string>(orderedDishes.Count);
                for (int i = 0; i < orderedDishes.Count; i++) names.Add(orderedDishes[i].dishName);
                orderDishesText.text = names.Count > 0 ? string.Join("\n+ ", names) : "Inumin Lang";
            }
            if (orderDishIcons != null)
            {
                for (int i = 0; i < orderDishIcons.Length; i++)
                {
                    if (orderDishIcons[i] == null) continue;
                    bool hasIcon = i < orderedDishes.Count && orderedDishes[i] != null && orderedDishes[i].dishIcon != null;
                    orderDishIcons[i].gameObject.SetActive(hasIcon);
                    if (hasIcon)
                    {
                        orderDishIcons[i].sprite = orderedDishes[i].dishIcon;
                        orderDishIcons[i].color = Color.white;
                        orderDishIcons[i].preserveAspect = true;
                    }
                }
            }
            if (orderDrinkText != null)
            {
                orderDrinkText.text = orderedDrink != KarinderyaDrinkId.None
                    ? $"+ {KarinderyaRecipeCatalog.GetDrinkDisplayName(orderedDrink)}"
                    : "(Walang Inumin)";
            }
            if (orderDrinkIcon != null)
            {
                Sprite drinkSpr = orderedDrink switch
                {
                    KarinderyaDrinkId.Kape => kapeOrderSprite,
                    KarinderyaDrinkId.Kalamansi => kalamansiOrderSprite,
                    KarinderyaDrinkId.Berry => berryOrderSprite,
                    _ => null
                };
                orderDrinkIcon.gameObject.SetActive(drinkSpr != null);
                if (drinkSpr != null)
                {
                    orderDrinkIcon.sprite = drinkSpr;
                    orderDrinkIcon.color = Color.white;
                    orderDrinkIcon.preserveAspect = true;
                }
            }

            if (seatBackground != null) seatBackground.color = new Color(0.22f, 0.16f, 0.12f, 0.90f);
            PopulateStructuredOrderRows();
            RefreshPatienceUI(paused: false);

            // Lively customer entrance pop-in so seats feel alive rather than still images!
            if (portraitImage != null)
            {
                portraitImage.transform.localRotation = Quaternion.identity;
                KarinderyaUIJuice.PopInScale(this, portraitImage.transform, 0.45f, 1.12f, 0.28f);
            }
            if (customerContentRoot != null)
            {
                KarinderyaUIJuice.PunchScale(this, customerContentRoot.transform, 0.05f, 0.22f);
            }
        }

        public void TickPatience(float dt)
        {
            if (!isOccupied || isLeaving) return;

            // Lively idle breathing bob (switches to nervous shiver when patience < 30%)
            if (portraitImage != null)
            {
                float ratio = patienceTotal > 0f ? Mathf.Clamp01(patienceRemaining / patienceTotal) : 1f;
                if (ratio < 0.30f && patienceFreezeTimer <= 0f)
                {
                    float shiver = Mathf.Sin(Time.time * 26f + seatIndex) * 3.8f;
                    portraitImage.transform.localRotation = Quaternion.Euler(0f, 0f, shiver);
                }
                else
                {
                    float breath = 1f + Mathf.Sin(Time.time * 3.2f + seatIndex * 1.4f) * 0.025f;
                    portraitImage.transform.localRotation = Quaternion.identity;
                    portraitImage.transform.localScale = new Vector3(1f, breath, 1f);
                }
            }

            if (patienceFreezeTimer > 0f)
            {
                patienceFreezeTimer -= dt;
                RefreshPatienceUI(paused: true);
                return;
            }

            patienceRemaining -= dt;
            if (patienceRemaining <= 0f)
            {
                patienceRemaining = 0f;
                RefreshPatienceUI(paused: false);
                GameAudioManager.Instance?.PlayNotSatisfied();
                OnCustomerExpired?.Invoke(this);
                BeginLeave(angryEmojiSprite);
                return;
            }

            RefreshPatienceUI(paused: false);
            UpdateLivePatienceMoodEmoji();
        }

        public bool DoesTrayMatchOrder(ServingTrayAssemblyStation tray)
        {
            if (!IsOccupied || tray == null || !tray.HasAnyItem) return false;

            bool smartSplit = GameProgressionManager.HasInstance && GameProgressionManager.Instance.HasSmartPartialTrayDelivery();
            if (smartSplit)
            {
                // Large Fiesta Tray upgrade: allow subset matching so extra pre-scooped dishes/drinks stay on the tray!
                if (orderedDrink != KarinderyaDrinkId.None && !ContainsDrink(tray.StagedDrinks, orderedDrink))
                {
                    return false;
                }
                if (tray.PlatedDishes.Count < orderedDishes.Count) return false;

                var availableIds = new List<string>(tray.PlatedDishes.Count);
                for (int i = 0; i < tray.PlatedDishes.Count; i++)
                {
                    if (tray.PlatedDishes[i] != null) availableIds.Add(tray.PlatedDishes[i].recipeId);
                }

                for (int i = 0; i < orderedDishes.Count; i++)
                {
                    int idx = availableIds.IndexOf(orderedDishes[i].recipeId);
                    if (idx < 0) return false;
                    availableIds.RemoveAt(idx);
                }
                return true;
            }

            // Standard exact match
            if (orderedDrink == KarinderyaDrinkId.None)
            {
                if (tray.StagedDrinks.Count > 0) return false;
            }
            else
            {
                if (tray.StagedDrinks.Count != 1 || tray.StagedDrinks[0] != orderedDrink) return false;
            }

            if (tray.PlatedDishes.Count != orderedDishes.Count) return false;

            var remainingIds = new List<string>(orderedDishes.Count);
            for (int i = 0; i < orderedDishes.Count; i++) remainingIds.Add(orderedDishes[i].recipeId);

            for (int i = 0; i < tray.PlatedDishes.Count; i++)
            {
                int idx = remainingIds.IndexOf(tray.PlatedDishes[i].recipeId);
                if (idx < 0) return false;
                remainingIds.RemoveAt(idx);
            }
            return remainingIds.Count == 0;
        }

        private static bool ContainsDrink(IReadOnlyList<KarinderyaDrinkId> list, KarinderyaDrinkId target)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == target) return true;
            }
            return false;
        }

        public bool CanAcceptHospitalityDrink(ServingTrayAssemblyStation tray)
        {
            if (!IsOccupied || tray == null) return false;
            // Drink-only tray served to a customer waiting for a meal stalls patience & boosts satisfaction!
            return tray.PlatedDishes.Count == 0 &&
                   tray.StagedDrinks.Count > 0 &&
                   orderedDishes.Count > 0 &&
                   orderedDrink == KarinderyaDrinkId.None;
        }

        public void SetMatchHighlight(bool matches)
        {
            if (matchGlowBorder != null)
            {
                matchGlowBorder.enabled = IsOccupied && matches;
                if (matches)
                {
                    float a = Mathf.Lerp(0.5f, 1f, (Mathf.Sin(Time.time * 6f) + 1f) * 0.5f);
                    matchGlowBorder.color = new Color(0.28f, 0.90f, 0.48f, a);
                }
            }
        }

        public void UpdateTrayCheckmarks(ServingTrayAssemblyStation tray)
        {
            if (orderRows == null || orderRows.Length == 0) return;

            var stagedDishIds = new List<string>();
            var stagedDrinks = new List<KarinderyaDrinkId>();
            if (tray != null)
            {
                for (int i = 0; i < tray.PlatedDishes.Count; i++)
                {
                    if (tray.PlatedDishes[i] != null) stagedDishIds.Add(tray.PlatedDishes[i].recipeId);
                }
                for (int i = 0; i < tray.StagedDrinks.Count; i++)
                {
                    stagedDrinks.Add(tray.StagedDrinks[i]);
                }
            }

            for (int r = 0; r < orderRows.Length && r < 3; r++)
            {
                CustomerOrderRowUI row = orderRows[r];
                if (row == null || row.rowRoot == null || !row.rowRoot.activeSelf) continue;

                bool matched = false;
                if (!string.IsNullOrEmpty(rowItemRecipeIds[r]))
                {
                    int idx = stagedDishIds.IndexOf(rowItemRecipeIds[r]);
                    if (idx >= 0)
                    {
                        matched = true;
                        stagedDishIds.RemoveAt(idx);
                    }
                }
                else if (rowItemDrinks[r] != KarinderyaDrinkId.None)
                {
                    int idx = stagedDrinks.IndexOf(rowItemDrinks[r]);
                    if (idx >= 0)
                    {
                        matched = true;
                        stagedDrinks.RemoveAt(idx);
                    }
                }

                if (row.checkCircleBg != null)
                {
                    row.checkCircleBg.color = matched
                        ? new Color(0.11f, 0.64f, 0.34f, 1f)
                        : new Color(0.86f, 0.90f, 0.94f, 0.01f);
                }
                if (row.checkMarkIcon != null)
                {
                    row.checkMarkIcon.enabled = matched;
                }

                if (matched && !rowLastCheckedState[r] && row.checkCircleBg != null)
                {
                    KarinderyaUIJuice.PunchScale(this, row.checkCircleBg.transform, 0.28f, 0.22f);
                }
                rowLastCheckedState[r] = matched;
            }
        }

        private void PopulateStructuredOrderRows()
        {
            for (int i = 0; i < 3; i++)
            {
                rowItemRecipeIds[i] = null;
                rowItemDrinks[i] = KarinderyaDrinkId.None;
                rowLastCheckedState[i] = false;
            }

            if (orderRows == null || orderRows.Length == 0) return;

            int rowCursor = 0;
            for (int i = 0; i < orderedDishes.Count && rowCursor < orderRows.Length && rowCursor < 3; i++)
            {
                KarinderyaRecipeEntry dish = orderedDishes[i];
                if (dish == null) continue;

                rowItemRecipeIds[rowCursor] = dish.recipeId;
                GetDishBadgeStyle(dish, out string tagText, out Color tagColor, out Color titleColor, out Color cardTint);
                ApplyOrderRow(
                    orderRows[rowCursor],
                    active: true,
                    icon: dish.dishIcon,
                    title: dish.dishName,
                    subtitle: string.IsNullOrEmpty(dish.englishHint) ? "Karinderya Dish" : dish.englishHint,
                    tagLabel: tagText,
                    tagBgColor: tagColor,
                    titleColor: titleColor,
                    rowTintColor: cardTint);
                rowCursor++;
            }

            if (orderedDrink != KarinderyaDrinkId.None && rowCursor < orderRows.Length && rowCursor < 3)
            {
                rowItemDrinks[rowCursor] = orderedDrink;
                Sprite drinkSpr = orderedDrink switch
                {
                    KarinderyaDrinkId.Kape => kapeOrderSprite,
                    KarinderyaDrinkId.Kalamansi => kalamansiOrderSprite,
                    KarinderyaDrinkId.Berry => berryOrderSprite,
                    _ => null
                };
                GetDrinkBadgeStyle(orderedDrink, out string drinkTitle, out string drinkSub, out string tagText, out Color tagColor, out Color titleColor, out Color cardTint);
                ApplyOrderRow(
                    orderRows[rowCursor],
                    active: true,
                    icon: drinkSpr,
                    title: drinkTitle,
                    subtitle: drinkSub,
                    tagLabel: tagText,
                    tagBgColor: tagColor,
                    titleColor: titleColor,
                    rowTintColor: cardTint);
                rowCursor++;
            }

            while (rowCursor < orderRows.Length)
            {
                ApplyOrderRow(orderRows[rowCursor], active: false, null, string.Empty, string.Empty, string.Empty, Color.clear, Color.black, Color.clear);
                rowCursor++;
            }
        }

        private static void ApplyOrderRow(
            CustomerOrderRowUI row,
            bool active,
            Sprite icon,
            string title,
            string subtitle,
            string tagLabel,
            Color tagBgColor,
            Color titleColor,
            Color rowTintColor)
        {
            if (row == null) return;
            if (row.rowRoot != null) row.rowRoot.SetActive(active);
            if (row.emptyMask != null) row.emptyMask.SetActive(!active);
            if (!active) return;

            if (row.rowCardTint != null) row.rowCardTint.color = rowTintColor;
            if (row.itemIcon != null)
            {
                row.itemIcon.sprite = icon;
                row.itemIcon.enabled = icon != null;
                row.itemIcon.color = Color.white;
                row.itemIcon.preserveAspect = true;
            }
            if (row.titleText != null)
            {
                row.titleText.text = title;
                row.titleText.color = titleColor;
            }
            if (row.subtitleText != null)
            {
                row.subtitleText.text = subtitle;
            }
            if (row.categoryPillBg != null) row.categoryPillBg.color = tagBgColor;
            if (row.categoryPillText != null) row.categoryPillText.text = tagLabel;
            if (row.checkCircleBg != null) row.checkCircleBg.color = new Color(0.86f, 0.90f, 0.94f, 0.01f);
            if (row.checkMarkIcon != null) row.checkMarkIcon.enabled = false;
        }

        private static void GetDishBadgeStyle(KarinderyaRecipeEntry dish, out string tag, out Color tagColor, out Color titleColor, out Color rowTint)
        {
            if (dish.usesRiceCookerStation || dish.dishName.Equals("Kanin", StringComparison.OrdinalIgnoreCase))
            {
                tag = "RICE";
                tagColor = new Color(0.85f, 0.50f, 0.08f, 1f);
                titleColor = new Color(0.32f, 0.16f, 0.05f, 1f);
                rowTint = new Color(1f, 0.95f, 0.86f, 0.42f);
                return;
            }
            if (dish.requiredCookware == KarinderyaCookware.Kaldero)
            {
                tag = "POT";
                tagColor = new Color(0.11f, 0.62f, 0.38f, 1f);
                titleColor = new Color(0.28f, 0.14f, 0.05f, 1f);
                rowTint = new Color(1f, 0.94f, 0.86f, 0.42f);
                return;
            }

            tag = "PAN";
            tagColor = new Color(0.90f, 0.36f, 0.08f, 1f);
            titleColor = new Color(0.34f, 0.14f, 0.05f, 1f);
            rowTint = new Color(1f, 0.94f, 0.88f, 0.42f);
        }

        private static void GetDrinkBadgeStyle(
            KarinderyaDrinkId drink,
            out string title,
            out string subtitle,
            out string tag,
            out Color tagColor,
            out Color titleColor,
            out Color rowTint)
        {
            if (drink == KarinderyaDrinkId.Kape)
            {
                title = "Hot Kape";
                subtitle = "Brewed Coffee";
                tag = "COFFEE";
                tagColor = new Color(0.45f, 0.22f, 0.07f, 1f);
                titleColor = new Color(0.14f, 0.18f, 0.26f, 1f);
                rowTint = new Color(0.93f, 0.95f, 0.99f, 0.50f);
                return;
            }
            if (drink == KarinderyaDrinkId.Berry)
            {
                title = "Berry Juice";
                subtitle = "Cold Drink";
                tag = "DRINK";
                tagColor = new Color(0.16f, 0.42f, 0.92f, 1f);
                titleColor = new Color(0.12f, 0.26f, 0.54f, 1f);
                rowTint = new Color(0.90f, 0.95f, 1f, 0.50f);
                return;
            }

            title = "Kalamansi";
            subtitle = "Citrus Juice";
            tag = "DRINK";
            tagColor = new Color(0.12f, 0.58f, 0.34f, 1f);
            titleColor = new Color(0.10f, 0.34f, 0.22f, 1f);
            rowTint = new Color(0.91f, 0.98f, 0.93f, 0.50f);
        }

        public bool TryServeFromTray(ServingTrayAssemblyStation tray)
        {
            if (!IsOccupied || tray == null || !tray.HasAnyItem) return false;

            // Migrated Hospitality Drink Rescue (boosted by Warm Suki Hospitality upgrade!)
            if (CanAcceptHospitalityDrink(tray))
            {
                bool smartSplit = GameProgressionManager.HasInstance && GameProgressionManager.Instance.HasSmartPartialTrayDelivery();
                if (smartSplit && tray.StagedDrinks.Count > 1)
                {
                    tray.ConsumeSingleDrink(tray.StagedDrinks[0]);
                }
                else
                {
                    tray.ConsumeDeliveredTray();
                }

                float bonusRestore = GameProgressionManager.HasInstance ? GameProgressionManager.Instance.GetDrinkRestoreBonusFraction() : 0f;
                float bonusFreeze = GameProgressionManager.HasInstance ? GameProgressionManager.Instance.GetDrinkFreezeBonusSeconds() : 0f;
                receivedDrinkBoost = true;
                patienceRemaining = Mathf.Min(patienceTotal, patienceRemaining + (patienceTotal * Mathf.Clamp01(drinkRestoreFraction + bonusRestore)));
                patienceFreezeTimer = drinkFreezeDuration + bonusFreeze;
                RefreshPatienceUI(paused: true);
                GameAudioManager.Instance?.PlaySatisfied();
                ShowTemporaryEmoji(happyEmojiSprite, 1.8f);
                OnHospitalityDrinkServed?.Invoke(this, 45, 0.92f);
                return true;
            }

            if (!DoesTrayMatchOrder(tray))
            {
                GameAudioManager.Instance?.PlayNotSatisfied();
                ShowTemporaryEmoji(angryEmojiSprite, 1.4f);
                if (portraitImage != null) KarinderyaUIJuice.ShakeHorizontal(this, portraitImage.rectTransform, 10f, 0.26f);
                KarinderyaUIJuice.SpawnFloatingFeedback(this, transform, "Maling Order!", new Color(0.98f, 0.42f, 0.36f, 1f), 26f);
                return false;
            }

            int basePts = 0;
            for (int i = 0; i < orderedDishes.Count; i++) basePts += orderedDishes[i].baseServePoints;
            bool hadDrink = orderedDrink != KarinderyaDrinkId.None;
            if (hadDrink) basePts += 80;

            bool isComboOrder = orderedDishes.Count >= 2 || (orderedDishes.Count >= 1 && hadDrink);

            // Migrated fair on-time satisfaction formula (from CustomerSlotUI.HandleMealDrop)
            float patienceRatio = Mathf.Clamp01(patienceRemaining / Mathf.Max(1f, patienceTotal));
            float drinkBonus = (receivedDrinkBoost || hadDrink) ? 0.12f : 0f;
            float satisfaction = Mathf.Clamp01(0.65f + (patienceRatio * 0.25f) + drinkBonus);
            if (patienceRemaining > 0f)
            {
                float onTimeFloor = (receivedDrinkBoost || hadDrink) ? 0.88f : 0.78f;
                satisfaction = Mathf.Max(satisfaction, onTimeFloor);
            }

            int qualityBonus = Mathf.RoundToInt(basePts * satisfaction * 0.4f);
            int totalOrderPoints = basePts + qualityBonus;
            int dishesCount = orderedDishes.Count;

            bool smartSplitServe = GameProgressionManager.HasInstance && GameProgressionManager.Instance.HasSmartPartialTrayDelivery();
            if (smartSplitServe)
            {
                tray.ConsumeMatchedItems(orderedDishes, orderedDrink);
            }
            else
            {
                tray.ConsumeDeliveredTray();
            }
            OnOrderServed?.Invoke(this, totalOrderPoints, satisfaction, isComboOrder, dishesCount, hadDrink);

            Sprite reaction = satisfaction >= 0.68f ? happyEmojiSprite : (satisfaction >= 0.42f ? neutralEmojiSprite : angryEmojiSprite);
            if (portraitImage != null)
            {
                portraitImage.transform.localRotation = Quaternion.identity;
                KarinderyaUIJuice.PunchScale(this, portraitImage.transform, 0.22f, 0.32f);
            }
            BeginLeave(reaction);
            return true;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.pointerDrag == null) return;
            ServingTrayAssemblyStation tray = eventData.pointerDrag.GetComponentInParent<ServingTrayAssemblyStation>();
            if (tray != null)
            {
                TryServeFromTray(tray);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsOccupied) return;
            OnSeatClicked?.Invoke(this);
        }

        private void UpdateLivePatienceMoodEmoji()
        {
            if (isShowingTempEmoji || isLeaving || emojiRoot == null || !isActiveAndEnabled) return;
            float ratio = patienceTotal > 0f ? Mathf.Clamp01(patienceRemaining / patienceTotal) : 0f;

            if (ratio < 0.30f && ratio > 0f)
            {
                if (!emojiRoot.activeSelf && neutralEmojiSprite != null)
                {
                    ApplyEmojiSprite(neutralEmojiSprite);
                    if (emojiRoutine != null) StopCoroutine(emojiRoutine);
                    emojiRoutine = StartCoroutine(PopInOnlyRoutine());
                }
            }
            else if (emojiRoot.activeSelf)
            {
                emojiRoot.SetActive(false);
            }
        }

        private void ShowTemporaryEmoji(Sprite sprite, float duration)
        {
            if (!isActiveAndEnabled || emojiRoot == null || emojiImage == null || sprite == null) return;
            if (emojiRoutine != null) StopCoroutine(emojiRoutine);
            emojiRoutine = StartCoroutine(TempEmojiRoutine(sprite, duration));
        }

        private IEnumerator TempEmojiRoutine(Sprite sprite, float duration)
        {
            isShowingTempEmoji = true;
            ApplyEmojiSprite(sprite);
            yield return StartCoroutine(PopInEmojiRoutine());
            yield return new WaitForSeconds(Mathf.Max(0.25f, duration - 0.24f));

            isShowingTempEmoji = false;
            if (!isLeaving && emojiRoot != null) emojiRoot.SetActive(false);
            emojiRoutine = null;
        }

        private IEnumerator PopInOnlyRoutine()
        {
            yield return StartCoroutine(PopInEmojiRoutine());
            emojiRoutine = null;
        }

        private IEnumerator PopInEmojiRoutine()
        {
            if (emojiRoot == null) yield break;
            RectTransform rt = emojiRoot.transform as RectTransform;
            if (rt == null) yield break;

            float elapsed = 0f;
            const float popDur = 0.24f;
            while (elapsed < popDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / popDur);
                float scale = t < 0.65f
                    ? Mathf.Lerp(0.2f, 1.18f, t / 0.65f)
                    : Mathf.Lerp(1.18f, 1.0f, (t - 0.65f) / 0.35f);
                rt.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        private void ApplyEmojiSprite(Sprite sprite)
        {
            if (emojiRoot == null || emojiImage == null || sprite == null) return;
            emojiImage.sprite = sprite;
            emojiImage.color = Color.white;
            emojiImage.preserveAspect = true;
            emojiRoot.SetActive(true);
        }

        private void BeginLeave(Sprite reactionSprite)
        {
            isLeaving = true;
            isShowingTempEmoji = false;
            if (matchGlowBorder != null) matchGlowBorder.enabled = false;
            if (emojiRoutine != null) { StopCoroutine(emojiRoutine); emojiRoutine = null; }
            if (leaveRoutine != null) { StopCoroutine(leaveRoutine); leaveRoutine = null; }

            // Guard: when the 24th dish completes the shift quota, OnOrderServed immediately
            // switches to the Results modal and deactivates Phase2_ServingModeRoot before BeginLeave runs.
            if (!isActiveAndEnabled)
            {
                InitializeEmpty();
                return;
            }

            leaveRoutine = StartCoroutine(LeaveAfterReaction(reactionSprite));
        }

        private IEnumerator LeaveAfterReaction(Sprite reactionSprite)
        {
            ApplyEmojiSprite(reactionSprite);
            yield return StartCoroutine(PopInEmojiRoutine());
            yield return new WaitForSeconds(1.15f);
            InitializeEmpty();
            leaveRoutine = null;
        }

        private void RefreshPatienceUI(bool paused)
        {
            float ratio = Mathf.Clamp01(patienceRemaining / Mathf.Max(1f, patienceTotal));
            if (patienceBarFill != null)
            {
                patienceBarFill.fillAmount = ratio;
                if (paused)
                {
                    patienceBarFill.color = new Color(0.22f, 0.74f, 0.97f, 1f);
                }
                else
                {
                    patienceBarFill.color = ratio > 0.5f
                        ? new Color(0.22f, 0.80f, 0.44f, 1f)
                        : (ratio > 0.25f ? new Color(0.96f, 0.72f, 0.14f, 1f) : new Color(0.94f, 0.27f, 0.27f, 1f));
                }
            }
            if (patienceText != null)
            {
                patienceText.text = paused
                    ? $"Paused {Mathf.CeilToInt(patienceFreezeTimer)}s"
                    : $"{Mathf.CeilToInt(patienceRemaining)}s";
            }
        }
    }
}
