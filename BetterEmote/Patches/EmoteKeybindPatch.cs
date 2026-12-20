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
        private static bool firstOpen;
        private static int openFrame = -1, pendingAtOpen;
        private static bool createdAtOpen;
        private static double openedAt, createMs, activateMs;

        private static Transform Canvas() => GameObject.Find("Systems")?.transform.Find("UI/Canvas");

        private static void EnsureWheel()
        {
            if (SelectionWheel != null) return;
            var canvas = Canvas();
            if (canvas == null) return;
            var wheel = AssetProvider.External ? UnityEngine.Object.Instantiate(WheelPrefab, canvas) : BuiltInUI.Wheel(canvas);
            wheel.SetActive(false);
            SelectionWheel = wheel.AddComponent<EmoteWheel>();
            firstOpen = true;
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
            if (openFrame >= 0 && Time.frameCount != openFrame)
            {
                // Include the first UI render in the observation window, without logging on the input frame.
                double elapsed = (Time.realtimeSinceStartupAsDouble - openedAt) * 1000;
                Plugin.Logger.LogInfo($"[Wheel] first open frame={openFrame} created={createdAtOpen} pending={pendingAtOpen} createMs={createMs:F2} activateMs={activateMs:F2} toNextUpdateMs={elapsed:F2}");
                openFrame = -1;
            }
            if (EmoteWheelIsOpened && (player == null || player.isPlayerDead || player.inTerminalMenu
                || player.inVehicleAnimation || player.isTypingChat))
                CloseWheel(player);
            if (ReferenceEquals(player, boundPlayer))
            {
                // Don't compete with loading spikes. First input always takes priority.
                if (warmStep != 0 && Time.unscaledTime >= warmAt && Time.unscaledDeltaTime < .05f)
                {
                    int step = --warmStep;
                    if (step == 6) EnsureWheel();
                    else if (step == 5) EnsureInput(player);
                    else if (!AssetProvider.External && SelectionWheel != null && !EmoteWheelIsOpened && firstOpen)
                    {
                        if (step == 4) SelectionWheel.Prepare();
                        else BuiltInUI.WarmWheelFont(3 - step);
                    }
                }
                return;
            }
            if (Settings.Keybinds == null) return;
            Unbind();
            boundPlayer = player;
            if (player != null && !Settings.DisableModelOverride)
            {
                warmStep = 7;
                warmAt = Time.unscaledTime + 2.5f;
                foreach (var action in Settings.Keybinds.Custom)
                    if (action != null) action.performed += OnCustomAction;
                Settings.Keybinds.SignSubmit.performed += onSignKeySubmit;
                Settings.Keybinds.SignCancel.performed += onSignKeyCancel;
                Settings.Keybinds.EmoteWheel.started += onEmoteKeyWheelStarted;
                Settings.Keybinds.EmoteWheel.performed += FinishWheel;
                Settings.Keybinds.EmoteWheel.canceled += FinishWheel;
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
                Settings.Keybinds.EmoteWheel.performed -= FinishWheel;
                Settings.Keybinds.EmoteWheel.canceled -= FinishWheel;
                Settings.Keybinds.EmoteWheelNextPage.performed -= onEmoteKeyWheelNext;
                Settings.Keybinds.EmoteWheelPreviousPage.performed -= onEmoteKeyWheelPrevious;
                Settings.Keybinds.Asset.Disable();
            }
            CloseWheel(player);
        }

        private static void CloseWheel(PlayerControllerB player)
        {
            if (!EmoteWheelIsOpened) return;
            EmoteWheelIsOpened = false;
            if (SelectionWheel != null) SelectionWheel.gameObject.SetActive(false);
            if (player != null)
            {
                player.disableLookInput = false;
                if (player.quickMenuManager != null) player.quickMenuManager.isMenuOpen = false;
            }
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
                && !GameValues.localPlayerController.inVehicleAnimation
                && !GameValues.localPlayerController.inSpecialInteractAnimation
                && !GameValues.localPlayerController.isClimbingLadder
                && !GameValues.localPlayerController.isTypingChat
                && GameValues.localPlayerController.quickMenuManager?.isMenuOpen != true
                && (LocalPlayer.CustomSignInputField == null || !LocalPlayer.CustomSignInputField.IsSignUIOpen))
            {
                double start = Time.realtimeSinceStartupAsDouble;
                bool created = SelectionWheel == null;
                EnsureWheel();
                if (SelectionWheel == null) return;
                double ready = Time.realtimeSinceStartupAsDouble;
                EmoteWheelIsOpened = true;
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.Confined;
                SelectionWheel?.gameObject?.SetActive(EmoteWheelIsOpened);
                double active = Time.realtimeSinceStartupAsDouble;
                if (GameValues.localPlayerController.quickMenuManager != null)
                    GameValues.localPlayerController.quickMenuManager.isMenuOpen = true;
                GameValues.localPlayerController.disableLookInput = true;
                if (firstOpen)
                {
                    firstOpen = false;
                    openFrame = Time.frameCount;
                    openedAt = start;
                    pendingAtOpen = warmStep;
                    createdAtOpen = created;
                    createMs = (ready - start) * 1000;
                    activateMs = (active - ready) * 1000;
                }
            }
        }

        private static void FinishWheel(InputAction.CallbackContext context)
        {
            if (!EmoteWheelIsOpened) return;
            var player = boundPlayer;
            if (context.performed && SelectionWheel != null) SelectionWheel.ReadScroll();
            int id = SelectionWheel != null ? SelectionWheel.selectedEmoteID : 0;
            bool stop = SelectionWheel != null && SelectionWheel.stopEmote;
            CloseWheel(player);

            // Cancellation (e.g. disabling the map) only closes the wheel.
            if (!context.performed || player == null || player != GameValues.localPlayerController
                || player.isPlayerDead || player.isTypingChat || player.inTerminalMenu) return;
            if (stop)
            {
                if (!EmotePatch.StopLocal(player)) player.StopPerformingEmoteServerRpc();
                player.timeSinceStartingEmote = 0f;
            }
            else if (id > 0 && id < Settings.EnabledList.Length)
            {
                CheckEmoteInput(context, Settings.EnabledList[id], id, player);
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(PlayerControllerB), "ScrollMouse_performed")]
        private static bool AllowInventoryScroll(PlayerControllerB __instance) =>
            !EmoteWheelIsOpened || __instance != boundPlayer;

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
