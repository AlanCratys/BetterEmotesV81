using BetterEmote.Patches;
using BetterEmote.Utils;
using GameNetcodeStuff;
using Steamworks;
using Steamworks.Data;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace BetterEmote.Netcode
{
    internal static class EmoteSession
    {
        // This is lobby MEMBER data written by each installed player, not owner-only lobby data.
        private const string MemberKey = "alan.betteremotes.v81.direct";
        private const string MemberVersion = "1";
        private const byte Hello = 0x10, Action = 0x11, Text = 0x12;
        private const int Header = 9;
        internal const int MaxSignBytes = 192;
        private const float TextReceiveInterval = 0.30f, TextSubmitInterval = 0.50f;
        private static readonly UTF8Encoding WireEncoding = new(false, true);
        private static readonly Dictionary<ulong, Peer> peers = new();
        private static readonly Dictionary<ulong, PlayerControllerB> live = new();
        private static readonly HashSet<ulong> duplicates = new(), optedIn = new(), replaced = new();
        private static readonly List<ulong> remove = new();
        // The stock manager identity is observed only as a session-lifetime token. No NGO handlers.
        private static object gameSession;
        private static IPeerTransport transport;
        private static ulong lobbyId, steamId;
        private static bool lobbyPresent, loopbackMode, failed;
        private static string loopbackRoom;
        private static ushort loopbackPort;
        private static Task<(string Room, ulong Key)> roomCheck;
        private static float roomDeadline;

        // Worker owns no Unity objects. Discard a late result on session or port changes.
        private static Task<(string Room, ulong Key)> BeginCheck(ushort port) =>
            Task.Run(() => Identify(port));

        private static (string Room, ulong Key) Identify(ushort port)
        {
            try
            {
                bool found = LoopbackRoom.TryIdentify(port, out var room, out ulong key);
                return found ? (room, key) : default;
            }
            catch (Exception) { return default; }
        }

        private static float nextRead, nextLocalText, nextRoomCheck;
        private static string lastTransportError;

        private sealed class Peer
        {
            internal readonly ulong Id, GameClientId;
            internal readonly bool IsLoopback;
            internal readonly PlayerControllerB Player;
            internal bool Link, SentHello, SawHello, NeedsState;
            internal float NextHello, NextState, NextAction, NextText;

            internal Peer(ulong id, PlayerControllerB player, bool isLoopback = false)
            {
                Id = id;
                GameClientId = player.actualClientId;
                Player = player;
                IsLoopback = isLoopback;
            }

            internal bool Matches(PlayerControllerB p)
            {
                if (p == null || !p.isPlayerControlled || !ReferenceEquals(p, Player)) return false;
                return IsLoopback ? LoopbackPlayer(Id, out var bound) && ReferenceEquals(bound, p) :
                    p.playerSteamId == Id && p.actualClientId == GameClientId;
            }

            internal void Forget() => EmotePatch.ClearPeer(Player, IsLoopback ? (ulong?)null : Id);

            internal void SetLink(bool up)
            {
                Link = up;
                SentHello = SawHello = false;
                NeedsState = true;
                NextHello = NextState = NextAction = NextText = 0;
            }

            internal bool Consented => Link && SentHello && SawHello;
        }

        internal static void Tick()
        {
            var network = NetworkManager.Singleton;
            var session = network != null && network.IsListening ? network.CustomMessagingManager : null;
            if (!ReferenceEquals(session, gameSession))
            {
                Detach();
                gameSession = session;
            }

            var player = GameValues.localPlayerController;
            EmoteKeybindPatch.Bind(player != null && player.isPlayerControlled && player.IsOwner ? player : null);
            if (session == null || failed) return;

            var game = GameNetworkManager.Instance;
            if (game == null)
            {
                ClearScope();
                return;
            }

            try
            {
                if (loopbackMode != game.disableSteam)
                {
                    ClearScope();
                    loopbackMode = game.disableSteam;
                }
                if (loopbackMode)
                {
                    TickLoopback(network, player, Time.unscaledTime);
                    return;
                }
                if (!SteamClient.IsValid || !SteamClient.IsLoggedOn)
                {
                    ClearScope();
                    return;
                }
                ulong local = SteamClient.SteamId;
                if (local == 0) return;
                if (steamId != local)
                {
                    ClearScope();
                    steamId = local;
                }
                TickSteam(game.currentLobby, player, Time.unscaledTime);
            }
            catch (Exception ex) { FailDirect(ex); }
        }

        private static bool LoopbackPlayer(ulong id, out PlayerControllerB p)
        {
            p = null;
            var round = StartOfRound.Instance;
            var players = round?.allPlayerScripts;
            if (players == null || round.ClientPlayerList == null ||
                !round.ClientPlayerList.TryGetValue(id, out int slot) ||
                slot < 0 || slot >= players.Length) return false;
            foreach (var entry in round.ClientPlayerList)
                if (entry.Value == slot && entry.Key != id) return false;
            p = players[slot];
            return p != null && p.isPlayerControlled && p.IsSpawned;
        }

        private static void TickLoopback(NetworkManager network, PlayerControllerB player, float now)
        {
            // Only an actual IPv4 loopback game. Nonlocal LAN stays local-only.
            if (network == null || !network.IsConnectedClient ||
                network.NetworkConfig?.NetworkTransport is not UnityTransport gameTransport ||
                gameTransport.ConnectionData.Address != "127.0.0.1" ||
                player == null || !player.IsOwner ||
                !LoopbackPlayer(network.LocalClientId, out var mine) || !ReferenceEquals(mine, player))
            {
                if (loopbackPort != 0 || roomCheck != null) ClearScope();
                return;
            }

            ushort port = gameTransport.ConnectionData.Port;
            if (port != loopbackPort)
            {
                ClearScope();
                loopbackPort = port;
            }
            if (roomCheck != null && now >= roomDeadline)
            {
                // Fail closed without queueing additional work behind a stalled query.
                if (loopbackRoom == null && !roomCheck.IsCompleted) return;
                var stale = roomCheck;
                ClearScope();
                loopbackPort = port;
                if (!stale.IsCompleted) roomCheck = stale;
                else nextRoomCheck = now + 0.75f;
                return;
            }
            if (roomCheck != null && roomCheck.IsCompleted)
            {
                var (room, key) = roomCheck.GetAwaiter().GetResult();
                roomCheck = null;
                if (room != loopbackRoom)
                {
                    ClearScope();
                    loopbackPort = port;
                    if (room != null)
                    {
                        loopbackRoom = room;
                        lobbyId = key;
                        Plugin.Logger.LogInfo("BetterEmotes direct local loopback scope ready");
                    }
                }
                nextRoomCheck = now + 0.75f;
            }
            if (roomCheck == null && now >= nextRoomCheck)
            {
                roomDeadline = now + 0.75f;
                roomCheck = BeginCheck(port);
            }
            // Never pump a previously identified pipe while rechecking its binding.
            if (roomCheck != null || loopbackRoom == null) return;

            ulong local = network.LocalClientId;
            remove.Clear();
            foreach (var pair in peers)
                if (!pair.Value.Matches(pair.Value.Player)) remove.Add(pair.Key);
            foreach (ulong id in remove)
            {
                peers[id].Forget();
                peers.Remove(id);
            }

            // The vanilla roster is authoritative for ID -> array slot, including older occupants
            // whose PlayerControllerB.actualClientId was never written on this local machine.
            foreach (var entry in StartOfRound.Instance.ClientPlayerList)
                if (entry.Key != local && !peers.ContainsKey(entry.Key) && !remove.Contains(entry.Key) &&
                    LoopbackPlayer(entry.Key, out var p) && !p.IsOwner)
                    peers.Add(entry.Key, new Peer(entry.Key, p, true));

            TickTransport(local, player, now);
        }

        private static void TickSteam(Lobby? lobby, PlayerControllerB player, float now)
        {
            if (lobby.HasValue && (ulong)lobby.Value.Id != 0)
            {
                var room = lobby.Value;
                ulong id = room.Id;
                if (lobbyId != id)
                {
                    ClearScope();
                    steamId = SteamClient.SteamId;
                    lobbyId = id;
                }
                if (!lobbyPresent)
                {
                    room.SetMemberData(MemberKey, MemberVersion);
                    lobbyPresent = true;
                    nextRead = 0;
                }
                if (now >= nextRead)
                {
                    nextRead = now + 0.75f;
                    optedIn.Clear();
                    foreach (var member in room.Members)
                    {
                        ulong peer = member.Id;
                        if (peer != 0 && peer != steamId && room.GetMemberData(member, MemberKey) == MemberVersion)
                            optedIn.Add(peer);
                    }
                }
            }
            else if (lobbyPresent)
            {
                // V81 intentionally leaves the Steam lobby when play starts. Keep only the
                // already approved live game peers; no discovery outside that lobby.
                lobbyPresent = false;
                optedIn.IntersectWith(peers.Keys);
            }
            if (lobbyId == 0) return;

            if (optedIn.Count == 0 && peers.Count == 0) return;
            ReadRoster();
            bool localReady = player != null && player.IsOwner && live.TryGetValue(steamId, out var self) && ReferenceEquals(self, player);
            remove.Clear();
            replaced.Clear();
            foreach (var pair in peers)
            {
                bool same = live.TryGetValue(pair.Key, out var p) && pair.Value.Matches(p);
                if (same && localReady && optedIn.Contains(pair.Key)) continue;
                remove.Add(pair.Key);
                if (!same)
                {
                    replaced.Add(pair.Key);  // Revoke this old link before granting any replacement.
                    if (!lobbyPresent) optedIn.Remove(pair.Key);
                }
            }
            foreach (ulong id in remove)
            {
                peers[id].Forget();
                peers.Remove(id);
            }

            if (localReady)
                foreach (ulong id in optedIn)
                    if (!replaced.Contains(id) && !peers.ContainsKey(id) && live.TryGetValue(id, out var p))
                        peers.Add(id, new Peer(id, p));

            TickTransport(steamId, player, now);
        }

        private static void TickTransport(ulong local, PlayerControllerB player, float now)
        {
            if (peers.Count == 0)
            {
                DisposeTransport();
                return;
            }

            if (transport == null)
            {
                transport = loopbackMode ? (IPeerTransport)new LoopbackPipeTransport(loopbackRoom) : new SteamPeerTransport();
                transport.Connected += LinkUp;
                transport.Disconnected += LinkDown;
                transport.Received += Receive;
            }
            transport.Update(local, peers.Keys, now);
            if (transport.LastError != lastTransportError)
            {
                lastTransportError = transport.LastError;
                if (lastTransportError != null)
                    Plugin.Logger.LogWarning("BetterEmotes direct peer: " + lastTransportError);
            }
            foreach (var pair in peers)
            {
                var peer = pair.Value;
                SendHello(peer, now);
                if (!peer.Consented || !peer.NeedsState || now < peer.NextState) continue;
                peer.NextState = now + 0.50f;
                // A newly paired peer receives only my state, never a third player's state.
                int id = EmotePatch.Current(player);
                var sign = EmotePatch.CurrentSign(player);
                if (transport.TrySend(pair.Key, Packet(Action, id, null)) &&
                    (sign == null || transport.TrySend(pair.Key, Packet(Text, 0, sign))))
                    peer.NeedsState = false;
            }
        }

        private static void ReadRoster()
        {
            live.Clear();
            duplicates.Clear();
            var players = StartOfRound.Instance?.allPlayerScripts;
            if (players == null) return;
            foreach (var p in players)
            {
                if (p == null || !p.isPlayerControlled || p.playerSteamId == 0) continue;
                if (!live.TryAdd(p.playerSteamId, p)) duplicates.Add(p.playerSteamId);
            }
            foreach (ulong id in duplicates) live.Remove(id);
        }

        private static void LinkUp(ulong id)
        {
            if (!peers.TryGetValue(id, out var peer) || !peer.Matches(peer.Player)) return;
            peer.SetLink(true);
            SendHello(peer, Time.unscaledTime);
        }

        private static void SendHello(Peer peer, float now)
        {
            if (!peer.Link || peer.SentHello || now < peer.NextHello) return;
            peer.NextHello = now + 1f;
            peer.SentHello = transport.TrySend(peer.Id, Packet(Hello, 0, null));
        }

        private static void LinkDown(ulong id)
        {
            if (!peers.TryGetValue(id, out var peer)) return;
            peer.SetLink(false);
            peer.Forget();
        }

        internal static void Detach()
        {
            ClearScope();
            gameSession = null;
            failed = loopbackMode = false;
            nextLocalText = 0;
            EmotePatch.Clear();
        }

        private static void ClearScope()
        {
            DisposeTransport();
            foreach (var peer in peers.Values) peer.Forget();
            peers.Clear();
            optedIn.Clear();
            live.Clear();
            lobbyId = steamId = 0;
            lobbyPresent = false;
            roomCheck = null;
            loopbackRoom = null;
            loopbackPort = 0;
            nextRoomCheck = nextRead = 0;
        }

        private static void DisposeTransport()
        {
            if (transport == null) return;
            var old = transport;
            transport = null;
            old.Connected -= LinkUp;
            old.Disconnected -= LinkDown;
            old.Received -= Receive;
            old.Dispose();
            lastTransportError = null;
        }

        private static void FailDirect(Exception ex)
        {
            failed = true;
            Plugin.Logger.LogWarning("BetterEmotes direct pairing disabled for this session: " + ex.GetBaseException().Message);
            ClearScope();
        }

        internal static bool Direct(PlayerControllerB p)
        {
            foreach (var peer in peers.Values)
                if (peer.Player == p && peer.Consented && peer.Matches(p)) return true;
            return false;
        }

        internal static void Move(int id) => Send(Action, id, null);

        internal static bool FitsSignText(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            try { return WireEncoding.GetByteCount(value) <= MaxSignBytes; }
            catch (EncoderFallbackException) { return false; }
        }

        internal static bool Sign(PlayerControllerB player, string value)
        {
            float now = Time.unscaledTime;
            if (player == null || player != GameValues.localPlayerController || now < nextLocalText ||
                !EmotePatch.IsSign(EmotePatch.Current(player)) || !FitsSignText(value))
                return false;
            var bytes = WireEncoding.GetBytes(value);
            if (!EmotePatch.ApplySign(player, value, bytes)) return false;
            nextLocalText = now + TextSubmitInterval;
            Send(Text, 0, bytes);
            return true;
        }

        private static void Send(byte kind, int id, byte[] text)
        {
            if (transport == null) return;
            try
            {
                byte[] bytes = null;
                foreach (var pair in peers)
                {
                    var peer = pair.Value;
                    if (!peer.Consented || !peer.Matches(peer.Player)) continue;
                    // Replay the latest state after validation instead of sending on a stale binding.
                    if (peer.IsLoopback && roomCheck != null) { peer.NeedsState = true; continue; }
                    bytes ??= Packet(kind, id, text);
                    if (!transport.TrySend(pair.Key, bytes)) peer.NeedsState = true;
                }
            }
            catch (Exception ex) { FailDirect(ex); }
        }

        private static byte[] Packet(byte kind, int id, byte[] text)
        {
            var bytes = new byte[Header + (kind == Action ? 2 : text?.Length ?? 0)];
            bytes[0] = kind;
            for (int i = 0; i < 8; i++) bytes[1 + i] = (byte)(lobbyId >> (i * 8));
            if (kind == Action)
            {
                bytes[Header] = (byte)id;
                bytes[Header + 1] = (byte)(id >> 8);
            }
            else if (text != null)
                Buffer.BlockCopy(text, 0, bytes, Header, text.Length);
            return bytes;
        }

        private static void Receive(ulong sender, byte[] packet)
        {
            if (!peers.TryGetValue(sender, out var peer) || !peer.Link || !peer.Matches(peer.Player) ||
                packet == null || packet.Length < Header || packet.Length > Header + MaxSignBytes) return;

            ulong id = 0;
            for (int i = 0; i < 8; i++) id |= (ulong)packet[1 + i] << (i * 8);
            if (id != lobbyId) return;

            byte kind = packet[0];
            int length = packet.Length - Header;
            if (kind == Hello && length == 0)
            {
                if (!peer.SawHello && peer.IsLoopback)
                    Plugin.Logger.LogInfo($"BetterEmotes direct local paired client={peer.Id}");
                peer.SawHello = true;
                return;
            }
            if (!peer.Consented) return;
            var p = peer.Player;
            float now = Time.unscaledTime;
            if (kind == Action && length == 2)
            {
                int emote = packet[Header] | (packet[Header + 1] << 8);
                if (emote == 0) { EmotePatch.Apply(p, 0); return; }
                if (!EmotePatch.IsCustom(emote) || p.isPlayerDead) return;
                int current = EmotePatch.Current(p);
                if (current != (int)Emote.Sign || emote != (int)AltEmote.Sign_Text)
                {
                    if (now < peer.NextAction) return;
                    peer.NextAction = now + 0.10f;
                }
                EmotePatch.Apply(p, emote);
                return;
            }
            if (kind != Text || length == 0 || p.isPlayerDead || now < peer.NextText ||
                !EmotePatch.IsSign(EmotePatch.Current(p))) return;
            peer.NextText = now + TextReceiveInterval;
            try
            {
                string sign = WireEncoding.GetString(packet, Header, length);
                var text = new byte[length];
                Buffer.BlockCopy(packet, Header, text, 0, length);
                EmotePatch.ApplySign(p, sign, text);
            }
            catch (DecoderFallbackException) { }
        }
    }
}
