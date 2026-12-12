using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Adds a "Deaths: N" label to each slot on the save selection screen.
    /// </summary>
    internal static class SaveSlotDeathLabels
    {
        private const string LabelName = "DeathCounterText";
        private static readonly string[] SlotNames = { "SlotOne", "SlotTwo", "SlotThree", "SlotFour" };

        public static void RefreshAll()
        {
            var slotsParent = GameObject.Find("_UIManager/UICanvas/SaveProfileScreen/Content/SaveSlots");
            if (slotsParent == null) return;

            for (int i = 0; i < SlotNames.Length; i++)
            {
                var slot = slotsParent.transform.Find(SlotNames[i]);
                if (slot == null) continue;

                int deaths = DeathDataStore.GetTotalDeaths(i + 1);
                AddOrUpdateLabel(slot, deaths);
            }
        }

        private static void AddOrUpdateLabel(Transform slotTransform, int deathCount)
        {
            var bottom = slotTransform.Find("ActiveSaveSlot/Bottom Section");
            if (bottom == null) return;

            string labelText = ModLocalization.Format(ModString.Deaths, deathCount);

            Transform existing = bottom.Find(LabelName);
            if (existing != null)
            {
                var existingText = existing.GetComponent<Text>();
                if (existingText != null)
                    existingText.text = labelText;
                return;
            }

            var labelObj = new GameObject(LabelName);
            labelObj.transform.SetParent(bottom, false);
            labelObj.transform.SetSiblingIndex(3);

            var text = labelObj.AddComponent<Text>();
            text.text = labelText;
            text.fontSize = 35;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleRight;
            text.font = Resources.FindObjectsOfTypeAll<Font>().FirstOrDefault(f => f.name == "TrajanPro-Bold")
                        ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            var rect = labelObj.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(200, 30);
        }
    }
}
