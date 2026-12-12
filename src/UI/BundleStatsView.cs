using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace SilksongDeathCounter
{
    /// <summary>
    /// The boss statistics panel: a prefab authored in Unity and shipped as
    /// the ui_bundle asset bundle. Cards are baked into the prefab, one per
    /// boss (named by ModKey); this view only updates their texts and icon
    /// tint according to <see cref="BossCardStates"/>. A boss only shows up
    /// in the panel once the bundle contains a card for its ModKey.
    /// </summary>
    internal sealed class BundleStatsView
    {
        private const string BundleFileName = "ui_bundle";
        private const string PrefabName = "CanvasDeathCounterStatsMod";
        private const string CardContainerName = "CardPanelDCB";
        private const string CardTemplateName = "CardDCB";

        private static readonly Color UndiscoveredIconColor = new Color(0.02f, 0.02f, 0.02f, 1f);
        private static readonly Color NotDefeatedIconColor = new Color(0.30f, 0.30f, 0.30f, 1f);

        private AssetBundle _bundle;
        private GameObject _panel;
        private Transform _cardContainer;
        private ScrollRect _scrollRect;
        private Text _titleText;

        /// <summary>Original card labels from the prefab, used as name fallback.</summary>
        private readonly Dictionary<string, string> _originalNames = new Dictionary<string, string>();

        public bool IsAvailable => _panel != null;
        public ScrollRect ScrollRect => _scrollRect;

        // ------------------------------------------------------------------ lifecycle

        public void Init()
        {
            try
            {
                LoadBundle();
                BuildPanel();
            }
            catch (Exception e)
            {
                ModLog.Error($"Bundle stats view init failed: {e}");
            }
        }

        public void Cleanup()
        {
            try
            {
                if (_panel != null)
                {
                    UnityEngine.Object.Destroy(_panel);
                    _panel = null;
                }
                if (_bundle != null)
                {
                    _bundle.Unload(true);
                    _bundle = null;
                }
            }
            catch (Exception e)
            {
                ModLog.Error($"Bundle stats view cleanup failed: {e}");
            }
        }

        private void LoadBundle()
        {
            string bundlePath = Path.Combine(
                Path.GetDirectoryName(typeof(DeathCounterPlugin).Assembly.Location) ?? "",
                BundleFileName);

            if (!File.Exists(bundlePath))
            {
                ModLog.Warn($"UI bundle not found: {bundlePath} (the boss stats panel is disabled).");
                return;
            }

            _bundle = AssetBundle.LoadFromFile(bundlePath);
            if (_bundle == null)
                ModLog.Error("Failed to load the UI bundle.");
        }

        private void BuildPanel()
        {
            if (_bundle == null) return;

            GameObject prefab = _bundle.LoadAsset<GameObject>(PrefabName);
            if (prefab == null)
            {
                ModLog.Error($"Prefab '{PrefabName}' not found in the UI bundle.");
                return;
            }

            _panel = UnityEngine.Object.Instantiate(prefab);
            UnityEngine.Object.DontDestroyOnLoad(_panel);

            var canvas = _panel.GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 1000;
            }

            _cardContainer = FindChildByName(_panel.transform, CardContainerName);
            if (_cardContainer == null)
                ModLog.Error($"'{CardContainerName}' not found in the stats panel.");

            _scrollRect = _panel.GetComponentInChildren<ScrollRect>(true);

            Transform title = FindChildByName(_panel.transform, "Title");
            if (title != null)
                _titleText = title.GetComponent<Text>() ?? title.GetComponentInChildren<Text>(true);

            // Hide the card template if the prefab still contains one.
            Transform template = _cardContainer != null ? _cardContainer.Find(CardTemplateName) : null;
            if (template != null)
                template.gameObject.SetActive(false);

            _panel.SetActive(false);
            ModLog.Info("Bundle stats view created.");
        }

        // ------------------------------------------------------------------ show/hide

        public void Show(int slot)
        {
            if (_panel == null) return;

            RefreshAllCards(slot);
            if (_titleText != null)
                _titleText.text = ModLocalization.Get(ModString.BossDeathCounter);
            if (_scrollRect != null)
                _scrollRect.verticalNormalizedPosition = 1f; // start at the top

            _panel.SetActive(true);
        }

        public void Hide()
        {
            if (_panel != null)
                _panel.SetActive(false);
        }

        // ------------------------------------------------------------------ card content

        private void RefreshAllCards(int slot)
        {
            if (_cardContainer == null) return;

            for (int i = 0; i < _cardContainer.childCount; i++)
            {
                Transform card = _cardContainer.GetChild(i);
                if (card.name == CardTemplateName) continue;

                try
                {
                    RefreshCard(card, slot);
                }
                catch (Exception e)
                {
                    ModLog.Debug($"Card refresh failed for '{card.name}': {e.Message}");
                }
            }
        }

        private void RefreshCard(Transform card, int slot)
        {
            string modKey = card.name;
            if (BossDatabase.ByModKey(modKey).Count == 0)
            {
                ModLog.Debug($"No boss definition for card '{modKey}'.");
                return;
            }

            // Bundle cards have their own baked icons - only state/texts are computed.
            var state = BossCardStates.Compute(modKey, slot);

            var nameText = FindChildByName(card, "BossName")?.GetComponent<Text>();
            var countText = FindChildByName(card, "DeathCount")?.GetComponent<Text>();
            var icon = FindChildByName(card, "IconImage")?.GetComponent<Image>();

            // Remember the prefab's baked-in English name as fallback.
            if (nameText != null && !_originalNames.ContainsKey(modKey))
                _originalNames[modKey] = nameText.text;

            if (state.State == BossCardState.Undiscovered)
            {
                // The boss exists but the player knows nothing about it yet.
                if (nameText != null) nameText.text = ModLocalization.Get(ModString.Unknown);
                if (countText != null) countText.text = ModLocalization.Get(ModString.Unknown);
                if (icon != null) icon.color = UndiscoveredIconColor;
                return;
            }

            string displayName = state.LocalizedName
                                 ?? (_originalNames.TryGetValue(modKey, out string baked)
                                     ? baked
                                     : BossCardStates.PrettifyModKey(modKey));

            if (nameText != null) nameText.text = displayName;
            if (countText != null) countText.text = ModLocalization.Format(ModString.Deaths, state.Deaths);
            if (icon != null)
                icon.color = state.State == BossCardState.Defeated ? Color.white : NotDefeatedIconColor;
        }

        // ------------------------------------------------------------------ helpers

        private static Transform FindChildByName(Transform parent, string name)
        {
            if (parent == null) return null;
            if (parent.name == name) return parent;

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform result = FindChildByName(parent.GetChild(i), name);
                if (result != null) return result;
            }
            return null;
        }
    }
}
