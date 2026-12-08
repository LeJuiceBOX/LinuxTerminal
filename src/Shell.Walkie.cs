using System;
using GameNetcodeStuff;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LinuxTerminal
{
    /// <summary>
    /// Hold left Alt to talk on a walkie talkie you carry, with a hint in the bottom left of the HUD. This presses
    /// the walkie talkie's own buttons, so it syncs to people who do not have the mod.
    /// </summary>
    internal sealed partial class Shell
    {
        // The walkie talkie whose talk button Alt is holding down.
        private WalkieTalkie talkingOn;
        private bool altDown;

        // Set while it is this mod pressing a talk button, and not the game or another mod.
        private bool pressing;

        private bool walkieFailed;

        private TMP_Text hint;
        private bool hintFailed;

        private void UpdateWalkie()
        {
            WalkieTalkie walkie = null;
            try
            {
                if (!walkieFailed)
                {
                    walkie = InUse && Plugin.TalkOnWalkie.Value ? FindWalkie() : null;
                    UpdateTalking(walkie);
                }
            }
            catch (Exception e)
            {
                // Not worth breaking the terminal over, or logging every frame.
                walkieFailed = true;
                walkie = null;
                Plugin.Log.LogError(e);
                StopTalking();
            }

            // Separate, because other mods rearrange the HUD, and talking works without the hint.
            try
            {
                if (!hintFailed)
                {
                    UpdateHint(walkie);
                }
            }
            catch (Exception e)
            {
                hintFailed = true;
                Plugin.Log.LogError(e);
                if (hint != null)
                {
                    hint.gameObject.SetActive(false);
                }
            }
        }

        // ---------------------------------------------------------------- finding one

        private WalkieTalkie FindWalkie()
        {
            PlayerControllerB player = GameNetworkManager.Instance == null ? null : GameNetworkManager.Instance.localPlayerController;
            if (player == null || player.isPlayerDead)
            {
                return null;
            }

            // Mods that add reserved slots put them in ItemSlots too. ItemOnlySlot is the game's own extra slot.
            WalkieTalkie best = Better(null, player.currentlyHeldObjectServer);
            foreach (GrabbableObject item in player.ItemSlots)
            {
                best = Better(best, item);
            }
            best = Better(best, player.ItemOnlySlot);

            // In case a mod keeps it somewhere else.
            foreach (WalkieTalkie walkie in WalkieTalkie.allWalkieTalkies)
            {
                if (walkie != null && walkie.isHeld && walkie.playerHeldBy == player)
                {
                    best = Better(best, walkie);
                }
            }
            return best;
        }

        private WalkieTalkie Better(WalkieTalkie best, GrabbableObject item)
        {
            WalkieTalkie walkie = item as WalkieTalkie;
            if (walkie == null || walkie.playerHeldBy == null)
            {
                return best;
            }
            return best == null || Rank(walkie) > Rank(best) ? walkie : best;
        }

        /// <summary>
        /// Best is the one already in use, then the one in your hand, then one that is on, then one that can be turned on.
        /// </summary>
        private int Rank(WalkieTalkie walkie)
        {
            if (!HasPower(walkie))
            {
                return 0;
            }
            if (walkie == talkingOn && walkie.isBeingUsed)
            {
                return 4;
            }

            // While there is one in your hand, the game does not play the noises of any other you carry.
            if (walkie == walkie.playerHeldBy.currentlyHeldObjectServer)
            {
                return 3;
            }
            return walkie.isBeingUsed ? 2 : 1;
        }

        private static bool HasPower(WalkieTalkie walkie)
        {
            return !walkie.itemProperties.requiresBattery
                || (walkie.insertedBattery != null && !walkie.insertedBattery.empty);
        }

        // ---------------------------------------------------------------- talking

        private void UpdateTalking(WalkieTalkie walkie)
        {
            // The focus check is so that Alt+Tab does not leave it on.
            bool alt = walkie != null && Application.isFocused
                && Keyboard.current != null && Keyboard.current.leftAltKey.isPressed;
            bool pressed = alt && !altDown;
            altDown = alt;

            if (talkingOn != null && (!alt || walkie != talkingOn || !talkingOn.isBeingUsed))
            {
                StopTalking();
            }
            if (pressed)
            {
                StartTalking(walkie);
            }
        }

        private void StartTalking(WalkieTalkie walkie)
        {
            if (!HasPower(walkie))
            {
                return;
            }

            if (!walkie.isBeingUsed)
            {
                // Same as pressing Q, which is for typing in here. Stays on, or you would not hear the answer.
                walkie.ItemInteractLeftRightOnClient(false);
                if (walkie.isPocketed && walkie.walkieTalkieLight != null)
                {
                    walkie.walkieTalkieLight.enabled = false;
                }
            }

            if (!walkie.isBeingUsed || !walkie.IsOwner)
            {
                Plugin.Log.LogWarning("Could not talk on " + walkie.name + ". On: " + walkie.isBeingUsed + ", owned: " + walkie.IsOwner);
                return;
            }

            // The same as holding the mouse button, so the game makes its usual noises.
            talkingOn = walkie;
            PressButton(walkie, true);
        }

        private void StopTalking()
        {
            WalkieTalkie walkie = talkingOn;
            talkingOn = null;
            if (walkie != null)
            {
                PressButton(walkie, false);

                // The game ignores that on a dead battery. Stuck on, it would keep you from switching items.
                walkie.isHoldingButton = false;
            }
        }

        private void PressButton(WalkieTalkie walkie, bool down)
        {
            pressing = true;
            try
            {
                walkie.UseItemOnClient(down);
            }
            finally
            {
                pressing = false;
            }
        }

        /// <summary>
        /// Other mods have talk keys too, such as V in DefaultKit. In here those keys are for typing, so they must not
        /// turn the microphone on, or off again while Alt is held.
        /// </summary>
        internal bool BlocksButton(GrabbableObject item, bool down)
        {
            if (pressing || !InUse || !Plugin.TalkOnWalkie.Value || !(item is WalkieTalkie))
            {
                return false;
            }
            return item == talkingOn || (down && Keyboard.current != null && Keyboard.current.anyKey.isPressed);
        }

        // ---------------------------------------------------------------- hint

        private void UpdateHint(WalkieTalkie walkie)
        {
            bool show = walkie != null;
            if (hint == null)
            {
                if (!show || HUDManager.Instance == null)
                {
                    return;
                }
                hint = CreateHint(HUDManager.Instance);
                PlaceHint(HUDManager.Instance);
                Plugin.Log.LogInfo("Walkie talkie hint at " + hint.rectTransform.localPosition + " in " + hint.transform.parent.name);
            }
            else if (hint.gameObject.activeSelf != show)
            {
                hint.gameObject.SetActive(show);
                if (show)
                {
                    PlaceHint(HUDManager.Instance);
                }
            }

            if (show)
            {
                hint.text = HintFor(walkie);
            }
        }

        private static string HintFor(WalkieTalkie walkie)
        {
            if (!HasPower(walkie))
            {
                return "Walkie talkie battery is dead";
            }
            return walkie.speakingIntoWalkieTalkie ? "Talking on walkie talkie" : "Hold ALT to use walkie talkie";
        }

        /// <summary>In the style of the game's control tips, which are in the top right.</summary>
        private static TMP_Text CreateHint(HUDManager hud)
        {
            TMP_Text tip = hud.controlTipLines[0];
            Transform space = hud.Chat.canvasGroup.transform.parent;

            GameObject holder = new GameObject("LinuxTerminalHint", typeof(RectTransform), typeof(LayoutElement));
            holder.layer = tip.gameObject.layer;
            holder.GetComponent<LayoutElement>().ignoreLayout = true;
            holder.transform.SetParent(space, false);

            TextMeshProUGUI text = holder.AddComponent<TextMeshProUGUI>();
            text.font = tip.font;
            text.fontSharedMaterial = tip.fontSharedMaterial;
            text.fontSize = tip.fontSize;
            text.color = tip.color;
            text.alignment = TextAlignmentOptions.BottomLeft;
            text.enableWordWrapping = false;
            text.raycastTarget = false;

            // The corners of the HUD can be scaled differently.
            RectTransform rect = text.rectTransform;
            rect.pivot = Vector2.zero;
            rect.localScale = Vector3.one * (tip.transform.lossyScale.x / space.lossyScale.x);
            rect.sizeDelta = text.GetPreferredValues("Hold ALT to use walkie talkie");
            return text;
        }

        /// <summary>The chat is in the bottom left too. Goes under it, or above it if there is no room.</summary>
        private void PlaceHint(HUDManager hud)
        {
            RectTransform rect = hint.rectTransform;
            RectTransform space = (RectTransform)rect.parent;
            Rect full = RectIn(space, (RectTransform)hint.GetComponentInParent<Canvas>(true).rootCanvas.transform);
            Rect box = RectIn(space, (RectTransform)hud.chatTextField.transform);
            Rect messages = RectIn(space, hud.chatText.rectTransform);

            float row = rect.sizeDelta.y * rect.localScale.y;
            float lowest = full.yMin + row * 0.5f;
            float highest = full.yMin + full.height * 0.4f;
            float y = Mathf.Min(box.yMin, messages.yMin) - row;
            if (y < lowest)
            {
                y = Mathf.Max(box.yMax, messages.yMax);
            }
            rect.localPosition = new Vector3(Mathf.Max(box.xMin, full.xMin + row), Mathf.Clamp(y, lowest, highest), 0f);
        }
    }
}
