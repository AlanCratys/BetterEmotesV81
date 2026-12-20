using System;
using System.IO;
using System.Text;

namespace BetterEmote.Netcode
{
    // The 1.5.8 patcher wraps a single primitive in a legacy serialization record.
    // Match only these two fixed layouts. Never deserialize objects or dispatch method names.
    internal static class LegacyFrame
    {
        internal const string Action = "Net.SyncAnimatorToOthers", Sign = "Net.SignEmoteText";
        internal const int MaxBytes = 384;
        internal const string Model = "Net.SyncVRState";
        internal const int RemoteIdleState = -1943278621;
        private static readonly UTF8Encoding Utf8 = new(false, true);

        // The 1.5.8 remote controller follows V81's vanilla state RPC. Its
        // emoteNumber alone does not transition the EmotesNoArms layer.
        internal static int RemoteState(int id) => id switch
        {
            3 => 174197606, 1003 => -1991160683,
            4 => -1811505467, 1004 => -1944167920,
            5 => -486429101, 6 => 2047410153,
            7 => 219139967, 8 => -1649356050,
            9 => -357047688, 10 => -1278720649, 1010 => 1823158038,
            _ => RemoteIdleState
        };

        internal static bool RewriteIdleState(int currentEmoteId, ref int animationState)
        {
            if (currentEmoteId == 0 || animationState != RemoteIdleState) return false;
            animationState = RemoteState(currentEmoteId);
            return true;
        }
        private static readonly byte[] Header = { 0,1,0,0,0,255,255,255,255,1,0,0,0,0,0,0,0 };
        private static readonly byte[] Number = { 4,1,0,0,0,12,83,121,115,116,101,109,46,73,110,116,51,50,
            1,0,0,0,7,109,95,118,97,108,117,101,0,8 };
        private static readonly byte[] StringRecord = { 6,1,0,0,0 };

        // The original client installs its remote controller only after learning
        // whether the player slot uses a VR model. The slot is not the NGO owner ID.
        internal static byte[] ModelFrame(ulong obj, bool toServer, ulong slot, bool vr, bool request = false)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Utf8);
            string method = (request ? "RequestedVRState" : "UpdateVRState") +
                (toServer ? "ServerRpc" : "ClientRpc");
            writer.Write(obj);
            writer.Write((ushort)2);
            writer.Write(method.Length);
            writer.Write(Encoding.Unicode.GetBytes(method));
            writer.Write(request ? 0 : 2);
            if (!request)
            {
                Primitive("System.Boolean", 1, 1);
                writer.Write(vr);
                writer.Write((byte)11);
                Primitive("System.UInt64", 16, 8);
                writer.Write(slot);
                writer.Write((byte)11);
            }
            return stream.ToArray();

            void Primitive(string type, byte code, int size)
            {
                writer.Write(false);
                writer.Write(38 + type.Length + size);
                writer.Write(Header);
                writer.Write((byte)4);
                writer.Write(1);
                writer.Write(type);
                writer.Write(1);
                writer.Write("m_value");
                writer.Write((byte)0);
                writer.Write(code);
            }
        }

        internal static byte[] Encode(ulong obj, bool toServer, int id, string text)
        {
            bool sign = text != null;
            string method = (sign ? "UpdateSignText" : "UpdateCurrentEmoteID") +
                (toServer ? "ServerRpc" : "ClientRpc");
            int count = sign ? Utf8.GetByteCount(text) : 0;
            if (sign && (count == 0 || count > EmoteSession.MaxSignBytes)) return null;
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Utf8);
            writer.Write(obj);
            writer.Write((ushort)(sign ? 3 : 4));
            writer.Write(method.Length);
            writer.Write(Encoding.Unicode.GetBytes(method));
            writer.Write(1);
            writer.Write(false);
            writer.Write(sign ? 24 + count + (count >= 128 ? 1 : 0) : 54);
            writer.Write(Header);
            writer.Write(sign ? StringRecord : Number);
            if (sign) writer.Write(text);
            else writer.Write(id);
            writer.Write((byte)11);
            return stream.ToArray();
        }

        internal static bool Decode(byte[] data, bool toServer, bool sign, out ulong obj, out int id, out string text)
        {
            obj = 0; id = 0; text = null;
            if (data == null || data.Length < 94 || data.Length > MaxBytes) return false;
            obj = BitConverter.ToUInt64(data, 0);
            if (sign)
            {
                // 10 bytes for object and component, UTF-16 method, count, flag, size, record header.
                int pos = 10 + 4 + 2 * "UpdateSignTextServerRpc".Length + 5 + 4 + Header.Length + StringRecord.Length;
                int len = data[pos++];
                if (len >= 128) len = (len & 127) | (data[pos++] << 7);
                if (len == 0 || len > EmoteSession.MaxSignBytes || pos + len + 1 != data.Length) return false;
                try { text = Utf8.GetString(data, pos, len); }
                catch (DecoderFallbackException) { return false; }
            }
            else id = BitConverter.ToInt32(data, data.Length - 5);
            // A canonical comparison also checks direction, method, component, type and all lengths.
            return data.AsSpan().SequenceEqual(Encode(obj, toServer, id, text));
        }
    }
}
