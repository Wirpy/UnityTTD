using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace UnityTTD.Core
{
    /// <summary>
    /// A host's address and port as a short code that is easy to read out. It is only the address
    /// written another way, so there is no service behind it, and over the internet the host
    /// still has to forward the port.
    /// </summary>
    public static class InviteCode
    {
        // No I, L, O or U, which are easily misread.
        private const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        private const int Length = 11;

        /// <returns>The code, or null if the address is not an IPv4 address.</returns>
        public static string Make(string address, int port)
        {
            if (port <= 0 || port > 65535 || address == null) return null;
            var trimmed = address.Trim();
            if (!IPAddress.TryParse(trimmed, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork || trimmed.Split('.').Length != 4) return null;

            ulong bits = 0;
            foreach (var part in ip.GetAddressBytes()) bits = (bits << 8) | (uint)part;
            bits = (bits << 16) | (ulong)port;

            var code = new StringBuilder();
            for (int shift = 45; shift >= 0; shift -= 5) code.Append(Letters[(int)((bits >> shift) & 31)]);
            code.Append(Check(code));
            return code.ToString().Insert(5, "-");
        }

        /// <summary>Reads a code back. Spaces, dashes and case do not matter.</summary>
        public static bool TryRead(string code, out string address, out int port)
        {
            address = null;
            port = 0;
            if (code == null) return false;
            var clean = new StringBuilder();
            foreach (var c in code.ToUpperInvariant())
            {
                if (c == ' ' || c == '-') continue;
                clean.Append(c == 'O' ? '0' : c == 'I' || c == 'L' ? '1' : c);
            }
            if (clean.Length != Length) return false;

            ulong bits = 0;
            for (int i = 0; i < Length - 1; i++)
            {
                int value = Letters.IndexOf(clean[i]);
                if (value < 0) return false;
                bits = (bits << 5) | (uint)value;
            }
            if (clean[Length - 1] != Check(clean) || bits >> 48 != 0) return false;
            port = (int)(bits & 0xFFFF);
            address = $"{(bits >> 40) & 255}.{(bits >> 32) & 255}.{(bits >> 24) & 255}.{(bits >> 16) & 255}";
            return port != 0;
        }

        /// <summary>Catches one wrong letter, or two neighbours swapped.</summary>
        private static char Check(StringBuilder code)
        {
            int sum = 0;
            for (int i = 0; i < Length - 1; i++) sum += Letters.IndexOf(code[i]) * (2 * i + 1);
            return Letters[sum & 31];
        }
    }
}
