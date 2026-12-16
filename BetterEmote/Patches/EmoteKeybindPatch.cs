using BetterEmote.Assets;
using BetterEmote.AssetScripts;
using BetterEmote.Utils;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterEmote.Patches
{
    internal class EmoteKeybindPatch
    {
        public static bool EmoteWheelIsOpened = false;

        private static EmoteWheel SelectionWheel;
        private static PlayerControllerB boundPlayer;

        public static GameObject WheelPrefab;

        private static float warmAt;
        private static int warmStep;

        private static Transform Canvas() => GameObject.Find("Systems")?.transform.Find("UI/Canvas");

        private static void EnsureWheel()
        {
            if (SelectionWheel != null) return;
            var canvas = Canvas();
            if (canvas == null) return;
            var wheel = AssetProvider.External ? UnityEngine.Object.Instantiate(WheelPrefab, canvas) : BuiltInUI.Wheel(canvas);
            wheel.SetActive(false);
            SelectionWheel = wheel.AddComponent<EmoteWheel>();
        }

        internal static void EnsureInput(PlayerControllerB player)
        {
            if (LocalPlayer.CustomSignInputField == null)
            {
                var canvas = Canvas();
                if (canvas == null) return;
                var signUi = AssetProvider.External ? UnityEngine.Object.Instantiate(LocalPlayer.SignUIPrefab, canvas) : BuiltInUI.SignInput(canvas);
                signUi.SetActive(false);
                LocalPlayer.CustomSignInputField = signUi.AddComponent<SignUI>();
            }
            LocalPlayer.CustomSignInputField.Player = player;
        }

        internal static void Bind(PlayerControllerB player)
        {
            if (ReferenceEquals(player, boundPlayer))
            {
                // Prepare one inactive view per frame after joining. Input can win the race.
                if (warmStep != 0 && Time.unscaledTime >= warmAt)
                {
                    if (--warmStep == 1) EnsureWheel();
                    else EnsureInput(player);
                }
                return;
            }
            if (Settings.Keybinds == null) return;
            Unbind();
            boundPlayer = player;
            if (player != null && !Settings.DisableModelOverride)
            {
                warmStep = 2;
                warmAt = Time.unscaledTime + 2.5f;
                foreach (var action in Settings.Keybinds.Custom)
                    if (action != null) action.performed += OnCustomAction;
                Settings.Keybinds.SignSubmit.performed += onSignKeySubmit;
                Settings.Keybinds.SignCancel.performed += onSignKeyCancel;
                Settings.Keybinds.EmoteWheel.started += onEmoteKeyWheelStarted;
                Settings.Keybinds.EmoteWheel.canceled += onEmoteKeyWheelCanceled;
                Settings.Keybinds.EmoteWheelNextPage.performed += onEmoteKeyWheelNext;
                Settings.Keybinds.EmoteWheelPreviousPage.performed += onEmoteKeyWheelPrevious;
                Settings.Keybinds.Asset.Enable();
            }
        }

        [HarmonyPatch(typeof(PlayerControllerB), "OnDisable")]
        [HarmonyPostfix]
        public static void OnDisablePostfix(PlayerControllerB __instance)
        {
            if (__instance == boundPlayer) Unbind();
        }

        internal static void Unbind()
        {
            var player = boundPlayer;
            boundPlayer = null;
            warmStep = 0;
            if (Settings.Keybinds != null)
            {
                foreach (var action in Settings.Keybinds.Custom)
                    if (action != null) action.performed -= OnCustomAction;
                Settings.Keybinds.SignSubmit.performed -= onSignKeySubmit;
                Settings.Keybinds.SignCancel.performed -= onSignKeyCancel;
                Settings.Keybinds.EmoteWheel.started -= onEmoteKeyWheelStarted;
                Settings.Keybinds.EmoteWheel.canceled -= onEmoteKeyWheelCanceled;
                Settings.Keybinds.EmoteWheelNextPage.performed -= onEmoteKeyWheelNext;
                Settings.Keybinds.EmoteWheelPreviousPage.performed -= onEmoteKeyWheelPrevious;
                Settings.Keybinds.Asset.Disable();
            }
            if (!EmoteWheelIsOpened) return;
            EmoteWheelIsOpened = false;
            if (SelectionWheel != null) SelectionWheel.gameObject.SetActive(false);
            if (player == null) return;
            player.disableLookInput = false;
            if (player.quickMenuManager != null) player.quickMenuManager.isMenuOpen = false;
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }

        public static void onSignKeySubmit(InputAction.CallbackContext context)
        {
            Plugin.Debug("onSignKeySubmit()");
            if (Keyboard.current != null && (Keyboard.current[Key.RightShift].isPressed || Keyboard.current[Key.LeftShift].isPressed))
            {
                Plugin.Debug("They have one of the shifts pressed");
                return;
            }
            if (!Settings.DisableModelOverride && LocalPlayer.CustomSignInputField != null && LocalPlayer.CustomSignInputField.IsSignUIOpen)
            {
                LocalPlayer.CustomSignInputField.SubmitText();
            }
        }

        public static void onSignKeyCancel(InputAction.CallbackContext context)
        {
            Plugin.Debug("onSignKeyCancel()");
            if (!Settings.DisableModelOverride && LocalPlayer.CustomSignInputField != null && LocalPlayer.CustomSignInputField.IsSignUIOpen)
            {
                LocalPlayer.CustomSignInputField.Close(true);
            }
        }

        public static void onEmoteKeyWheelStarted(InputAction.CallbackContext context)
        {
            Plugin.Debug("onEmoteKeyWheelStarted()");
            if (!EmoteWheelIsOpened
                && GameValues.localPlayerController != null
                && !GameValues.localPlayerController.isPlayerDead
                && !GameValues.localPlayerController.inTerminalMenu
                && !GameValues.localPlayerController.isTypingChat
                && !GameValues.localPlayerController.quickMenuManager.isMenuOpen
                && (LocalPlayer.CustomSignInputField == null || !LocalPlayer.CustomSignInputField.IsSignUIOpen))
            {
                EnsureWheel();
                if (SelectionWheel == null) return;
                EmoteWheelIsOpened = true;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.Confined;
                SelectionWheel?.gameObject?.SetActive(EmoteWheelIsOpened);
                GameValues.localPlayerController.quickMenuManager.isMenuOpen = true;
                GameValues.localPlayerController.disableLookInput = true;
            }
        }

        public static void onEmoteKeyWheelCanceled(InputAction.CallbackContext context)
        {
            Plugin.Debug("onEmoteKeyWheelCanceled()");
            if (EmoteWheelIsOpened && GameValues.localPlayerController != null && SelectionWheel != null)
            {
                GameValues.localPlayerController.quickMenuManager.isMenuOpen = false;
                GameValues.localPlayerController.disableLookInput = false;
                if (SelectionWheel.selectedEmoteID >= Settings.EnabledList.Length)
                {
                    if (SelectionWheel.stopEmote)
                    {
                        if (!EmotePatch.StopLocal(GameValues.localPlayerController))
                            GameValues.localPlayerController.StopPerformingEmoteServerRpc();
                        GameValues.localPlayerController.timeSinceStartingEmote = 0f;
                    }
                }
                // The original actions require a performed Input System event, not this wheel cancellation.
                else if (EmotePatch.IsCustom(SelectionWheel.selectedEmoteID))
                {
                    CheckEmoteInput(context, Settings.EnabledList[SelectionWheel.selectedEmoteID], SelectionWheel.selectedEmoteID, GameValues.localPlayerController);
                }
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
                EmoteWheelIsOpened = false;
                SelectionWheel.gameObject.SetActive(EmoteWheelIsOpened);
            }
        }

        public static void onEmoteKeyWheelNext(InputAction.CallbackContext context)
        {
            Plugin.Debug("onEmoteKeyWheelNext()");
            if (EmoteWheelIsOpened)
            {
                SelectionWheel?.alterPage(1);
            }
        }

        public static void onEmoteKeyWheelPrevious(InputAction.CallbackContext context)
        {
            Plugin.Debug("onEmoteKeyWheelPrevious()");
            if (EmoteWheelIsOpened)
            {
                SelectionWheel?.alterPage(-1);
            }
        }

        private static void OnCustomAction(InputAction.CallbackContext context)
        {
            int id = System.Array.IndexOf(Settings.Keybinds.Custom, context.action);
            if (id > 0) CheckEmoteInput(context, Settings.EnabledList[id], id, boundPlayer);
        }

        private static void CheckEmoteInput(InputAction.CallbackContext context, bool enabled, int emoteID, PlayerControllerB player)
        {
            Plugin.Debug($"CheckEmoteInput({enabled}, {emoteID})");
            if (enabled && player != null && !player.isTypingChat && !player.isPlayerDead && !player.inTerminalMenu && player.quickMenuManager?.isMenuOpen != true)
            {
                player.PerformEmote(context, emoteID);
            }
        }
    }
}
