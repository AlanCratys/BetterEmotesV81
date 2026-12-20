using BetterEmote.Assets;
using System.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BetterEmote.Netcode;
using BetterEmote.Patches;
using BetterEmote.Utils;
using GameNetcodeStuff;
using Steamworks;
using Steamworks.Data;
using Unity.Netcode;
using UnityEngine;

static class Checks
{
    static int count;
    static void Assert(bool value, string name)
    {
        if (!value) throw new Exception("FAIL " + name);
        Console.WriteLine("PASS " + name);
        count++;
    }

    static byte[] Packet(byte kind, ulong room, params byte[] payload)
    {
        var bytes = new byte[9 + payload.Length];
        bytes[0] = kind;
        for (int i = 0; i < 8; i++) bytes[1 + i] = (byte)(room >> (8 * i));
        Array.Copy(payload, 0, bytes, 9, payload.Length);
        return bytes;
    }

    static void Main()
    {
        var original = Convert.FromHexString("100000000000000004001D000000550070006400610074006500430075007200720065006E00740045006D006F0074006500490044005300650072007600650072005200700063000100000000360000000001000000FFFFFFFF010000000000000004010000000C53797374656D2E496E74333201000000076D5F76616C75650008090000000B");
        Assert(LegacyFrame.Decode(original, true, false, out var obj, out var action, out _) &&
            obj == 16 && action == 9, "original 1.5.8 kick packet");
        Assert(!LegacyFrame.Decode(original, false, false, out _, out _, out _), "wrong direction ignored");
        Assert(!LegacyFrame.Decode(original, true, true, out _, out _, out _), "wrong channel ignored");
        var model = LegacyFrame.ModelFrame(16, true, 1, false);
        var modelArgs = Convert.FromHexString("0200000000350000000001000000FFFFFFFF010000000000000004010000000E53797374656D2E426F6F6C65616E01000000076D5F76616C75650001000B003B0000000001000000FFFFFFFF010000000000000004010000000D53797374656D2E55496E74363401000000076D5F76616C7565001001000000000000000B");
        Assert(model.Length == 184 && model[8] == 2 && model.AsSpan(58).SequenceEqual(modelArgs),
            "original 1.5.8 model flag and player slot");
        Assert(LegacyFrame.ModelFrame(16, true, 1, false, true).Length == 68, "model request frame");
        var highSlotModel = LegacyFrame.ModelFrame(99, false, 15, true);
        Assert(highSlotModel.Length == 184 && highSlotModel[8] == 2 && BitConverter.ToUInt64(highSlotModel, 0) == 99,
            "high player slot model frame for expanded lobbies");
        var customIds = new[] { 3, 1003, 4, 1004, 5, 6, 7, 8, 9, 10, 1010 };
        var remoteHashes = customIds.Select(LegacyFrame.RemoteState).ToArray();
        Assert(remoteHashes.Distinct().Count() == customIds.Length &&
            remoteHashes.All(h => h != LegacyFrame.RemoteIdleState) &&
            LegacyFrame.RemoteState(0) == LegacyFrame.RemoteIdleState,
            "all 11 custom emotes map to distinct non-idle remote states");
        int animHash = LegacyFrame.RemoteIdleState;
        Assert(LegacyFrame.RewriteIdleState(9, ref animHash) && animHash == LegacyFrame.RemoteState(9),
            "idle animation hash rewritten to active custom emote state");
        int walkHash = 12345;
        Assert(!LegacyFrame.RewriteIdleState(9, ref walkHash) && walkHash == 12345,
            "non-idle animation hash left untouched");
        int idleZero = LegacyFrame.RemoteIdleState;
        Assert(!LegacyFrame.RewriteIdleState(0, ref idleZero) && idleZero == LegacyFrame.RemoteIdleState,
            "idle animation hash untouched when no custom emote active");
        foreach (string label in new[] { "A", "lan-be-81", "别开门", new string('字',64) })
        {
            var message = LegacyFrame.Encode(19, false, 0, label);
            Assert(LegacyFrame.Decode(message, false, true, out var target, out _, out var result)
                && result == label && target == 19, "sign UTF8 bytes " + Encoding.UTF8.GetByteCount(label));
            Assert(!Enumerable.Range(0, message.Length).Any(n => LegacyFrame.Decode(message[..n],
                false, true, out _, out _, out _)), "truncated sign rejected");
        }
        Assert(LegacyFrame.Encode(16, true, 0, new string('字',65)) == null, "oversized sign rejected");
        original[^1] = 0;
        Assert(!LegacyFrame.Decode(original, true, false, out _, out _, out _), "malformed record rejected");
        Assert(Motion.Kick(-1)==0 && Motion.Kick(0)==0 && Motion.Kick(.5f)==.5f && Motion.Kick(1)==1,
            "kick contact, swing and extension");
        Assert(Enumerable.Range(-100,201).All(i => Motion.Kick(i/100f)*Motion.Kick(-i/100f)==0),
            "one planted leg throughout alternating kicks");
        Assert(Motion.KickFootPitch(-70)==53 && Motion.KickFootPitch(-30)==53 && Motion.KickFootPitch(0)==53,
            "planted kick foot stays flat");
        Assert(Enumerable.Range(0,95).All(deg => Motion.KickFootPitch(deg+1)>=Motion.KickFootPitch(deg)),
            "kick foot pitch increases monotonically with shin angle");
        Assert(Enumerable.Range(0,61).All(deg => { float ank = Motion.KickFootPitch(deg)-deg; return ank>=35f && ank<=55f; }),
            "mid-swing ankle stays relaxed and never hyper-extends");
        Assert(Enumerable.Range(70,26).All(deg => { float ank = Motion.KickFootPitch(deg)-deg; return ank>=45f && ank<=58f; }),
            "extended kick foot follows the shin through horizontal");
        float Speed(float current, int id) => EmoteDefs.MovementSpeed(current, id, 0.5f, 0.34f);
        Assert(Enumerable.Range(0, 100).All(_ => Speed(5f, 9) == 1.7f), "repeated kicks always use the same base speed");
        Assert(Speed(4f, 9) == 1.36f && Speed(4f, 6) == 2f && Speed(4f, 0) == 4f && Speed(4f, 8) == 4f,
            "changed base speed follows dance switch, cancel and salute");
        Assert(EmoteDefs.MovementSpeed(5f, 9, 1f, 0f) == 0f && Speed(5f, 0) == 5f, "zero multiplier needs no division on cancel");

        Assert(!Motion.UseExternal(AssetSourceMode.BuiltIn, () => throw new Exception()), "BuiltIn never touches bundles");
        Assert(Motion.UseExternal(AssetSourceMode.Auto, () => true), "Auto selects a complete pair");
        Assert(!Motion.UseExternal(AssetSourceMode.Auto, () => false), "Auto falls back");
        Assert(!Motion.UseExternal(AssetSourceMode.ExternalOnly, () => false), "external load failure");
        const string up = "<Mouse>/scroll/up", down = "<Mouse>/scroll/down";
        Assert(Motion.WheelStep(120,up,down)==1 && Motion.WheelStep(-1,up,down)==-1, "wheel both directions");
        Assert(Motion.WheelStep(0,up,down)==0 && Motion.WheelStep(.01f,down,up)==-1, "wheel idle and reversed bindings");
        Assert(Motion.WheelStep(120,"<Keyboard>/e",down)==0 && Motion.WheelStep(-120,up,"")==0, "respect custom and disabled bindings");
        Assert(Motion.TurnPage(0,-1,2)==1 && Motion.TurnPage(1,1,2)==0 && Motion.TurnPage(0,1,1)==0, "page wrap");
        Assert(Motion.WheelChoice(0,1,10)==9 && Motion.WheelChoice(1,1,10)==10 &&
            Enumerable.Range(2,6).All(i=>Motion.WheelChoice(i,1,10)==0), "second page kick sign and six empty slots");
        Assert(Enumerable.Range(0,8).All(i=> Motion.Sector(i*45+22.5f)==i &&
            Motion.Sector(i*45-360)==i), "wheel centers and boundaries");
        Assert(Motion.Blend(float.NaN)==0 && Motion.Blend(0)==0 && Motion.Blend(.09f)==.5f &&
            Motion.Blend(1)==1, "pose blend limits");
        var clap = Motion.Clap(0);
        var alternate = Motion.Clap(1);
        Assert(clap.SequenceEqual(Motion.Clap(0)) && !clap.Take(1024).SequenceEqual(alternate.Take(1024)), "distinct repeatable claps");
        foreach (var samples in new[]{clap,alternate})
            Assert(samples.All(x=>Math.Abs(x)<=.88f) && samples.Max(x=>Math.Abs(x))>.8f &&
                Math.Abs(samples.Average())<.0001f, "PCM finite, centered and bounded");
        var self = new PlayerControllerB {playerSteamId=100, actualClientId=1, IsOwner=true};
        var peer = new PlayerControllerB {playerSteamId=200, actualClientId=0};
        var stock = new PlayerControllerB {playerSteamId=300, actualClientId=0};
        GameValues.localPlayerController = self;
        StartOfRound.Instance = new StartOfRound {allPlayerScripts = new[] {self, peer, stock}};
        GameNetworkManager.Instance = new GameNetworkManager {disableSteam=true};
        NetworkManager.Singleton = new NetworkManager();
        EmoteSession.Tick();
        EmotePatch.Apply(self, 10);
        Assert(EmoteSession.Sign(self, "local 签") && SteamPeerTransport.Latest == null, "LAN no sockets and local sign works");
        GameNetworkManager.Instance.disableSteam = false;
        SteamClient.SteamId = 100;
        var lobby = new Lobby(42, new ulong[] {100,200,300});
        GameNetworkManager.Instance.currentLobby = lobby;
        Time.unscaledTime = 2;
        EmoteSession.Tick();
        Assert(lobby.Writes == 1 && SteamPeerTransport.Latest == null, "member opt-in announced only by self; no opted peers opens no socket");
        lobby.SetRemote(200, "wrong");
        Time.unscaledTime = 3;
        EmoteSession.Tick();
        Assert(SteamPeerTransport.Latest == null, "different marker rejected");
        lobby.SetRemote(200, "1");
        Time.unscaledTime = 4;
        EmoteSession.Tick();
        var link = SteamPeerTransport.Latest;
        Assert(link != null && link.Authorized.SetEquals(new[] {200UL}) && link.Sent.Count == 1 && link.Sent[0].Payload[0] == 0x10, "only same-lobby opt-in connects, no action before consent");
        link.Inject(200, Packet(0x11,42,3,0));
        link.Inject(200, Packet(0x10,7));
        link.Inject(300, Packet(0x10,42));
        EmoteSession.Tick();
        Assert(link.Sent.Count == 1 && EmotePatch.Current(peer) == 0 && EmotePatch.Current(stock) == 0, "wrong lobby, unopted sender, and pre-hello action ignored");
        link.Inject(200, Packet(0x10,42));
        EmoteSession.Tick();
        Assert(link.Sent.Count == 3 && link.Sent[1].Payload.SequenceEqual(Packet(0x11,42,10,0)) &&
                link.Sent[2].Payload.SequenceEqual(Packet(0x12,42,Encoding.UTF8.GetBytes("local 签"))) &&
                link.Sent.All(x => x.Peer == 200), "direct handshake replays own active action then UTF-8 sign to opted peer only");
        link.Inject(200, Packet(0x11,42,10,0));
        link.Inject(200, Packet(0x12,42,Encoding.UTF8.GetBytes("peer-签")));
        link.Inject(200, Packet(0x12,42,Encoding.UTF8.GetBytes("second")));
        link.Inject(200, Packet(0x11,42,242,3)); // 1010
        EmoteSession.Tick();
        Assert(EmotePatch.Current(peer) == 1010 && EmotePatch.Current(stock) == 0 &&
                Encoding.UTF8.GetString(EmotePatch.CurrentSign(peer)) == "peer-签", "authenticated slot routing; bounded sign rate and 10 to 1010 preserves text");
        link.Inject(200, Packet(0x11,42,0,0));
        EmoteSession.Tick();
        Assert(EmotePatch.Current(peer) == 0 && EmotePatch.CurrentSign(peer) == null, "stop is not gated by sign/action throttles");
        GameNetworkManager.Instance.currentLobby = null;
        Time.unscaledTime = 5;
        EmoteSession.Tick();
        Assert(link.Authorized.SetEquals(new[] {200UL}), "vanilla lobby leave retains only live verified peer");
        link.CloseLink(200);
        EmoteSession.Tick();
        Assert(link.Sent.Last().Payload[0] == 0x10, "reconnected transport requires fresh hello");
        int sentBefore = link.Sent.Count;
        link.Inject(200, Packet(0x11,42,10,0));
        EmoteSession.Tick();
        Assert(EmotePatch.Current(peer) == 0 && link.Sent.Count == sentBefore, "reconnect cannot inherit prior consent");
        link.Inject(200, Packet(0x10,42));
        link.Inject(200, Packet(0x11,42,10,0));
        link.Inject(200, Packet(0x12,42,Encoding.UTF8.GetBytes("old")));
        EmoteSession.Tick();
        Assert(EmotePatch.Current(peer) == 10 && Encoding.UTF8.GetString(EmotePatch.CurrentSign(peer)) == "old" &&
                link.Sent.Count == sentBefore + 2, "new transport sees held sign without sender re-entering text");
        peer.playerSteamId = 400;
        EmoteSession.Tick();
        Assert(link.Disposed && EmotePatch.Current(peer) == 0 && EmotePatch.CurrentSign(peer) == null, "game slot replacement clears old state and closes its transport");
        peer.playerSteamId = 200;
        Time.unscaledTime = 6;
        EmoteSession.Tick();
        Assert(SteamPeerTransport.Latest == link && link.Disposed, "no new peer observation after lobby leave without authorization");
        EmoteSession.Detach();
        Assert(EmotePatch.Current(self) == 0 && EmotePatch.CurrentSign(self) == null, "session detach clears cached own state");
        var net = NetworkManager.Singleton;
        GameNetworkManager.Instance.disableSteam = true;
        net.IsConnectedClient = true;
        var udp = new Unity.Netcode.Transports.UTP.UnityTransport();
        net.NetworkTransport = udp;
        var slots = StartOfRound.Instance.ClientPlayerList;
        slots[1]=0; slots[2]=1;
        EmoteSession.Tick();
        Assert(LoopbackRoom.Began.Wait(3000) && LoopbackPipeTransport.Room == null, "binding runs asynchronously before opening a pipe");
        udp.ConnectionData.Port = 2222;
        EmoteSession.Tick();
        Assert(SpinWait.SpinUntil(()=>{EmoteSession.Tick();return LoopbackPipeTransport.Room=="2222";},3000), "changed port accepts only new binding");
        LoopbackRoom.Release.Set();
        Assert(LoopbackRoom.Finished.Wait(3000), "stale query completed");
        EmoteSession.Tick();
        Assert(LoopbackPipeTransport.Room=="2222" && LoopbackPipeTransport.Opens==1, "late binding discarded");
        slots[3]=1;
        EmoteSession.Tick();
        Assert(SteamPeerTransport.Latest.Disposed, "duplicate slot revoked");
        slots.Remove(3);
        EmoteSession.Tick();
        var livePipe=SteamPeerTransport.Latest;
        LoopbackRoom.Began.Reset(); LoopbackRoom.Release.Reset(); LoopbackRoom.Finished.Reset();
        LoopbackRoom.StallAll=true;
        Time.unscaledTime += 1;
        EmoteSession.Tick();
        Assert(LoopbackRoom.Began.Wait(3000), "periodic binding check started");
        Time.unscaledTime += 1;
        EmoteSession.Tick();
        Assert(livePipe.Disposed, "timed out check closes pipe");
        LoopbackRoom.Release.Set();
        Assert(LoopbackRoom.Finished.Wait(3000), "timed out check finished");
        EmoteSession.Tick();
        Assert(SteamPeerTransport.Latest==livePipe, "timeout cannot reopen stale pipe");
        EmoteSession.Detach();
        Console.WriteLine($"{count} offline assertions passed; transport simulated");
    }
}

