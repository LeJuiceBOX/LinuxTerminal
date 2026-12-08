using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LinuxTerminal
{
    /// <summary>
    /// The gray row along the top, with the ship's credits on the left and the time on the right. Replaces the game's
    /// credits box, which covers the first lines of text.
    /// </summary>
    internal sealed partial class Shell
    {
        private static readonly Color BarColor = new Color(0.3f, 0.3f, 0.3f);

        private RectTransform statusBar;
        private TMP_Text statusLeft;
        private TMP_Text statusRight;
        private float statusFontSize;
        private float statusUpdateAt;
        private bool statusBarFailed;

        // The top edges of the text area, as the game made it.
        private Vector2 areaCorner;
        private Vector2 viewportCorner;

        private void UpdateStatusBar()
        {
            if (statusBarFailed || !Plugin.StatusBar.Value || !terminal.terminalUIScreen.isActiveAndEnabled)
            {
                return;
            }

            try
            {
                ScrollRect area = ScrollArea;
                if (area == null)
                {
                    return;
                }
                if (statusBar == null)
                {
                    CreateStatusBar(area);
                    HideCredits();
                }

                float size = gameFontSize * Plugin.TextSize.Value;
                if (!Mathf.Approximately(size, statusFontSize))
                {
                    statusFontSize = size;
                    PlaceStatusBar(area);
                }

                if (Time.unscaledTime >= statusUpdateAt)
                {
                    statusUpdateAt = Time.unscaledTime + 0.25f;
                    statusLeft.text = "$" + terminal.groupCredits;
                    statusRight.text = TimeOrPlace();
                }
            }
            catch (Exception e)
            {
                // Not worth breaking the terminal over, or logging every frame.
                statusBarFailed = true;
                Plugin.Log.LogError(e);
            }
        }

        private static string TimeOrPlace()
        {
            StartOfRound ship = StartOfRound.Instance;
            TimeOfDay day = TimeOfDay.Instance;
            if (ship == null || day == null || ship.currentLevel == null || ship.inShipPhase)
            {
                return "orbit";
            }
            if (!ship.shipHasLanded && !ship.shipIsLeaving)
            {
                return "landing"; // Until touchdown, the clock still shows the previous day.
            }
            if (!ship.currentLevel.planetHasTime)
            {
                return Slug(Moons.NameOf(ship.currentLevel), "moon", 16); // Such as the Company.
            }

            // Days start at 6 in the morning.
            int minutes = 360 + (int)(day.normalizedTimeOfDay * day.numberOfHours * 60f);
            int hour = minutes / 60 % 24;
            int shownHour = hour % 12 == 0 ? 12 : hour % 12;
            return shownHour + ":" + (minutes % 60).ToString("00") + (hour < 12 ? " AM" : " PM");
        }

        private void CreateStatusBar(ScrollRect area)
        {
            RectTransform areaRect = (RectTransform)area.transform;
            areaCorner = areaRect.offsetMax;
            viewportCorner = area.viewport == null ? Vector2.zero : area.viewport.offsetMax;

            GameObject bar = new GameObject("LinuxTerminalStatusBar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            bar.layer = area.gameObject.layer;
            bar.GetComponent<LayoutElement>().ignoreLayout = true;
            bar.GetComponent<Image>().color = BarColor;
            bar.GetComponent<Image>().raycastTarget = false;

            // Last in line, so it is drawn on top.
            statusBar = (RectTransform)bar.transform;
            statusBar.SetParent(areaRect.parent, false);
            statusBar.SetAsLastSibling();
            statusBar.pivot = new Vector2(0f, 1f);

            statusLeft = CreateStatusText(TextAlignmentOptions.Left);
            statusRight = CreateStatusText(TextAlignmentOptions.Right);
        }

        private TMP_Text CreateStatusText(TextAlignmentOptions alignment)
        {
            GameObject holder = new GameObject("Text", typeof(RectTransform));
            holder.layer = statusBar.gameObject.layer;
            holder.transform.SetParent(statusBar, false);

            // Along the bottom of the bar.
            RectTransform rect = (RectTransform)holder.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = Vector2.zero;

            TextMeshProUGUI text = holder.AddComponent<TextMeshProUGUI>();
            text.font = screen.textComponent.font;
            text.fontSharedMaterial = screen.textComponent.fontSharedMaterial;
            text.color = screen.textComponent.color;
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Covers the first row of text, and moves the text area down to below it.</summary>
        private void PlaceStatusBar(ScrollRect area)
        {
            RectTransform areaRect = (RectTransform)area.transform;
            RectTransform viewport = area.viewport;
            areaRect.offsetMax = areaCorner;
            if (viewport != null)
            {
                viewport.offsetMax = viewportCorner;
            }
            Canvas.ForceUpdateCanvases();

            statusLeft.fontSize = statusFontSize;
            statusRight.fontSize = statusFontSize;
            float row = statusLeft.GetPreferredValues("$0").y * 1.15f;

            // The text has some space around it inside its area. Line up with the text.
            RectTransform space = (RectTransform)areaRect.parent;
            Rect full = RectIn(space, areaRect);
            float top = viewport == null ? full.yMax : RectIn(space, viewport).yMax;
            Rect page = RectIn(space, (RectTransform)screen.transform);
            Rect text = RectIn(space, screen.textComponent.rectTransform);
            float above = Mathf.Clamp(page.yMax - text.yMax, 0f, row);
            float side = Mathf.Clamp(text.xMin - full.xMin, 2f, row * 2f);
            float height = above + row;

            statusBar.sizeDelta = new Vector2(full.width, height);
            statusBar.localPosition = new Vector3(full.xMin, top, areaRect.localPosition.z);
            foreach (TMP_Text half in new[] { statusLeft, statusRight })
            {
                half.rectTransform.offsetMin = new Vector2(side, 0f);
                half.rectTransform.offsetMax = new Vector2(-side, row);
            }

            areaRect.offsetMax = areaCorner - new Vector2(0f, height);
            Canvas.ForceUpdateCanvases();
            if (viewport != null)
            {
                // If it did not move along.
                float overlap = RectIn(space, viewport).yMax - (top - height);
                if (overlap > 0.5f)
                {
                    viewport.offsetMax -= new Vector2(0f, overlap);
                }
            }
            layoutDirty = true;
        }

        private static Rect RectIn(RectTransform space, RectTransform target)
        {
            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector3 bottomLeft = space.InverseTransformPoint(corners[0]);
            Vector3 topRight = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(bottomLeft.x, bottomLeft.y, topRight.x, topRight.y);
        }

        /// <summary>Hides the game's credits and the box behind them.</summary>
        private void HideCredits()
        {
            TMP_Text credits = terminal.topRightText;
            if (credits == null)
            {
                return;
            }
            credits.enabled = false;

            // The box is the object before the text. GeneralImprovements can put the text inside the box instead.
            Transform place = credits.transform;
            int index = place.GetSiblingIndex();
            Transform box = index > 0 ? place.parent.GetChild(index - 1) : place.parent;
            Image image = box.GetComponent<Image>();
            if (image != null)
            {
                image.enabled = false;
            }
        }
    }
}
