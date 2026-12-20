using BetterEmote.Patches;
using static BetterEmote.Assets.BuiltInUI;
using GameNetcodeStuff;
using TMPro;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.UI;
using BetterEmote.Utils;
using System;
using BetterEmote.Netcode;

namespace BetterEmote.AssetScripts
{
    public class SignUI : MonoBehaviour
    {
        public PlayerControllerB Player;

        private TMP_InputField inputField;

        private TMP_Text previewText;
        private TMP_FontAsset previewFont, inputFont;

        private Text charactersLeftText;
        private Text submitText;
        private Text cancelText;

        private Button submitButton;
        private Button cancelButton;

        public bool IsSignUIOpen;

        private void Awake()
        {
            Plugin.Debug("SignUI.Awake()");
            FindComponents();
            previewFont = previewText?.font;
            inputFont = inputField?.textComponent?.font;
            submitButton?.onClick?.AddListener(new UnityAction(this.SubmitText));
            cancelButton?.onClick?.AddListener(delegate ()
            {
                Close(true);
            });
            inputField?.onValueChanged?.AddListener(delegate (string fieldText)
            {
                UpdatePreviewText(fieldText);
                UpdateCharactersLeftText();
            });
        }

        private void OnEnable()
        {
            Plugin.Debug("SignUI.OnEnable()");
            if (Player == null)
            {
                Plugin.Logger.LogWarning("Player is null, this is fine when it happens on load, however SignUI may not function properly if it repeats");
            }
            else
            {
                Player.isTypingChat = true;
                Player.disableLookInput = true;
            }
            IsSignUIOpen = true;
            if (inputField != null)
            {
                inputField.Select();
                inputField.text = string.Empty;
                UpdateCharactersLeftText();
            }
            if (previewText != null)
            {
                UpdatePreviewText(string.Empty);
            }
            updateKeybindText();
        }

        public void updateKeybindText()
        {
            Plugin.Debug("SignUI.updateKeybindText()");
            InputBind submit = Keybinds.getDisplayStrings(Settings.Keybinds.SignSubmit);
            InputBind cancel = Keybinds.getDisplayStrings(Settings.Keybinds.SignCancel);
            if (submitText != null)
            {
                submitText.text = $"<color=orange>{Keybinds.formatInputBind(submit)}</color> " + Local("Submit", "提交");
            }
            if (cancelText != null)
            {
                cancelText.text = $"<color=orange>{Keybinds.formatInputBind(cancel)}</color> " + Local("Cancel", "取消");
            }
        }

        private void Update()
        {
            if (Player == null) { Close(false); return; }
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.Confined;
            if (!Player.performingEmote)
            {
                Plugin.Debug("SignUI Player isnt performing emote");
                Close(true);
                return;
            }
            if (Player.quickMenuManager?.isMenuOpen == true || EmoteKeybindPatch.EmoteWheelIsOpened)
            {
                Plugin.Debug("Menu is open or right mouse button is clicked");
                Close(true);
            }
        }

        private void FindComponents()
        {
            Plugin.Debug("SignUI.FindComponents()");
            try
            {
                inputField = transform.Find("InputField")?.GetComponent<TMP_InputField>();
                charactersLeftText = transform.Find("CharsLeft")?.GetComponent<Text>();
                submitButton = transform.Find("Submit")?.GetComponent<Button>();
                cancelButton = transform.Find("Cancel")?.GetComponent<Button>();
                previewText = transform.Find("Sign")?.transform?.Find("Text")?.GetComponent<TMP_Text>();
                submitText = transform.Find("Submit")?.transform?.Find("Text")?.GetComponent<Text>();
                cancelText = transform.Find("Cancel")?.transform?.Find("Text")?.GetComponent<Text>();
            }
            catch (Exception e)
            {
                Plugin.Debug($"Unable to find components for sign UI {e}");
            }
        }

        private void UpdateCharactersLeftText()
        {
            Plugin.Debug("SignUI.UpdateCharactersLeftText()");
            if (charactersLeftText != null)
            {
                charactersLeftText.text = Local("CHARACTERS LEFT: ", "剩余字符：") + $"<color=yellow>{(inputField?.characterLimit ?? 0) - (inputField?.text?.Length ?? 0)}</color>";
            }
        }

        private void UpdatePreviewText(string text)
        {
            Plugin.Debug($"SignUI.UpdatePreviewText({text})");
            if (previewText != null)
            {
                previewText.richText = false;
                var preview = string.IsNullOrEmpty(text) ? Local("PREVIEW", "预览") : text;
                previewText.font = Assets.SignFont.For(previewFont, preview);
                if (inputField && inputFont) inputField.textComponent.font = Assets.SignFont.For(inputFont, text);
                previewText.text = preview;
            }
        }

        public void SubmitText()
        {
            Plugin.Debug("SignUI.SubmitText()");
            if (Player == null) { Close(false); return; }
            if (inputField?.text?.Equals(string.Empty) ?? true)
            {
                Close(true);
            }
            else
            {
                if (!EmoteSession.Sign(Player, inputField.text))
                {
                    if (charactersLeftText != null)
                    {
                        charactersLeftText.text = EmoteSession.FitsSignText(inputField.text)
                            ? Local("Sign not sent", "留言未发送")
                            : Local($"Use valid text within {EmoteSession.MaxSignBytes} UTF-8 bytes", $"请使用有效文字，最多 {EmoteSession.MaxSignBytes} 个 UTF-8 字节");
                    }
                    return;
                }
                if (Player.timeSinceStartingEmote > Settings.SignTextCooldown)
                {
                    Plugin.Debug($"Time elapsed, time to perform");
                    InputAction.CallbackContext context = default(InputAction.CallbackContext);
                    Player.PerformEmote(context, (int)AltEmote.Sign_Text);
                }
                Close(false);
            }
        }

        public void Close(bool cancelAction)
        {
            Plugin.Debug($"SignUI.Close({cancelAction})");
            IsSignUIOpen = false;
            if (Player == null) { gameObject.SetActive(false); return; }
            Player.isTypingChat = false;
            if (cancelAction)
            {
                EmotePatch.StopLocal(Player);
            }
            if (Player.quickMenuManager?.isMenuOpen != true)
            {
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
            }
            Player.disableLookInput = false;
            gameObject.SetActive(false);
        }
    }
}
