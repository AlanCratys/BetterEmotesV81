using System;
using System.Collections.Generic;

namespace BetterEmote.Netcode
{
    internal interface IPeerTransport : IDisposable
    {
        string LastError { get; }
        event Action<ulong> Connected;
        event Action<ulong> Disconnected;
        event Action<ulong, byte[]> Received;
        void Update(ulong localId, IEnumerable<ulong> allowedIds, double monotonicSeconds);
        bool TrySend(ulong peer, byte[] payload);
    }
}
