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
        private static readonly HashSet<ulong> listeners = new();
        private static readonly Dictionary<ulong, bool> models = new();
        private static readonly Dictionary<ulong, float> nextAction = new(), nextText = new();
        private static float nextProbe;
        private static int probes;
        private static bool started;
        private static readonly Action<PlayerControllerB, int, float> SyncAnimation =
            AccessTools.MethodDelegate<Action<PlayerControllerB, int, float>>(
                AccessTools.Method(typeof(PlayerControllerB), "UpdatePlayerAnimationServerRpc", new[] { typeof(int), typeof(float) }));

        // The 1.5.8 remote controller follows V81's vanilla state RPC. Its
        // emoteNumber alone does not transition the EmotesNoArms layer.
        private static int RemoteState(int id) => id switch
        {
            3 => 174197606, 1003 => -1991160683,
            4 => -1811505467, 1004 => -1944167920,
            5 => -486429101, 6 => 2047410153,
            7 => 219139967, 8 => -1649356050,
            9 => -357047688, 10 => -1278720649, 1010 => 1823158038,
            _ => -1943278621
        };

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
                SyncAnimation(p, RemoteState(id), p.playerBodyAnimator.GetFloat("animationSpeed"));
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
