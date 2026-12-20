using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using Steamworks;
using Steamworks.Data;

namespace BetterEmote.Netcode
{
    // Main-thread transport only. Caller owns the lobby/session opt-in, protocol and snapshots.
    // Never use SteamClient.Init/Shutdown/RunCallbacks, NGO or the game's virtual port 0.
    internal sealed class SteamPeerTransport : IPeerTransport
    {
        internal const int MaxPayload = 256;
        private const int MaxPeers = 24;
        private const int Batch = 16;
        private const double RetrySeconds = 4, ConnectTimeout = 12;
        private readonly int port;
        private readonly HashSet<ulong> duplicate = new();
        private readonly HashSet<ulong> allow = new HashSet<ulong>();
        private readonly Dictionary<ulong, Link> links = new Dictionary<ulong, Link>();
        private readonly Dictionary<ulong, double> retries = new Dictionary<ulong, double>();
        private readonly List<ulong> sweep = new List<ulong>(MaxPeers);
        private readonly List<Link> pendingReady = new List<Link>(MaxPeers);
        private readonly List<ulong> pendingDown = new List<ulong>(MaxPeers);
        private readonly List<(Link Link, byte[] Bytes)> pendingData = new List<(Link, byte[])>();
        private Incoming listener;
        private BoundedPump pump;
        private IntPtr buffer;
        private ulong local;
        private double now, nextAttempt, nextListen;
        private bool disposed, failed;
        public event Action<ulong> Connected;
        public event Action<ulong> Disconnected;
        public event Action<ulong, byte[]> Received;
        public string LastError { get; private set; }

        internal SteamPeerTransport(int virtualPort = 481)
        {
            if (virtualPort <= 0 || virtualPort >= 1000) throw new ArgumentOutOfRangeException(nameof(virtualPort));
            port = virtualPort;
        }

        public void Update(ulong localSteamId, IEnumerable<ulong> allowedSteamIds, double monotonicSeconds)
        {
            if (disposed || failed) return;
            now = monotonicSeconds;
            try
            {
                if (localSteamId == 0 || !SteamClient.IsValid || (ulong)SteamClient.SteamId != localSteamId)
                {
                    Reset();
                    Dispatch();
                    return;
                }

                if (local != localSteamId)
                {
                    Reset();
                    Dispatch();
                    if (disposed) return;
                    local = localSteamId;
                }

                // Rebuild before pumping any messages. Duplicate IDs are ambiguous, fail closed.
                allow.Clear();
                duplicate.Clear();
                if (allowedSteamIds != null)
                    foreach (ulong peer in allowedSteamIds)
                    {
                        if (peer == 0 || peer == local || !((SteamId)peer).IsValid) continue;
                        if (!allow.Add(peer)) duplicate.Add(peer);
                        if (allow.Count > MaxPeers) { allow.Clear(); break; }
                    }
                if (duplicate.Count != 0) allow.ExceptWith(duplicate);

                sweep.Clear();
                foreach (var kv in links)
                    if (!allow.Contains(kv.Key) || (!kv.Value.Ready && now - kv.Value.Started >= ConnectTimeout))
                        sweep.Add(kv.Key);
                foreach (var peer in sweep) Drop(links[peer], true);
                sweep.Clear();
                foreach (var peer in retries.Keys) if (!allow.Contains(peer)) sweep.Add(peer);
                foreach (var peer in sweep) retries.Remove(peer);

                if (allow.Count != 0)
                {
                    if (pump == null)
                    {
                        pump = new BoundedPump();
                        buffer = Marshal.AllocHGlobal(Batch * IntPtr.Size);
                    }
                    if (listener == null && now >= nextListen)
                    {
                        nextListen = now + RetrySeconds;
                        var candidate = SteamNetworkingSockets.CreateRelaySocket<Incoming>(port);
                        if (candidate != null && (uint)candidate.Socket != 0)
                        {
                            candidate.Owner = this;
                            listener = candidate;
                            LastError = null;
                        }
                        else
                        {
                            LastError = "Steam could not open the mod's relay port.";
                            if (candidate != null) Safe(() => pump.ForgetSocket(candidate));
                        }
                    }
                    if (listener != null)
                    {
                        StartOne();
                        pump.Receive(listener, buffer, Batch);
                        // Only outgoing managers are separately polled; incoming share the owned socket's poll group.
                        sweep.Clear();
                        foreach (var kv in links)
                            if (kv.Value.Ready && kv.Value.Outgoing != null) sweep.Add(kv.Key);
                        foreach (var id in sweep)
                            if (links.TryGetValue(id, out var link) && link.Ready)
                                pump.Receive(link.Outgoing, buffer, 4);
                    }
                }
            }
            catch (Exception ex)
            {
                LastError = ex.GetBaseException().Message;
                failed = true;
                Reset();
            }
            Dispatch();
        }