namespace UnityEngine { public static class Time { public static float unscaledTime; } }
namespace Unity.Netcode
{
    public sealed class NetworkManager
    {
        public static NetworkManager Singleton;
        public ulong LocalClientId=1; public bool IsConnectedClient; public NetworkManager NetworkConfig=>this; public object NetworkTransport;
        public bool IsListening = true;
        public object CustomMessagingManager = new();
        // No custom messaging registration API: production code must not use one.
    }
}
namespace GameNetcodeStuff
{
    public sealed class PlayerControllerB
    {
        public bool IsSpawned=true; public bool IsOwner, isPlayerDead, isPlayerControlled = true;
        public ulong playerSteamId, actualClientId;
    }
}
public sealed class StartOfRound
{
    public static StartOfRound Instance;
    public Dictionary<ulong,int> ClientPlayerList=new(); public PlayerControllerB[] allPlayerScripts;
}
public sealed class GameNetworkManager
{
    public static GameNetworkManager Instance;
    public bool disableSteam;
    public Lobby? currentLobby;
}
namespace Steamworks
{
    public static class SteamClient
    {
        public static bool IsValid = true, IsLoggedOn = true;
        public static ulong SteamId;
    }
}
namespace Steamworks.Data
{
    public readonly struct Lobby
    {
        private sealed class Data { public int Writes; public readonly Dictionary<ulong,string> Members=new(); }
        private readonly Data data;
        public readonly ulong Id;
        public readonly (ulong Id, int Unused)[] Members;
        public int Writes => data.Writes;
        public Lobby(ulong id, ulong[] people) { data=new Data(); Id=id; Members=people.Select(x=>(x,0)).ToArray(); }
        public void SetMemberData(string key,string value) { data.Writes++; data.Members[100]=value; }
        public void SetRemote(ulong id,string value) { data.Members[id]=value; }
        public string GetMemberData((ulong Id,int Unused) member,string key) => data.Members.GetValueOrDefault(member.Id,"");
    }
}
namespace BetterEmote
{
    public static class Plugin { public static readonly Log Logger=new(); }
    public sealed class Log { public void LogInfo(string msg) {} public void LogWarning(string msg) => Console.WriteLine("WARNING "+msg); }
}
namespace BetterEmote.Utils
{
    public static class GameValues { public static PlayerControllerB localPlayerController; }
}
namespace BetterEmote.Patches
{
    public static class EmoteKeybindPatch { public static void Bind(PlayerControllerB p) { } }
    public static class EmotePatch
    {
        private sealed class State { public ulong SteamId; public int Id; public byte[] Text; }
        private static readonly Dictionary<PlayerControllerB,State> active=new();
        public static bool IsSign(int id) => id==10 || id==1010;
        public static bool IsCustom(int id) => id is >=3 and <=10 or 1003 or 1004 or 1010;
        public static int Current(PlayerControllerB p) => p != null && active.TryGetValue(p,out var s) && p.playerSteamId==s.SteamId ? s.Id : 0;
        public static byte[] CurrentSign(PlayerControllerB p) => IsSign(Current(p)) ? active[p].Text : null;
        public static bool Apply(PlayerControllerB p,int id)
        {
            if (id==0) return active.Remove(p);
            if (!active.TryGetValue(p,out var s) || s.SteamId!=p.playerSteamId)
                s=active[p]=new State{SteamId=p.playerSteamId};
            if (!IsSign(id)) s.Text=null;
            s.Id=id;
            return true;
        }
        public static bool ApplySign(PlayerControllerB p,string value,byte[] bytes)
        {
            if (!IsSign(Current(p))) return false;
            active[p].Text=bytes;
            return true;
        }
        public static void ClearPeer(PlayerControllerB p,ulong? id)
        {
            if (active.TryGetValue(p,out var s) && (!id.HasValue || s.SteamId==id)) active.Remove(p);
        }
        public static void Clear() => active.Clear();
    }
}
namespace BetterEmote.Netcode
{
    internal class SteamPeerTransport : IPeerTransport
    {
        internal static SteamPeerTransport Latest;
        internal readonly HashSet<ulong> Authorized=new(), Ready=new();
        internal readonly List<(ulong Peer,byte[] Payload)> Sent = new();
        internal readonly Queue<(ulong Peer,byte[] Payload)> Rx = new();
        internal bool Disposed;
        public string LastError => null;
        public event Action<ulong> Connected, Disconnected;
        public event Action<ulong,byte[]> Received;

