using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace BetterEmote.Netcode
{
    internal static class LoopbackRoom
    {
        // Windows UDP bind identity is read-only. It distinguishes a rehost on the same port.
        private const int AF_INET = 2, UDP_TABLE_OWNER_MODULE = 2, ERROR_INSUFFICIENT_BUFFER = 122;
        private const int MaxTableBytes = 2 * 1024 * 1024;
        private const uint LoopbackV4 = 0x0100007f; // Windows x64 in_addr for 127.0.0.1
        private const string GameProcess = "Lethal Company";

        [StructLayout(LayoutKind.Sequential)]
        private struct Row
        {
            internal uint Address, Port, Pid;
            internal long Created;
            internal uint Flags;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            internal ulong[] ModuleInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TableStart
        {
            internal uint Count;
            internal Row First;
        }

        private static readonly int TableOffset = (int)Marshal.OffsetOf<TableStart>(nameof(TableStart.First));
        private static readonly int RowSize = Marshal.SizeOf<Row>();
        private static readonly int TimeOffset = (int)Marshal.OffsetOf<Row>(nameof(Row.Created));

        [DllImport("iphlpapi.dll")]
        private static extern uint GetExtendedUdpTable(IntPtr output, ref int bytes,
            [MarshalAs(UnmanagedType.Bool)] bool sorted, int addressFamily, int tableClass, uint reserved);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ProcessIdToSessionId(uint pid, out uint session);

        internal static bool SameDesktopGame(uint pid)
        {
            if (pid == 0 || pid > int.MaxValue) return false;
            try
            {
                if (!ProcessIdToSessionId(pid, out uint peerSession) || !ProcessIdToSessionId(GetCurrentProcessId(), out uint currentSession) || peerSession != currentSession) return false;
                using var candidate = Process.GetProcessById((int)pid);
                return
                    string.Equals(System.IO.Path.GetFileNameWithoutExtension(candidate.ProcessName), GameProcess, StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }  // The game may have just exited.
            catch (InvalidOperationException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        internal static bool TryIdentify(ushort port, out string room, out ulong key)
        {
            room = null;
            key = 0;
            if (port == 0 || Environment.OSVersion.Platform != PlatformID.Win32NT || !BitConverter.IsLittleEndian)
                return false;

            int bytes = 0;
            if (GetExtendedUdpTable(IntPtr.Zero, ref bytes, false, AF_INET, UDP_TABLE_OWNER_MODULE, 0) != ERROR_INSUFFICIENT_BUFFER ||
                bytes < TableOffset || bytes > MaxTableBytes) return false;
            IntPtr table = Marshal.AllocHGlobal(bytes);
            try
            {
                int capacity = bytes;
                if (GetExtendedUdpTable(table, ref bytes, false, AF_INET, UDP_TABLE_OWNER_MODULE, 0) != 0) return false;
                int count = Marshal.ReadInt32(table);
                if (count <= 0 || count > (capacity - TableOffset) / RowSize) return false;

                uint pid = 0;
                long created = 0;
                for (int i = 0; i < count; i++)
                {
                    IntPtr row = IntPtr.Add(table, TableOffset + i * RowSize);
                    uint address = unchecked((uint)Marshal.ReadInt32(row));
                    if (address != LoopbackV4 && address != 0) continue;
                    int networkPort = Marshal.ReadInt32(row, 4);
                    ushort boundPort = (ushort)(((networkPort & 0xff) << 8) | ((networkPort >> 8) & 0xff));
                    if (boundPort != port) continue;
                    // Multiple binds (including an ambiguous wildcard bind) fail closed.
                    if (pid != 0) return false;
                    pid = unchecked((uint)Marshal.ReadInt32(row, 8));
                    created = Marshal.ReadInt64(row, TimeOffset);
                    if (pid == 0 || created <= 0) return false;
                }
                if (!SameDesktopGame(pid)) return false;
                room = string.Format(CultureInfo.InvariantCulture, "{0:x4}-{1:x8}-{2:x16}", port, pid, created);
                // The full binding identity also appears in the private pipe's name.
                unchecked
                {
                    key = 14695981039346656037UL;
                    foreach (char c in room) key = (key ^ c) * 1099511628211UL;
                }
                return key != 0;
            }
            finally { Marshal.FreeHGlobal(table); }
        }
    }
}
