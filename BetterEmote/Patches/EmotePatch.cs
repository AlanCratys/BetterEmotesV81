using BetterEmote.Assets;
using BetterEmote.AssetScripts;
using BetterEmote.Netcode;
using BetterEmote.Utils;
using GameNetcodeStuff;
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection.Emit;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterEmote.Patches
{
    internal static class EmotePatch
    {
        private sealed class Active
        {
            public RuntimeAnimatorController Original, Installed;
            public bool IsLocal;
            public int Id;
            public int EmoteLayer = -1;
            public float DiagAt;
            public ulong ClientId, SteamId;
            public TextMeshPro SignTarget;
            public string OriginalSignText;
            public TMP_FontAsset OriginalFont;
            public bool OriginalSignRichText;
            public byte[] SignText;
            public ProceduralEmoteRig Motion;
            public MeshRenderer Sign;
            public Transform Spine;
            public GameObject Label;
            public SkinnedMeshRenderer Legs;

            public void HideProps()
            {
                if (Sign != null) Sign.enabled = false;
                if (Label != null) Label.SetActive(false);
                if (Legs != null) Legs.enabled = false;
            }

            public bool ShowProps(PlayerControllerB player, int id)
            {
                bool spawned = false;
                if (IsSign(id))
                {
                    if (Sign == null)
                    {
                        var rig = player.transform.Find("ScavengerModel/metarig");
                        if (rig == null) return false;
                        if (rig.Find("Sign") == null)
                        {
                            if (AssetProvider.External)
                            {
                                LocalPlayer.SpawnSign(player);
                                spawned = rig.Find("Sign") != null;
                            }
                            else BuiltInProps.Sign(player, rig);
                        }
                        var prop = rig.Find("Sign");
                        Sign = prop?.GetComponent<MeshRenderer>();
                        Label = prop?.Find("Text")?.gameObject;
                        Spine = rig.Find("spine");
                    }
                    if (Sign != null) Sign.enabled = true;
                    if (Label != null) Label.SetActive(true);
                }
                else if (IsLocal && id == (int)Emote.Prisyadka)
                {
                    const string path = "ScavengerModel/LEGS";
                    if (player.transform.Find(path) == null)
                    {
                        if (AssetProvider.External)
                        {
                            LocalPlayer.SpawnLegs(player);
                            spawned = player.transform.Find(path) != null;
                        }
                        else BuiltInProps.Legs(player);
                    }
                    Legs = player.transform.Find(path)?.GetComponent<SkinnedMeshRenderer>();
                    LocalPlayer.UpdateLegsMaterial(player, Legs);
                    if (Legs != null) Legs.enabled = true;
                }
                return spawned;
            }
        }

        internal static RuntimeAnimatorController local, others;
        private static readonly Dictionary<PlayerControllerB, Active> active = new();
        private static readonly int EmoteNumber = Animator.StringToHash("emoteNumber");
        private static readonly int AnimationSpeed = Animator.StringToHash("animationSpeed");

        internal static bool IsCustom(int id) => id is >= 3 and <= 10 or 1003 or 1004 or 1010;
        internal static bool IsSign(int id) => id is (int)Emote.Sign or (int)AltEmote.Sign_Text;

        [HarmonyPatch(typeof(PlayerControllerB), "Start"), HarmonyPostfix]
        private static void AttachAudio(PlayerControllerB __instance)
        {
            var rig = __instance.transform.Find("ScavengerModel/metarig");
            if (rig == null) return;
            if (rig.GetComponent<CustomAudioAnimationEvent>() == null)
                rig.gameObject.AddComponent<CustomAudioAnimationEvent>().player = __instance;
        }

        [HarmonyPatch(typeof(PlayerControllerB), "PerformEmote"), HarmonyPrefix]
        private static bool PerformPrefix(PlayerControllerB __instance, int emoteID, ref InputAction.CallbackContext context)
        {
            if (!IsCustom(emoteID))
            {
                if (context.performed && __instance == GameValues.localPlayerController) StopLocal(__instance);
                return true;
            }
            var p = __instance;
            if (p != GameValues.localPlayerController || !p.IsOwner || !p.isPlayerControlled || Settings.DisableModelOverride
                || p.isPlayerDead || p.isClimbingLadder || p.inTerminalMenu || p.inSpecialInteractAnimation
                || p.inVehicleAnimation || (p.isTypingChat && emoteID != 1010) || p.quickMenuManager?.isMenuOpen == true)
                return false;
            if (p.timeSinceStartingEmote < Settings.EmoteCooldown && emoteID != 1010) return false;
            if (active.TryGetValue(p, out var previous) && emoteID is 3 or 4 && EmoteDefs.normalizeEmoteNumber(previous.Id) == emoteID)
                emoteID = previous.Id == emoteID ? emoteID + 1000 : emoteID;

            bool wasVanilla = p.performingEmote && !active.ContainsKey(p);
            if (wasVanilla)
            {
                if (LegacyBridge.HasListeners) LegacyBridge.MarkStarted();
                else p.StopPerformingEmoteServerRpc();
            }

            if (!Apply(p, emoteID, true)) return false;
            p.timeSinceStartingEmote = 0f;
            if (emoteID == (int)Emote.Sign)
            {
                EmoteKeybindPatch.EnsureInput(p);
                if (LocalPlayer.CustomSignInputField != null)
                    LocalPlayer.CustomSignInputField.gameObject.SetActive(true);
            }
            EmoteSession.Move(emoteID);
            LegacyBridge.Move(p, emoteID);
            return false;
        }

        internal static bool Apply(PlayerControllerB p, int id, bool isLocal = false)
        {
            if (p == null) return false;
            if (id == 0) return Restore(p);
            if (!IsCustom(id) || !p.isPlayerControlled || p.isPlayerDead || p.playerBodyAnimator == null) return false;
            var animator = p.playerBodyAnimator;
            var controller = AssetProvider.External ? (isLocal ? local : others) : animator.runtimeAnimatorController;
            if (controller == null) return false;
            if (active.TryGetValue(p, out var state) &&
                (state.ClientId != p.actualClientId || state.SteamId != p.playerSteamId || state.IsLocal != isLocal || animator.runtimeAnimatorController != state.Installed))
            {
                Restore(p);
                state = null;
            }
            if (state == null)
            {
                float prevSpeed = AssetProvider.External ? animator.GetFloat(AnimationSpeed) : 1f;
                state = new Active
                {
                    Original = animator.runtimeAnimatorController,
                    Installed = controller,
                    IsLocal = isLocal,
                    ClientId = p.actualClientId,
                    SteamId = p.playerSteamId
                };
                active.Add(p, state);
                state.ShowProps(p, id);
                if (AssetProvider.External)
                {
                    animator.runtimeAnimatorController = controller;
                    animator.Update(0f);
                    if (!isLocal) animator.SetFloat(AnimationSpeed, Mathf.Abs(prevSpeed) < 0.01f ? 1f : prevSpeed);
                }
            }
            else
            {
                if (IsSign(state.Id) && !IsSign(id)) RestoreSign(state);
                // A replay can carry sign text immediately after its action, in the same tick.
                bool spawned = false;
                if (state.Id != id && !(IsSign(state.Id) && IsSign(id)))
                {
                    state.HideProps();
                    spawned = state.ShowProps(p, id);
                }
                if (AssetProvider.External && spawned)
                {
                    float prevSpeed = animator.GetFloat(AnimationSpeed);
                    animator.Rebind();
                    animator.Update(0f);
                    if (!isLocal) animator.SetFloat(AnimationSpeed, Mathf.Abs(prevSpeed) < 0.01f ? 1f : prevSpeed);
                }
            }
            if (AssetProvider.External && isLocal && (IsSign(id) || id == (int)Emote.Prisyadka)) LocalPlayer.PrepareArms(p);
            state.Id = id;
            if (AssetProvider.External)
            {
                animator.SetInteger(EmoteNumber, id);
                if (!isLocal)
                {
                    state.DiagAt = Time.unscaledTime + 0.5f;
                    SyncExternalRemote(p, animator, state, id, true);
                }
            }
            else
            {
                if (animator.GetInteger(EmoteNumber) != 0) animator.SetInteger(EmoteNumber, 0);
                state.Motion = ProceduralEmoteRig.Play(p, id, isLocal, state.Sign?.transform);
            }
            p.performingEmote = true;
            return true;
        }

        private static void SyncExternalRemote(PlayerControllerB p, Animator animator, Active state, int id, bool force)
        {
            if (animator == null) return;
            if (Mathf.Abs(animator.GetFloat(AnimationSpeed)) < 0.01f) animator.SetFloat(AnimationSpeed, 1f);
            if (state.EmoteLayer < 0) state.EmoteLayer = animator.GetLayerIndex("EmotesNoArms");
            int hash = LegacyFrame.RemoteState(id);
            int layer = state.EmoteLayer;
            if (layer < 0 || layer >= animator.layerCount || !animator.HasState(layer, hash))
            {
                for (int i = 0; i < animator.layerCount; i++)
                {
                    if (!animator.HasState(i, hash)) continue;
                    state.EmoteLayer = layer = i;
                    break;
                }
            }
            bool has = layer >= 0 && layer < animator.layerCount && animator.HasState(layer, hash);
            if (has)
            {
                var cur = animator.GetCurrentAnimatorStateInfo(layer);
                var next = animator.GetNextAnimatorStateInfo(layer);
                if (force || (cur.fullPathHash != hash && (!animator.IsInTransition(layer) || next.fullPathHash != hash)))
                    animator.CrossFadeInFixedTime(hash, 0.1f, layer);
            }
            if (Settings.Debug && !force && state.DiagAt > 0f && Time.unscaledTime >= state.DiagAt)
            {
                state.DiagAt = 0f;
                var info = layer >= 0 && layer < animator.layerCount ? animator.GetCurrentAnimatorStateInfo(layer) : default;
                var clips = layer >= 0 && layer < animator.layerCount ? animator.GetCurrentAnimatorClipInfo(layer) : null;
                string clipName = clips != null && clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : "NONE";
                float wt = layer >= 0 && layer < animator.layerCount ? animator.GetLayerWeight(layer) : -1f;
                bool trans = layer >= 0 && layer < animator.layerCount && animator.IsInTransition(layer);
                Plugin.Debug($"[ExtRemote] slot={p.playerClientId} id={id} ctrl={animator.runtimeAnimatorController?.name} layer={layer} has={has} cur={info.fullPathHash} clip={clipName} norm={info.normalizedTime:F2} wt={wt:F2} spd={animator.GetFloat(AnimationSpeed):F2} perf={p.performingEmote} trans={trans}");
            }
        }

        private static bool TryGetCurrent(PlayerControllerB p, out Active state)
        {
            if (p != null && p.isPlayerControlled && !p.isPlayerDead && active.TryGetValue(p, out state) &&
                state.ClientId == p.actualClientId && state.SteamId == p.playerSteamId && p.playerBodyAnimator != null &&
                p.playerBodyAnimator.runtimeAnimatorController == state.Installed)
                return true;
            state = null;
            return false;
        }

        internal static int Current(PlayerControllerB p) => TryGetCurrent(p, out var state) ? state.Id : 0;

        internal static byte[] CurrentSign(PlayerControllerB p) =>
            TryGetCurrent(p, out var state) && IsSign(state.Id) ? state.SignText : null;

        internal static bool ApplySign(PlayerControllerB p, string value, byte[] bytes)
        {
            if (!TryGetCurrent(p, out var state) || !IsSign(state.Id)) return false;
            if (state.SignTarget == null)
            {
                var target = p.transform.Find("ScavengerModel/metarig/Sign/Text")?.GetComponent<TextMeshPro>();
                if (target == null) return false;
                state.SignTarget = target;
                state.OriginalSignText = target.text;
                state.OriginalFont = target.font;
                state.OriginalSignRichText = target.richText;
            }
            state.SignTarget.richText = false;
            state.SignTarget.font = SignFont.For(state.OriginalFont, value);
            state.SignTarget.text = value;
            state.SignText = bytes;
            if (state.IsLocal) LegacyBridge.Sign(p, value);
            return true;
        }

        private static void RestoreSign(Active state)
        {
            if (state.SignTarget != null)
            {
                state.SignTarget.richText = state.OriginalSignRichText;
                state.SignTarget.font = state.OriginalFont;
                state.SignTarget.text = state.OriginalSignText;
            }
            state.SignTarget = null;
            state.OriginalSignText = null;
            state.OriginalFont = null;
            state.SignText = null;
        }

        internal static bool StopLocal(PlayerControllerB p)
        {
            if (!Restore(p)) return false;
            EmoteSession.Move(0);
            LegacyBridge.Move(p, 0);
            return true;
        }

        // Scale only the value consumed by Update. Never persist a dance multiplier
        // in the player's base speed, even if cleanup fails or another mod changes it.
        [HarmonyPatch(typeof(PlayerControllerB), "Update"), HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> ScaleMovement(IEnumerable<CodeInstruction> instructions)
        {
            var speed = typeof(PlayerControllerB).GetField(nameof(PlayerControllerB.movementSpeed));
            var scale = typeof(EmotePatch).GetMethod(nameof(DanceSpeed),
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            bool found = false;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode != OpCodes.Ldfld || !speed.Equals(instruction.operand)) continue;
                found = true;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, scale);
            }
            if (!found) Plugin.Logger.LogWarning("No movementSpeed read in PlayerControllerB.Update. Dance speed scaling disabled.");
        }

        private static float DanceSpeed(float speed, PlayerControllerB player)
        {
            if (Settings.DisableSpeedChange || !player.performingEmote ||
                !TryGetCurrent(player, out var state) || !state.IsLocal) return speed;
            return EmoteDefs.MovementSpeed(speed, state.Id, Settings.GriddySpeed, Settings.PrisyadkaSpeed);
        }

        private static bool Restore(PlayerControllerB p)
        {
            if (ReferenceEquals(p, null) || !active.TryGetValue(p, out var state)) return false;
            active.Remove(p);
            state.HideProps();
            RestoreSign(state);
            if (p == null) return true;
            var animator = p.playerBodyAnimator;
            if (state.Motion) state.Motion.enabled = false;
            if (AssetProvider.External && animator != null && animator.runtimeAnimatorController == state.Installed)
            {
                animator.SetInteger(EmoteNumber, 0);
                animator.runtimeAnimatorController = state.Original;
            }
            p.performingEmote = false;
            if (state.IsLocal)
            {
                if (p.localArmsRotationTarget == LocalPlayer.freeArmsTarget && LocalPlayer.lockedArmsTarget != null)
                    p.localArmsRotationTarget = LocalPlayer.lockedArmsTarget;
                if (LocalPlayer.CustomSignInputField != null && LocalPlayer.CustomSignInputField.IsSignUIOpen)
                    LocalPlayer.CustomSignInputField.Close(false);
            }
            return true;
        }

        [HarmonyPatch(typeof(PlayerControllerB), "CheckConditionsForEmote"), HarmonyPostfix]
        private static void KeepOwnSignOpen(PlayerControllerB __instance, ref bool __result)
        {
            if (__instance != GameValues.localPlayerController || Current(__instance) is not (10 or 1010)) return;
            // The sign editor uses the game's typing flag. Apply the relaxed rule only to our sign.
            __result = !__instance.isPlayerDead && !__instance.isClimbingLadder && !__instance.inTerminalMenu
                && !__instance.inSpecialInteractAnimation && !__instance.inVehicleAnimation
                && __instance.moveInputVector.sqrMagnitude < 0.01f && !__instance.isSprinting
                && !__instance.isFallingFromJump && !__instance.isCrouching && !__instance.isGrabbingObjectAnimation;
        }
        [HarmonyPatch(typeof(PlayerControllerB), "StopPerformingEmoteServerRpc"), HarmonyPrefix]
        private static bool StopPrefix(PlayerControllerB __instance) =>
            __instance != GameValues.localPlayerController || !StopLocal(__instance);

        [HarmonyPatch(typeof(PlayerControllerB), "UpdatePlayerAnimationServerRpc"), HarmonyPrefix]
        private static void PreserveLegacyRemoteState(PlayerControllerB __instance, ref int animationState)
        {
            LegacyBridge.RewriteIdleAnimation(__instance, ref animationState);
        }

        [HarmonyPatch(typeof(PlayerControllerB), "Update"), HarmonyPostfix]
        private static void CheckActive(PlayerControllerB __instance)
        {
            if (active.Count == 0 || !active.TryGetValue(__instance, out var state)) return;
            if (!__instance.isPlayerControlled || state.ClientId != __instance.actualClientId || state.SteamId != __instance.playerSteamId)
            {
                Restore(__instance);
                return;
            }
            if (__instance.isPlayerDead || __instance.playerBodyAnimator == null ||
                __instance.playerBodyAnimator.runtimeAnimatorController != state.Installed ||
                (state.IsLocal && (!__instance.performingEmote || __instance.isClimbingLadder
                || __instance.inTerminalMenu || __instance.inSpecialInteractAnimation || __instance.inVehicleAnimation)))
            {
                if (state.IsLocal) StopLocal(__instance);
                else Restore(__instance);
                return;
            }
            if (!AssetProvider.External) return;
            if (!state.IsLocal)
            {
                if (!__instance.performingEmote) __instance.performingEmote = true;
                SyncExternalRemote(__instance, __instance.playerBodyAnimator, state, state.Id, false);
            }
            if (IsSign(state.Id) && state.Sign != null && state.Spine != null)
                state.Sign.transform.localPosition = state.Spine.localPosition;
            if (state.IsLocal && LocalPlayer.lockedArmsTarget != null && LocalPlayer.freeArmsTarget != null)
            {
                var target = (IsSign(state.Id) || state.Id == (int)Emote.Prisyadka) ? LocalPlayer.freeArmsTarget : LocalPlayer.lockedArmsTarget;
                if (__instance.localArmsRotationTarget != target) __instance.localArmsRotationTarget = target;
            }
        }

        [HarmonyPatch(typeof(PlayerControllerB), "OnDisable"), HarmonyPostfix]
        private static void OnDisable(PlayerControllerB __instance)
        {
            if (__instance == GameValues.localPlayerController) StopLocal(__instance);
            else Restore(__instance);
        }

        internal static void ClearPeer(PlayerControllerB p, ulong? steamId)
        {
            if (!ReferenceEquals(p, null) && active.TryGetValue(p, out var state) &&
                !state.IsLocal && (!steamId.HasValue || state.SteamId == steamId.Value)) Restore(p);
        }

        internal static void Clear()
        {
            foreach (var p in new List<PlayerControllerB>(active.Keys)) Restore(p);
        }
    }
}
