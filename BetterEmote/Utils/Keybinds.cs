using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterEmote.Utils
{
    public class Keybinds
    {
        internal readonly InputAction[] Custom = new InputAction[EmoteDefs.getEmoteCount() + 1];

        public InputAction SignSubmit => Asset["SignSubmit"];
        public InputAction SignCancel => Asset["SignCancel"];

        public InputAction EmoteWheel => Asset["EmoteWheel"];
        public InputAction EmoteWheelNextPage => Asset["EmoteWheelNextPage"];
        public InputAction EmoteWheelPreviousPage => Asset["EmoteWheelPreviousPage"];
        public InputAction EmoteWheelController => Asset["EmoteWheelController"];

        internal readonly InputActionMap Asset = new InputActionMap("BetterEmotesV81");

        public Keybinds()
        {
            foreach (Emote emote in EmoteDefs.All)
                if ((int)emote > (int)Emote.Point)
                    Custom[(int)emote] = Add(emote.ToString(), Settings.DefaultInputList[(int)emote]);
            Add("SignSubmit", Settings.SignSubmitInput);
            Add("SignCancel", Settings.SignCancelInput);
            // V81 PerformEmote requires a performed context on release, not a canceled press.
            Add("EmoteWheel", Settings.EmoteWheelInput, interactions: "press(behavior=1)");
            Add("EmoteWheelNextPage", Settings.EmoteWheelNextInput);
            Add("EmoteWheelPreviousPage", Settings.EmoteWheelPreviousInput);
            Add("EmoteWheelController", new InputBind("", Settings.EmoteWheelMoveInput.controller), InputActionType.Value);
        }

        private InputAction Add(string name, InputBind bind, InputActionType type = InputActionType.Button, string interactions = null)
        {
            var action = Asset.AddAction(name, type, interactions: interactions);
            if (!string.IsNullOrWhiteSpace(bind.keyboard)) action.AddBinding(bind.keyboard, groups: "Keyboard&Mouse");
            if (!string.IsNullOrWhiteSpace(bind.controller)) action.AddBinding(bind.controller, groups: "Gamepad");
            return action;
        }

        public static InputBind getDisplayStrings(InputAction action)
        {
            if (action == null) return new InputBind("", "");
            return new InputBind(action.GetBindingDisplayString(group: "Keyboard&Mouse"),
                action.GetBindingDisplayString(group: "Gamepad").Replace("Left Stick", "LS").Replace("Right Stick", "RS"));
        }

        public static string formatInputBind(InputBind bind)
        {
            BetterEmote.Plugin.Trace($"formatInputBind()");
            if ((bind.keyboard == null || bind.keyboard == "") && (bind.controller == null || bind.controller == ""))
            {
                return "";
            } else if (bind.keyboard == null || bind.keyboard == "")
            {
                return $"[{bind.controller}]";
            } else if (bind.controller == null || bind.controller == "")
            {
                return $"[{bind.keyboard}]";
            }
            return $"[{bind.keyboard}/{bind.controller}]";
        }

        public InputAction getByEmote(Emote emote)
        {
            if ((int)emote > (int)Emote.Point) return Custom[(int)emote];
            var input = GameObject.Find("PlayerSettingsObject")?.GetComponent<PlayerInput>();
            return input?.currentActionMap?.FindAction(emote == Emote.Dance ? "Emote1" : "Emote2", false);
        }
    }
}
