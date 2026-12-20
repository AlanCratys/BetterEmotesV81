using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace BetterEmote.Netcode
{
    // Private Windows same-machine path. No game traffic, UDP binds or external process.
    // I/O is asynchronous. Only Update raises events or touches the game session.
    internal sealed class LoopbackPipeTransport : IPeerTransport
    {
        private const int MaxPayload = 256, MaxQueue = 16, MaxPeers = 24;
        private readonly string room, user;
        private readonly Dictionary<ulong, Link> links = new();
        private readonly Dictionary<ulong, double> retry = new();
        private readonly HashSet<ulong> wanted = new();
        private readonly List<ulong> remove = new();
        private ulong local;
        private bool disposed;
        public string LastError { get; private set; }
        public event Action<ulong> Connected;
        public event Action<ulong> Disconnected;
        public event Action<ulong, byte[]> Received;

        internal LoopbackPipeTransport(string room)
        {
            this.room = room;
            user = CurrentUserSid();
        }

        public void Update(ulong localId, IEnumerable<ulong> allowedIds, double now)
        {
            if (disposed) return;
            if (local != localId)
            {
                foreach (ulong id in new List<ulong>(links.Keys)) Drop(id);
                retry.Clear();
                local = localId;
            }

            wanted.Clear();
            foreach (ulong id in allowedIds)
                if (id != local) wanted.Add(id);
            if (wanted.Count > MaxPeers) wanted.Clear();

            remove.Clear();
            foreach (ulong id in links.Keys) if (!wanted.Contains(id)) remove.Add(id);
            foreach (ulong id in remove) Drop(id);
            remove.Clear();
            foreach (ulong id in retry.Keys) if (!wanted.Contains(id)) remove.Add(id);
            foreach (ulong id in remove) retry.Remove(id);

            foreach (ulong id in wanted)
            {
                if (!links.TryGetValue(id, out var link))
                {
                    if (retry.TryGetValue(id, out double next) && now < next) continue;
                    retry[id] = now + 0.75;
                    try { links.Add(id, new Link(Name(id), local < id, user, now)); }
                    catch (IOException ex) { LastError = ex.Message; }
                    continue;
                }
                if (!link.Opened.IsCompleted)
                {
                    if (now - link.Began > 5) Drop(id);
                    continue;
                }
                if (!link.Ready)
                {
                    if (!link.Opened.GetAwaiter().GetResult() || !link.LocalGameProcess(user))
                    {
                        Drop(id);
                        continue;
                    }
                    link.Ready = true;
                    LastError = null;
                    link.Reader = ReadFrame(link.Pipe, link.Token);
                    Connected?.Invoke(id);
                }
                if (link.Writer != null && link.Writer.IsCompleted)
                {
                    if (!link.Writer.GetAwaiter().GetResult()) { Drop(id); continue; }
                    link.Writer = null;
                }
                if (link.Writer == null && link.Writes.Count > 0)
                    link.Writer = WriteFrame(link.Pipe, link.Writes.Dequeue(), link.Token);
                if (link.Reader.IsCompleted)
                {
                    byte[] packet = link.Reader.GetAwaiter().GetResult();
                    if (packet == null) { Drop(id); continue; }
                    link.Reader = ReadFrame(link.Pipe, link.Token);
                    Received?.Invoke(id, packet);
                }
            }
        }

        private string Name(ulong id) => string.Format(CultureInfo.InvariantCulture,
            "Alan.BetterEmotes81.v1.{0}.{1}.{2:x16}.{3:x16}", user, room, Math.Min(local, id), Math.Max(local, id));

        public bool TrySend(ulong peer, byte[] payload)
        {
            if (disposed || payload == null || payload.Length == 0 || payload.Length > MaxPayload ||
                !links.TryGetValue(peer, out var link) || !link.Ready || link.Writes.Count >= MaxQueue)
                return false;

            var frame = new byte[payload.Length + 2];
            frame[0] = (byte)payload.Length;
            frame[1] = (byte)(payload.Length >> 8);
            Buffer.BlockCopy(payload, 0, frame, 2, payload.Length);
            link.Writes.Enqueue(frame);
            return true;
        }

        private void Drop(ulong id)
        {
            if (!links.TryGetValue(id, out var link)) return;
            links.Remove(id);
            link.Dispose();
            if (link.Ready) Disconnected?.Invoke(id);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (ulong id in new List<ulong>(links.Keys)) Drop(id);
            retry.Clear();
            wanted.Clear();
        }

        private sealed class Link : IDisposable
        {
            private readonly bool server;
            private readonly CancellationTokenSource cancel = new();
            internal readonly PipeStream Pipe;
            internal readonly double Began;
            internal readonly Queue<byte[]> Writes = new();
            internal readonly Task<bool> Opened;
            internal Task<bool> Writer;
            internal Task<byte[]> Reader;
            internal bool Ready;
            internal CancellationToken Token => cancel.Token;

            internal Link(string name, bool server, string currentUser, double now)
            {
                this.server = server;
                Began = now;
                Pipe = server ? MakeServer(name, currentUser) :
                    new NamedPipeClientStream(".", name, PipeDirection.InOut,
                        PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
                Opened = Open(Pipe, cancel.Token);
            }

            internal bool LocalGameProcess(string user)
            {
                uint pid;
                bool ok = server ? GetNamedPipeClientProcessId(Pipe.SafePipeHandle, out pid) :
                    GetNamedPipeServerProcessId(Pipe.SafePipeHandle, out pid);
                return ok && LoopbackRoom.SameDesktopGame(pid) && (server || HasOwner(Pipe.SafePipeHandle, user));
            }

            public void Dispose()
            {
                cancel.Cancel();
                Pipe.Dispose();
                // Unity Mono reads the registration's token in the native pipe
                // completion callback, even after cancellation and handle close.
                var pending = Task.WhenAll(Opened, (Task)Reader ?? Task.CompletedTask,
                    (Task)Writer ?? Task.CompletedTask);
                _ = pending.ContinueWith(_ => cancel.Dispose(), CancellationToken.None,
                    TaskContinuationOptions.None, TaskScheduler.Default);
            }
        }

        private static async Task<bool> Open(PipeStream pipe, CancellationToken cancel)
        {
            try
            {
                if (pipe is NamedPipeServerStream server)
                    await server.WaitForConnectionAsync(cancel).ConfigureAwait(false);
                else
                    await ((NamedPipeClientStream)pipe).ConnectAsync(1000, cancel).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when (PipeFailure(ex) || ex is TimeoutException) { return false; }
        }

        private static async Task<byte[]> ReadFrame(PipeStream pipe, CancellationToken cancel)
        {
            try
            {
                var header = new byte[2];
                if (!await ReadExactly(pipe, header, cancel).ConfigureAwait(false)) return null;
                int length = header[0] | (header[1] << 8);
                if (length < 1 || length > MaxPayload) return null;
                var bytes = new byte[length];
                return await ReadExactly(pipe, bytes, cancel).ConfigureAwait(false) ? bytes : null;
            }
            catch (Exception ex) when (PipeFailure(ex)) { return null; }
        }

        private static async Task<bool> ReadExactly(PipeStream pipe, byte[] buffer, CancellationToken cancel)
        {
            int used = 0;
            while (used < buffer.Length)
            {
                int got = await pipe.ReadAsync(buffer, used, buffer.Length - used, cancel).ConfigureAwait(false);
                if (got <= 0) return false;
                used += got;
            }
            return true;
        }

        private static async Task<bool> WriteFrame(PipeStream pipe, byte[] frame, CancellationToken cancel)
        {
            try
            {
                await pipe.WriteAsync(frame, 0, frame.Length, cancel).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when (PipeFailure(ex)) { return false; }
        }

        private static bool PipeFailure(Exception ex) =>
            ex is IOException or OperationCanceledException or InvalidOperationException or UnauthorizedAccessException;

        [StructLayout(LayoutKind.Sequential)]
        private struct SecurityAttributes
        {
            internal int Length;
            internal IntPtr Descriptor;
            [MarshalAs(UnmanagedType.Bool)] internal bool Inherit;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(
            string descriptor, uint revision, out IntPtr memory, out uint bytes);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafePipeHandle CreateNamedPipe(string name, uint openMode, uint pipeMode,
            uint maxInstances, uint outBytes, uint inBytes, uint timeout, ref SecurityAttributes security);
        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint id);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint id);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool OpenProcessToken(IntPtr process, uint desiredAccess, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetTokenInformation(IntPtr token, int kind, IntPtr info, int bytes, out int returned);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ConvertSidToStringSid(IntPtr sid, out IntPtr text);
        [DllImport("advapi32.dll")]
        private static extern uint GetSecurityInfo(SafePipeHandle handle, int objectType, uint information,
            out IntPtr owner, IntPtr group, IntPtr dacl, IntPtr sacl, out IntPtr descriptor);

        private static string SidString(IntPtr sid)
        {
            if (sid == IntPtr.Zero || !ConvertSidToStringSid(sid, out var raw)) return null;
            try { return Marshal.PtrToStringUni(raw); }
            finally { LocalFree(raw); }
        }

        private static string CurrentUserSid()
        {
            const uint TokenQuery = 8;
            const int TokenUser = 1;
            if (!OpenProcessToken(GetCurrentProcess(), TokenQuery, out var token))
                throw new IOException("Could not query the local Windows user.");
            try
            {
                GetTokenInformation(token, TokenUser, IntPtr.Zero, 0, out int needed);
                if (needed < IntPtr.Size || needed > 65536)
                    throw new IOException("Could not size the local Windows user token.");
                var buffer = Marshal.AllocHGlobal(needed);
                try
                {
                    if (!GetTokenInformation(token, TokenUser, buffer, needed, out _))
                        throw new IOException("Could not read the local Windows user SID.");
                    return SidString(Marshal.ReadIntPtr(buffer)) ??
                        throw new IOException("Could not format the local Windows user SID.");
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            finally { CloseHandle(token); }
        }

        private static bool HasOwner(SafePipeHandle handle, string expected)
        {
            const int KernelObject = 6;
            const uint OwnerInformation = 1;
            if (GetSecurityInfo(handle, KernelObject, OwnerInformation, out var owner,
                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out var descriptor) != 0) return false;
            try { return string.Equals(SidString(owner), expected, StringComparison.Ordinal); }
            finally { LocalFree(descriptor); }
        }

        private static NamedPipeServerStream MakeServer(string name, string user)
        {
            const uint Duplex = 3, Overlapped = 0x40000000, FirstInstance = 0x00080000, RejectRemote = 0x8;
            if (!ConvertStringSecurityDescriptorToSecurityDescriptor("O:" + user + "D:P(A;;GA;;;" + user + ")", 1, out var sd, out _))
                throw new IOException("Could not limit the local pipe to the current user (" + Marshal.GetLastWin32Error() + ").");
            try
            {
                var security = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), Descriptor = sd, Inherit = false };
                var handle = CreateNamedPipe(@"\\.\pipe\" + name, Duplex | Overlapped | FirstInstance, RejectRemote, 1, 4096, 4096, 0, ref security);
                if (handle == null || handle.IsInvalid)
                {
                    int error = Marshal.GetLastWin32Error();
                    handle?.Dispose();
                    throw new IOException("Could not create the private local pipe (" + error + ").");
                }
                try { return new NamedPipeServerStream(PipeDirection.InOut, true, false, handle); }
                catch { handle.Dispose(); throw; }
            }
            finally { LocalFree(sd); }
        }
    }
}