        internal ulong[] ReadyPeers()
        {
            var ready = new List<ulong>();
            foreach (var link in links.Values)
                if (IsLive(link)) ready.Add(link.Peer);
            return ready.ToArray();
        }

        public bool TrySend(ulong peer, byte[] payload)
        {
            if (payload == null || payload.Length == 0 || payload.Length > MaxPayload ||
                !links.TryGetValue(peer, out var link) || !IsLive(link)) return false;
            try { return link.Handle.SendMessage(payload, SendType.Reliable) == Result.OK; }
            catch (Exception ex) { LastError = ex.GetBaseException().Message; return false; }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Reset();
            Dispatch();
        }

        private bool IsLive(Link link) =>
            !disposed && !failed && link.Ready && allow.Contains(link.Peer) &&
            links.TryGetValue(link.Peer, out var live) && ReferenceEquals(link, live);

        private void StartOne()
        {
            if (now < nextAttempt) return;
            foreach (ulong peer in allow)
            {
                if (peer <= local || links.ContainsKey(peer) ||
                    (retries.TryGetValue(peer, out double retry) && retry > now)) continue;
                nextAttempt = now + 0.33;
                retries[peer] = now + RetrySeconds;
                var manager = SteamNetworkingSockets.ConnectRelay<Outgoing>((SteamId)peer, port);
                if (manager == null) return;
                if ((uint)manager.Connection == 0) { pump.ForgetConnection(manager); return; }
                var link = new Link(peer, manager.Connection, manager, now);
                manager.Owner = this;
                manager.Link = link;
                links.Add(peer, link);
                return;
            }
        }

        private static ulong Identity(NetIdentity identity) => identity.IsSteamId ? (ulong)identity.SteamId : 0;

        private void IncomingConnecting(Incoming source, Connection connection, NetIdentity identity)
        {
            ulong peer = Identity(identity);
            // Override deliberately never calls SocketManager's permissive OnConnecting.
            if (disposed || failed || !ReferenceEquals(source, listener) || peer == 0 || peer >= local ||
                !allow.Contains(peer) || links.ContainsKey(peer))
            {
                Reject(source, connection);
                return;
            }
            var link = new Link(peer, connection, null, now);
            links.Add(peer, link);
            if (connection.Accept() != Result.OK) Drop(link, true);
        }

        private void IncomingConnected(Incoming source, Connection connection, ConnectionInfo info)
        {
            ulong peer = Identity(info.Identity);
            if (!ReferenceEquals(source, listener) || !allow.Contains(peer) ||
                !links.TryGetValue(peer, out var link) || link.Handle.Id != connection.Id || link.Outgoing != null)
            {
                Reject(source, connection);
                return;
            }
            source.ActivatePollGroup(connection, info);
            MarkReady(link);
        }

        private void IncomingDown(Incoming source, Connection connection, NetIdentity identity)
        {
            if (!ReferenceEquals(source, listener)) return;
            ulong id = Identity(identity);
            if (id != 0 && links.TryGetValue(id, out var link) && link.Handle.Id == connection.Id && link.Outgoing == null)
                Drop(link, false);
            else
            {
                // Steam may clear the remote identity on a terminal callback. Find this owned handle only.
                Link match = null;
                foreach (var candidate in links.Values)
                    if (candidate.Outgoing == null && candidate.Handle.Id == connection.Id)
                    { match = candidate; break; }
                if (match != null) Drop(match, false);
            }
        }

        private void OutgoingConnected(Outgoing source, Link link, NetIdentity identity)
        {
            if (!links.TryGetValue(link.Peer, out Link current) || !ReferenceEquals(current, link) ||
                !ReferenceEquals(link.Outgoing, source)) return;
            if (Identity(identity) != link.Peer || !allow.Contains(link.Peer)) { Drop(link, true); return; }
            MarkReady(link);
        }

        private void MarkReady(Link link)
        {
            if (link.Ready) return;
            link.Ready = true;
            pendingReady.Add(link);
        }

        private void Receive(Link link, IntPtr bytes, int count)
        {
            if (!IsLive(link) || count < 1 || count > MaxPayload || bytes == IntPtr.Zero) return;
            if (now - link.RateAt >= 1) { link.RateAt = now; link.Messages = 0; }
            if (++link.Messages > 48) return;
            var data = new byte[count];
            Marshal.Copy(bytes, data, 0, count);
            pendingData.Add((link, data));
        }