        internal SteamPeerTransport() { Latest=this; }

        public void Update(ulong self,IEnumerable<ulong> allowed,double now)
        {
            Authorized.Clear();
            Authorized.UnionWith(allowed);
            foreach(var id in Ready.Where(id=>!Authorized.Contains(id)).ToArray()) CloseLink(id);
            foreach(var id in Authorized)
                if(Ready.Add(id)) Connected?.Invoke(id);
            // Deliberately allow the custom session to see unknown IDs here;
            // production adapter also enforces its own allowed sender/handle.
            while(Rx.TryDequeue(out var pair)) Received?.Invoke(pair.Peer,pair.Payload);
        }

        public bool TrySend(ulong peer, byte[] bytes)
        {
            if(!Ready.Contains(peer) || Disposed) return false;
            Sent.Add((peer, bytes));
            return true;
        }

        internal void CloseLink(ulong id)
        { if(Ready.Remove(id)) Disconnected?.Invoke(id); }

        internal void Inject(ulong peer,byte[] bytes) => Rx.Enqueue((peer,bytes));
        public void Dispose() { Disposed=true; Ready.Clear(); Authorized.Clear(); }
    }
}

namespace Unity.Netcode.Transports.UTP
{
    public class UnityTransport
    {
        public (string Address, ushort Port) ConnectionData=("127.0.0.1",1111);
    }
}
namespace BetterEmote.Netcode
{
    internal sealed class LoopbackPipeTransport : SteamPeerTransport
    {
        internal static string Room;
        internal static int Opens;
        internal LoopbackPipeTransport(string room) {Room=room; Opens++;}
    }
    internal static class LoopbackRoom
    {
        internal static ManualResetEventSlim Began=new(), Release=new(), Finished=new();
        internal static bool StallAll;
        internal static bool TryIdentify(ushort port,out string room,out ulong key)
        {
            if(port==1111 || StallAll)
            {
                Began.Set(); Release.Wait(5000); Finished.Set();
            }
            room=port.ToString(); key=port;
            return true;
        }
    }
}
