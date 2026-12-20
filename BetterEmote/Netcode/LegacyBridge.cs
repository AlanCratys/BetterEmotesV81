using System;
using System.Collections.Generic;
using System.Text;
using BetterEmote.Patches;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace BetterEmote.Netcode
{
    internal static class LegacyBridge
    {
        private static NetworkManager manager;
        private static CustomMessagingManager bus;
        private static readonly HashSet<ulong> listeners = new(), replayed = new();
        private static readonly Dictionary<ulong, float> pendingReplay = new();
        private static readonly List<ulong> dueReplay = new();
        private static readonly Dictionary<ulong, bool> models = new();
        private static readonly Dictionary<ulong, float> nextAction = new(), nextText = new();
        private static float nextProbe;
        private static int probes;
        private static bool started;
        private static readonly Action<PlayerControllerB, int, float> SyncAnimation =
            AccessTools.MethodDelegate<Action<PlayerControllerB, int, float>>(
                AccessTools.Method(typeof(PlayerControllerB), "UpdatePlayerAnimationServerRpc", new[] { typeof(int), typeof(float) }));
        private static readonly Action<PlayerControllerB, int, float> SyncAnimationClient =
            AccessTools.MethodDelegate<Action<PlayerControllerB, int, float>>(
                AccessTools.Method(typeof(PlayerControllerB), "UpdatePlayerAnimationClientRpc", new[] { typeof(int), typeof(float) }));

        internal static bool HasListeners => listeners.Count > 0;
        internal static void MarkStarted() => started = true;

        internal static bool RewriteIdleAnimation(PlayerControllerB p, ref int animationState) =>
            !Assets.AssetProvider.External && started && listeners.Count > 0 && p != null && p.IsOwner &&
            LegacyFrame.RewriteIdleState(EmotePatch.Current(p), ref animationState);

        internal static void Tick()
        {
            var net = NetworkManager.Singleton;
            var current = net != null && net.IsListening ? net.CustomMessagingManager : null;
            if (current != bus)
            {
                Detach();
                if (current == null) return;
                manager = net;
                bus = current;
                bus.RegisterNamedMessageHandler(LegacyFrame.Action, (sender, reader) => Receive(sender, reader, false));
                bus.RegisterNamedMessageHandler(LegacyFrame.Sign, (sender, reader) => Receive(sender, reader, true));
                bus.RegisterNamedMessageHandler(LegacyFrame.Model, ReceiveModel);
                manager.OnClientDisconnectCallback += Forget;
            }
            if (bus != null && pendingReplay.Count > 0)
            {
                float now = Time.unscaledTime;
                dueReplay.Clear();
                foreach (var pair in pendingReplay)
                    if (now >= pair.Value) dueReplay.Add(pair.Key);
                foreach (ulong client in dueReplay)
                {
                    pendingReplay.Remove(client);
                    if (listeners.Contains(client)) ReplayActive(client);
                }
            }
            if (bus == null || manager.IsServer || listeners.Count != 0 || probes >= 3 ||
                Time.unscaledTime < nextProbe || !manager.IsConnectedClient) return;
            var p = StartOfRound.Instance?.localPlayerController;
            if (p == null || !p.IsOwner || !p.IsSpawned || !p.isPlayerControlled || p.performingEmote) return;
            // Original clients announce themselves with an idle update. A compatible host echoes it.
            probes++;
            nextProbe = Time.unscaledTime + 3;
            Send(NetworkManager.ServerClientId, p, 0, null);
        }

        private static void Forget(ulong client)
        {
            listeners.Remove(client);
            replayed.Remove(client);
            pendingReplay.Remove(client);
            models.Remove(client);
            nextAction.Remove(client);
            nextText.Remove(client);
        }

        internal static void Detach()
        {
            if (manager != null) manager.OnClientDisconnectCallback -= Forget;
            bus?.UnregisterNamedMessageHandler(LegacyFrame.Action);
            bus?.UnregisterNamedMessageHandler(LegacyFrame.Sign);
            bus?.UnregisterNamedMessageHandler(LegacyFrame.Model);
            models.Clear();
            manager = null;
            bus = null;
            listeners.Clear();
            replayed.Clear();
            pendingReplay.Clear();
            dueReplay.Clear();
            nextAction.Clear();
            nextText.Clear();
            nextProbe = probes = 0;
            started = false;
        }

        internal static void Move(PlayerControllerB p, int id)
        {
            if (bus == null || p == null || !p.IsSpawned || !p.IsOwner || !manager.IsListening) return;
            if (id != 0 && listeners.Count > 0 && !started)
            {
                started = true;
                p.StartPerformingEmoteServerRpc();
            }
            Broadcast(p, id, null);
            if (started && p.playerBodyAnimator != null && !Assets.AssetProvider.External)
                SyncAnimation(p, LegacyFrame.RemoteState(id), p.playerBodyAnimator.GetFloat("animationSpeed"));
            if (id == 0 && started)
            {
                started = false;
                p.StopPerformingEmoteServerRpc();
            }
        }

        internal static void Sign(PlayerControllerB p, string text)
        {
            if (bus != null && p.IsSpawned && p.IsOwner && manager.IsListening) Broadcast(p, 0, text);
        }

        private static void Broadcast(PlayerControllerB p, int id, string text)
        {
            foreach (ulong client in listeners) Send(client, p, id, text);
        }

        private static void Send(ulong client, PlayerControllerB p, int id, string text)
        {
            var frame = LegacyFrame.Encode(p.NetworkObjectId, !manager.IsServer, id, text);
            if (frame == null) return;
            Write(client, text == null ? LegacyFrame.Action : LegacyFrame.Sign, frame);
        }

        private static void Write(ulong client, string channel, byte[] frame)
        {
            using var writer = new FastBufferWriter(frame.Length, Allocator.Temp);
            writer.WriteBytesSafe(frame);
            bus.SendNamedMessage(channel, client, writer, NetworkDelivery.ReliableSequenced);
        }

        private static void Announce(ulong client)
        {
            var round = StartOfRound.Instance;
            if (round == null) return;
            foreach (var p in round.allPlayerScripts)
            {
                if (p == null || !p.IsSpawned || !p.isPlayerControlled) continue;
                bool vr = Utils.Settings.DisableModelOverride;
                if (!p.IsOwner && (!manager.IsServer || !models.TryGetValue(p.OwnerClientId, out vr))) continue;
                Write(client, LegacyFrame.Model, LegacyFrame.ModelFrame(p.NetworkObjectId, !manager.IsServer, p.playerClientId, vr));
            }
            if (replayed.Add(client)) pendingReplay[client] = Time.unscaledTime + 0.6f;
        }

        private static void ReplayActive(ulong client)
        {
            var round = StartOfRound.Instance;
            if (round == null) return;
            foreach (var p in round.allPlayerScripts)
            {
                if (p == null || !p.IsSpawned || !p.isPlayerControlled || p.isPlayerDead) continue;
                int id = EmotePatch.Current(p);
                if (id == 0) continue;
                if (!p.IsOwner && !manager.IsServer) continue;
                if (p.IsOwner)
                {
                    if (manager.IsServer)
                    {
                        started = true;
                        p.StartPerformingEmoteClientRpc();
                    }
                    else if (!started)
                    {
                        started = true;
                        p.StartPerformingEmoteServerRpc();
                    }
                    Send(client, p, id, null);
                    if (!Assets.AssetProvider.External && p.playerBodyAnimator != null)
                    {
                        float speed = p.playerBodyAnimator.GetFloat("animationSpeed");
                        if (manager.IsServer) SyncAnimationClient(p, LegacyFrame.RemoteState(id), speed);
                        else SyncAnimation(p, LegacyFrame.RemoteState(id), speed);
                    }
                }
                else
                {
                    p.StartPerformingEmoteClientRpc();
                    Send(client, p, id, null);
                    if (p.playerBodyAnimator != null)
                        SyncAnimationClient(p, LegacyFrame.RemoteState(id), p.playerBodyAnimator.GetFloat("animationSpeed"));
                }
                if (EmotePatch.IsSign(id))
                {
                    var signBytes = EmotePatch.CurrentSign(p);
                    if (signBytes != null && signBytes.Length > 0)
                        Send(client, p, 0, Encoding.UTF8.GetString(signBytes));
                }
            }
        }

        private static void ReceiveModel(ulong sender, FastBufferReader reader)
        {
            if (bus == null || manager == null || !manager.IsListening || sender == manager.LocalClientId ||
                (!manager.IsServer && sender != NetworkManager.ServerClientId)) return;
            int length = reader.Length - reader.Position;
            if (length < 64 || length > LegacyFrame.MaxBytes) return;
            var data = new byte[length];
            reader.ReadBytesSafe(ref data, length);
            ulong obj = BitConverter.ToUInt64(data, 0);
            if (!manager.SpawnManager.SpawnedObjects.TryGetValue(obj, out var target) ||
                (manager.IsServer && target.OwnerClientId != sender)) return;
            var p = target.GetComponent<PlayerControllerB>();
            if (p == null || !p.isPlayerControlled) return;
            if (data.AsSpan().SequenceEqual(LegacyFrame.ModelFrame(obj, manager.IsServer, 0, false, true)))
            {
                listeners.Add(sender);
                Announce(sender);
                return;
            }
            if (!manager.IsServer) return;
            bool vr = data.AsSpan().SequenceEqual(LegacyFrame.ModelFrame(obj, true, p.playerClientId, true));
            if (!vr && !data.AsSpan().SequenceEqual(LegacyFrame.ModelFrame(obj, true, p.playerClientId, false))) return;
            if (listeners.Add(sender)) Announce(sender);
            if (models.TryGetValue(sender, out bool prior) && prior == vr) return;
            models[sender] = vr;
            var response = LegacyFrame.ModelFrame(obj, false, p.playerClientId, vr);
            foreach (var client in listeners) Write(client, LegacyFrame.Model, response);
        }

        private static void Receive(ulong sender, FastBufferReader reader, bool sign)
        {
            if (bus == null || manager == null || !manager.IsListening || sender == manager.LocalClientId ||
                (!manager.IsServer && sender != NetworkManager.ServerClientId)) return;
            int length = reader.Length - reader.Position;
            if (length < 94 || length > LegacyFrame.MaxBytes) return;
            var data = new byte[length];
            reader.ReadBytesSafe(ref data, length);
            if (!LegacyFrame.Decode(data, manager.IsServer, sign, out var obj, out int id, out string text) ||
                (id != 0 && !EmotePatch.IsCustom(id)) ||
                !manager.SpawnManager.SpawnedObjects.TryGetValue(obj, out var target) ||
                (manager.IsServer && target.OwnerClientId != sender)) return;
            var p = target.GetComponent<PlayerControllerB>();
            if (p == null || !p.IsSpawned || !p.isPlayerControlled || (p.isPlayerDead && (sign || id != 0))) return;
            if (listeners.Add(sender))
            {
                Plugin.Logger.LogInfo($"BetterEmotes 1.5.8 channel confirmed client={sender}");
                Announce(sender);
            }
            if (p.IsOwner) return;
            bool direct = EmoteSession.Direct(p);
            int current = EmotePatch.Current(p);
            float now = Time.unscaledTime;
            if (sign)
            {
                if ((!direct && !EmotePatch.IsSign(current)) ||
                    (nextText.TryGetValue(p.OwnerClientId, out float until) && now < until)) return;
                nextText[p.OwnerClientId] = now + .30f;
                if (!direct) EmotePatch.ApplySign(p, text, Encoding.UTF8.GetBytes(text));
            }
            else
            {
                if (id != 0 && id != 1010 && nextAction.TryGetValue(p.OwnerClientId, out float until) && now < until) return;
                if (id != 0) nextAction[p.OwnerClientId] = now + .10f;
                if (!direct) EmotePatch.Apply(p, id);
            }
            // The original host also echoes the owner's update. Direct peers ignore the duplicate.
            if (manager.IsServer) Broadcast(p, id, text);
        }
    }
}