        private void Drop(Link link, bool close)
        {
            if (!links.TryGetValue(link.Peer, out Link current) || !ReferenceEquals(current, link)) return;
            links.Remove(link.Peer);
            if (link.ReadyReported) pendingDown.Add(link.Peer);
            link.Ready = false;
            if (allow.Contains(link.Peer)) retries[link.Peer] = now + RetrySeconds;
            if (link.Outgoing != null)
            {
                link.Outgoing.Owner = null;
                // V81 ConnectionManager doesn't clean up the registration when its remote closes.
                Safe(() => link.Outgoing.Close());
                Safe(() => pump?.ForgetConnection(link.Outgoing));
            }
            else if (close && listener != null)
                Reject(listener, link.Handle);
        }

        private static void Reject(Incoming source, Connection handle)
        {
            source.Connecting.Remove(handle);
            source.Connected.Remove(handle);
            Safe(() => handle.Close(false, 0, "BetterEmotes compatibility session ended"));
        }

        private void Reset()
        {
            foreach (var link in new List<Link>(links.Values)) Drop(link, true);
            if (listener != null)
            {
                var old = listener;
                listener = null;
                old.Owner = null;
                Safe(() => old.Close());
                Safe(() => pump?.ForgetSocket(old));
            }
            allow.Clear();
            retries.Clear();
            pendingData.Clear();
            pendingReady.Clear();
            if (buffer != IntPtr.Zero) { Marshal.FreeHGlobal(buffer); buffer = IntPtr.Zero; }
            pump = null;
            local = 0;
            nextAttempt = nextListen = 0;
        }

        private void Dispatch()
        {
            if (pendingDown.Count == 0 && pendingReady.Count == 0 && pendingData.Count == 0) return;
            var downs = pendingDown.ToArray(); pendingDown.Clear();
            var ups = pendingReady.ToArray(); pendingReady.Clear();
            var packets = pendingData.ToArray(); pendingData.Clear();
            // A removed formerly announced link always precedes its replacement's Connected.
            foreach (var id in downs) Invoke(() => Disconnected?.Invoke(id));
            foreach (var link in ups)
                if (IsLive(link))
                {
                    link.ReadyReported = true;
                    Invoke(() => Connected?.Invoke(link.Peer));
                }
            foreach (var item in packets)
                if (IsLive(item.Link))
                    Invoke(() => Received?.Invoke(item.Link.Peer, item.Bytes));
        }

        private void Invoke(Action callback)
        {
            try { callback(); }
            catch (Exception ex) { LastError = ex.GetBaseException().Message; }
        }

        private static void Safe(Action callback)
        {
            try { callback(); }
            catch { /* Best effort cleanup of this adapter's own handles only. */ }
        }

        private sealed class Link
        {
            internal readonly ulong Peer;
            internal readonly Connection Handle;
            internal readonly Outgoing Outgoing;
            internal readonly double Started;
            internal bool Ready, ReadyReported;
            internal double RateAt;
            internal int Messages;
            internal Link(ulong peer, Connection handle, Outgoing outgoing, double started)
            { Peer = peer; Handle = handle; Outgoing = outgoing; Started = RateAt = started; }
        }

        private sealed class Incoming : SocketManager
        {
            internal SteamPeerTransport Owner;
            public Incoming() { }
            public override void OnConnecting(Connection connection, ConnectionInfo info)
            {
                if (Owner == null) Reject(this, connection);
                else Owner.IncomingConnecting(this, connection, info.Identity);
            }
            public override void OnConnected(Connection connection, ConnectionInfo info)
            {
                if (Owner == null) Reject(this, connection);
                else Owner.IncomingConnected(this, connection, info);
            }
            internal void ActivatePollGroup(Connection connection, ConnectionInfo info) => base.OnConnected(connection, info);
            public override void OnDisconnected(Connection connection, ConnectionInfo info)
            {
                base.OnDisconnected(connection, info);
                Owner?.IncomingDown(this, connection, info.Identity);
            }
            public override void OnMessage(Connection connection, NetIdentity identity, IntPtr data,
                int size, long messageNum, long recvTime, int channel)
            {
                var owner = Owner;
                if (owner == null) return;
                ulong peer = Identity(identity);
                if (owner.links.TryGetValue(peer, out var link) && link.Handle.Id == connection.Id && link.Outgoing == null)
                    owner.Receive(link, data, size);
            }
        }

        private sealed class Outgoing : ConnectionManager
        {
            internal SteamPeerTransport Owner;
            internal Link Link;
            public Outgoing() { }
            public override void OnConnected(ConnectionInfo info)
            {
                base.OnConnected(info);
                if (Owner != null && Link != null) Owner.OutgoingConnected(this, Link, info.Identity);
            }
            public override void OnDisconnected(ConnectionInfo info)
            {
                base.OnDisconnected(info);
                if (Owner != null && Link != null) Owner.Drop(Link, false);
            }
            public override void OnMessage(IntPtr data, int size, long messageNum, long recvTime, int channel)
            {
                if (Owner != null && Link != null) Owner.Receive(Link, data, size);
            }
        }

