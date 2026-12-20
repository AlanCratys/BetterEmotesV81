using BetterEmote.Assets;
using Motion = BetterEmote.Assets.Motion;
using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using BetterEmote.Utils;

namespace BetterEmote.AssetScripts
{
    internal class EmoteWheel : MonoBehaviour
    {
        private static readonly int TotalBlocks = 8;

        private static readonly float SelectionArrowDelaySpeed = 20f;
        private static readonly float PageCooldown = 0.1f;

        public static readonly float WheelMovementOffset = 3.3f;

        private float ignoreRadius = 235;
        private float stopRadius = 470;

        public RectTransform selectionBlock;
        public RectTransform selectionArrow;

        public Text emoteInformation;
        public Text pageInformation;

        public GameObject[] pages = [];

        public bool stopEmote = false;
        public bool controller = false;

        private int currentBlock = 1;
        public int pageNumber = 0;
        public int selectedEmoteID = 0;

        private Vector2 lastDirection;
        private bool lastInputController;
        private int displayed = -1;
        private bool displayedController;
        private float angle;
        private float nextPageAt;

        private Vector2 centerScreen;

        private StickControl joystick;

        private bool prepared;
        private void Awake() => Prepare();

        internal void Prepare()
        {
            if (prepared) return;
            Plugin.Debug("EmoteWheel.Awake()");
            findGraphics();
            findPages(gameObject.transform.Find("FunctionalContent"));
            updatePageInfo();
            prepared = true;
        }

        private void OnEnable()
        {
            Plugin.Debug("EmoteWheel.OnEnable()");
            centerScreen = new Vector2(Screen.width / 2, Screen.height / 2);
            Cursor.visible = true;
            stopEmote = false;
            lastDirection = Vector2.zero;
            displayed = -1;
            nextPageAt = 0f;
            selectedEmoteID = 0;
            selectionBlock?.gameObject.SetActive(false);
            if (!GameValues.localPlayerUsingController)
                Mouse.current?.WarpCursorPosition(centerScreen);
            if (Gamepad.current != null)
            {
                string effectivePath = "";
                foreach (InputBinding binding in Settings.Keybinds.EmoteWheelController.bindings)
                    if (!string.IsNullOrEmpty(binding.effectivePath)) effectivePath = binding.effectivePath;
                if (effectivePath == "<Gamepad>/leftStick")
                {
                    joystick = Gamepad.current.leftStick;
                }
                else
                {
                    joystick = Gamepad.current.rightStick;
                }
            }
            else
            {
                joystick = null;
            }
            float size = Mathf.Min(Screen.height, Screen.width);
            ignoreRadius = size * .1825f;
            stopRadius = size * .3645f;
        }

        private void findGraphics()
        {
            Plugin.Debug("EmoteWheel.findGraphics()");
            try
            {
                selectionArrow = gameObject.transform?.Find("Graphics")?.gameObject?.transform?.Find("SelectionArrow")?.gameObject?.GetComponent<RectTransform>();
                selectionBlock = gameObject.transform?.Find("SelectedEmote")?.gameObject?.GetComponent<RectTransform>();
                emoteInformation = gameObject.transform?.Find("Graphics")?.gameObject?.transform?.Find("EmoteInfo")?.GetComponent<Text>();
                pageInformation = gameObject.transform?.Find("Graphics")?.gameObject?.transform?.Find("PageNumber")?.GetComponent<Text>();
            }
            catch (Exception e)
            {
                Plugin.Debug($"Unable to find graphics {e.Message}");
            }
        }

        private void findPages(Transform contentParent)
        {
            if (contentParent == null) { pages = Array.Empty<GameObject>(); return; }
            pages = new GameObject[contentParent.transform.childCount];
            for (int i = 0; i < contentParent.transform.childCount; i++)
            {
                pages[i] = contentParent.transform.GetChild(i).gameObject;
            }
        }

        private void Update()
        {
            Plugin.Trace("EmoteWheel.Update()");
            ReadScroll();
            wheelSelection();
            updateSelectionArrow();
            RefreshChoice();
        }

        internal void ReadScroll()
        {
            if (pages.Length < 2) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.pageDownKey.wasPressedThisFrame) alterPage(1);
            else if (keyboard != null && keyboard.pageUpKey.wasPressedThisFrame) alterPage(-1);
            if (Mouse.current == null) return;
            int step = Motion.WheelStep(Mouse.current.scroll.ReadValue().y,
                Settings.EmoteWheelNextInput.keyboard, Settings.EmoteWheelPreviousInput.keyboard);
            if (step != 0) alterPage(step);
        }

