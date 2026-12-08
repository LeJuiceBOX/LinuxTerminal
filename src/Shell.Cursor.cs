using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LinuxTerminal
{
    /// <summary>
    /// Draws the cursor. The text box's own cursor is a thin line meant to be a pixel or two wide, and goes wrong when
    /// stretched to a block, so it is hidden and this box is placed from the actual letters on screen instead.
    /// </summary>
    internal sealed partial class Shell
    {
        private const float BlinkSeconds = 1.06f;

        private Image cursorBox;
        private int cursorTarget = -1;
        private float cursorMovedAt;

        private void DrawCursor()
        {
            TMP_Text text = screen.textComponent;
            TMP_TextInfo info = text.textInfo;
            if (info == null || info.characterCount == 0)
            {
                HideCursor();
                return;
            }

            // Stay solid while typing, then blink.
            int target = InputStart + Mathf.Clamp(cursor, 0, terminal.textAdded);
            if (target != cursorTarget)
            {
                cursorTarget = target;
                cursorMovedAt = Time.unscaledTime;
            }

            // The character under the cursor. At the end of the line it is an invisible one the text box adds.
            int at = info.characterCount - 1;
            while (at > 0 && info.characterInfo[at - 1].index >= target)
            {
                at--;
            }

            TMP_CharacterInfo character = info.characterInfo[at];
            float left = character.origin;
            if (at > 0 && info.characterInfo[at - 1].lineNumber == character.lineNumber)
            {
                character = info.characterInfo[at - 1];
                left = character.xAdvance;
            }

            float height = character.ascender - character.descender;
            float width = characterWidth > 0f ? characterWidth : height * 0.5f;
            if (!Plugin.BlockCursor.Value)
            {
                width = Mathf.Max(1f, width * 0.15f);
            }

            if (cursorBox == null)
            {
                cursorBox = CreateCursorBox(text);
            }

            RectTransform source = text.rectTransform;
            RectTransform box = cursorBox.rectTransform;
            box.localRotation = source.localRotation;
            box.localScale = source.localScale;
            box.localPosition = source.localPosition
                + source.localRotation * Vector3.Scale(new Vector3(left, character.descender, 0f), source.localScale);
            box.sizeDelta = new Vector2(width, height);

            // See-through when it sits on a letter, so the letter stays readable.
            Color color = text.color;
            color.a = cursor < terminal.textAdded ? 0.4f : 0.9f;
            cursorBox.color = color;
            cursorBox.enabled = (Time.unscaledTime - cursorMovedAt) % BlinkSeconds < BlinkSeconds / 2f;
        }

        private void HideCursor()
        {
            if (cursorBox != null)
            {
                cursorBox.enabled = false;
            }
        }

        private static Image CreateCursorBox(TMP_Text text)
        {
            GameObject box = new GameObject("LinuxTerminalCursor", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            box.layer = text.gameObject.layer;
            box.GetComponent<LayoutElement>().ignoreLayout = true;

            // First in line, so it is drawn behind the text.
            RectTransform rect = (RectTransform)box.transform;
            rect.SetParent(text.rectTransform.parent, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;

            Image image = box.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }
    }
}