        // The bundled V81 public Receive(int) recursively drains a full queue; it isn't a budget.
        // Use its exact private projection only for bounded receives, retaining its own pointer-release
        // logic in ReceiveMessage (finally). With different wrapper layouts, fail local-only.
        private sealed class BoundedPump
        {
            private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            private readonly FieldInfo pollGroup;
            private readonly MethodInfo coreProperty, poll, receive, releaseSocketMessage, releaseConnectionMessage;
            private readonly FieldInfo socketRegistry, connectionRegistry;
            private readonly object[] pollArgs = new object[3], consumeArgs = new object[1];

            internal BoundedPump()
            {
                var socks = typeof(SteamNetworkingSockets);
                coreProperty = socks.GetProperty("Internal", Static)?.GetGetMethod(true)
                    ?? throw new NotSupportedException("Steam sockets V81 accessor not found.");
                pollGroup = typeof(SocketManager).GetField("pollGroup", Instance)
                    ?? throw new NotSupportedException("Steam sockets V81 poll group not found.");
                var native = coreProperty.ReturnType;
                poll = Exact(native, "ReceiveMessagesOnPollGroup", typeof(int), pollGroup.FieldType, typeof(IntPtr), typeof(int));
                receive = Exact(native, "ReceiveMessagesOnConnection", typeof(int), typeof(Connection), typeof(IntPtr), typeof(int));
                releaseSocketMessage = Exact(typeof(SocketManager), "ReceiveMessage", typeof(void), typeof(IntPtr));
                releaseConnectionMessage = Exact(typeof(ConnectionManager), "ReceiveMessage", typeof(void), typeof(IntPtr));
                socketRegistry = Registry(socks, "SocketInterfaces", typeof(SocketManager));
                connectionRegistry = Registry(socks, "ConnectionInterfaces", typeof(ConnectionManager));
            }

            private static MethodInfo Exact(Type type, string name, Type result, params Type[] args)
            {
                var method = type.GetMethod(name, Instance, null, args, null);
                if (method == null || method.ReturnType != result) throw new NotSupportedException("Unexpected Steam V81 wrapper: " + name);
                return method;
            }

            private static FieldInfo Registry(Type sockets, string name, Type manager)
            {
                var field = sockets.GetField(name, Static);
                if (field == null || field.FieldType != typeof(Dictionary<,>).MakeGenericType(typeof(uint), manager))
                    throw new NotSupportedException("Unexpected Steam V81 wrapper: " + name);
                return field;
            }

            private static void Forget(FieldInfo registry, uint handle, object manager)
            {
                if (registry.GetValue(null) is IDictionary map && map.Contains(handle) &&
                    (map[handle] == null || ReferenceEquals(map[handle], manager))) map.Remove(handle);
            }

            internal void ForgetSocket(SocketManager manager) => Forget(socketRegistry, (uint)manager.Socket, manager);
            internal void ForgetConnection(ConnectionManager manager) => Forget(connectionRegistry, (uint)manager.Connection, manager);

            internal void Receive(SocketManager manager, IntPtr buffer, int count) =>
                Pump(poll, pollGroup.GetValue(manager), releaseSocketMessage, manager, buffer, count);
            internal void Receive(ConnectionManager manager, IntPtr buffer, int count) =>
                Pump(receive, manager.Connection, releaseConnectionMessage, manager, buffer, count);

            private void Pump(MethodInfo method, object handle, MethodInfo consume, object manager, IntPtr buffer, int count)
            {
                object core = coreProperty.Invoke(null, null) ?? throw new InvalidOperationException("Steam networking unavailable.");
                pollArgs[0] = handle;
                pollArgs[1] = buffer;
                pollArgs[2] = count;
                int messages = (int)method.Invoke(core, pollArgs);
                if (messages < 0) return;  // Native invalid/closing link, await its terminal callback.
                if (messages > count) throw new InvalidOperationException("Steam returned an invalid receive count.");
                for (int i = 0; i < messages; i++)
                {
                    var pointer = Marshal.ReadIntPtr(buffer, i * IntPtr.Size);
                    if (pointer == IntPtr.Zero) continue;
                    // The wrapper owns release in finally even when OnMessage throws.
                    consumeArgs[0] = pointer;
                    try { consume.Invoke(manager, consumeArgs); }
                    catch (TargetInvocationException) { /* Continue releasing the other returned buffers. */ }
                }
            }
        }
    }
}