        private void RefreshChoice()
        {
            if (selectionBlock != null && selectionBlock.gameObject.activeSelf)
            {
                Plugin.Trace("Selection block active self");
                selectedEmoteID = Motion.WheelChoice(currentBlock + 1, pageNumber, EmoteDefs.getEmoteCount());
            }
            else
            {
                Plugin.Trace("Selection block nooo active self");
                selectedEmoteID = 0;
            }
            bool controllerNow = GameValues.localPlayerUsingController;
            if (displayed != selectedEmoteID || displayedController != controllerNow)
            {
                displayed = selectedEmoteID;
                displayedController = controllerNow;
                displayEmoteInfo();
            }
        }

        private void wheelSelection()
        {
            Plugin.Trace("EmoteWheel.wheelSelection()");
            bool usingJoystick = joystick != null && GameValues.localPlayerUsingController;
            if (!usingJoystick && Mouse.current == null) return;
            Vector2 diff = usingJoystick ? joystick.ReadValue() : Mouse.current.position.ReadValue() - centerScreen;
            float distance = diff.sqrMagnitude;
            float minimum = usingJoystick ? WheelMovementOffset / 100f : WheelMovementOffset;
            if (distance < minimum * minimum)
            {
                lastDirection = Vector2.zero;
                stopEmote = false;
                if (selectionBlock && selectionBlock.gameObject.activeSelf) selectionBlock.gameObject.SetActive(false);
                return;
            }
            if (diff == lastDirection && usingJoystick == lastInputController) return;
            lastDirection = diff;
            lastInputController = usingJoystick;
            float deadzone = usingJoystick ? Settings.ControllerDeadzone : ignoreRadius;
            bool isCenter = usingJoystick ? distance <= deadzone * deadzone : distance < deadzone * deadzone;
            bool isOuter = !usingJoystick && distance >= stopRadius * stopRadius;
            angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
            currentBlock = Motion.Sector(angle) - 1;
            stopEmote = isOuter && Settings.StopOnOuter;
            bool show = !isCenter && !stopEmote;
            if (selectionBlock == null) return;
            if (selectionBlock.gameObject.activeSelf != show) selectionBlock.gameObject.SetActive(show);
            if (show) selectionBlock.localRotation = Quaternion.Euler(transform.rotation.z, transform.rotation.y, 45f * currentBlock);
        }

        public void alterPage(int byValue)
        {
            Plugin.Trace("EmoteWheel.pageSelection()");
            if (Time.unscaledTime >= nextPageAt)
            {
                if (pages.Length < 2) return;
                pages[pageNumber].SetActive(false);
                pageNumber = Motion.TurnPage(pageNumber, byValue, pages.Length);
                pages[pageNumber]?.SetActive(true);
                nextPageAt = Time.unscaledTime + PageCooldown;
                RefreshChoice();
                updatePageInfo();
            }
        }

        private void updatePageInfo()
        {
            Plugin.Trace($"EmoteWheel.updatePageInfo({pageNumber}, {pages.Length})");
            if (pageInformation != null)
            {
                pageInformation.text = BuiltInUI.Chinese
                    ? $"< 第 {pageNumber + 1}/{pages.Length} 页 >"
                    : $"< Page {pageNumber + 1}/{pages.Length} >";
            }
        }

        private void displayEmoteInfo()
        {
            Plugin.Trace($"EmoteWheel.displayEmoteInfo({selectedEmoteID})");
            var bind = new InputBind("", "");
            string emoteName = BuiltInUI.Chinese ? "表情" : AssetProvider.External ? "Empty" : "EMOTES";
            if (selectedEmoteID > 0 && selectedEmoteID <= EmoteDefs.getEmoteCount())
            {
                var emote = (Emote)selectedEmoteID;
                bind = Keybinds.getDisplayStrings(Settings.Keybinds.getByEmote(emote));
                emoteName = BuiltInUI.Chinese ? BuiltInUI.NamesZh[selectedEmoteID - 1] : emote.ToString().Replace("_", " ");
            }
            if (emoteInformation != null)
            {
                emoteInformation.text = $"{emoteName}\n{Keybinds.formatInputBind(bind)}";
            }
        }
        private void updateSelectionArrow()
        {
            Plugin.Trace("EmoteWheel.updateSelectionArrow()");
            Quaternion targetRotation = Quaternion.Euler(0f, 0f, angle - (360 / TotalBlocks) * 2f);
            if (selectionArrow != null)
            {
                selectionArrow.localRotation = Quaternion.Lerp(selectionArrow.localRotation, targetRotation, Time.deltaTime * SelectionArrowDelaySpeed);
            }
        }
    }
}
