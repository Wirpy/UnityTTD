using System;
using System.Text;

namespace UnityTTD.Core
{
    /// <summary>Reads a plain WAV file, so that mods can bring their own sounds and music.</summary>
    public static class WavFile
    {
        /// <summary>
        /// The samples from -1 to 1, the channels taking turns. False if it is not an
        /// uncompressed WAV file of 8, 16, 24 or 32 bits.
        /// </summary>
        public static bool TryRead(byte[] data, out float[] samples, out int channels, out int rate)
        {
            samples = null;
            channels = rate = 0;
            if (data == null || data.Length < 12 || Tag(data, 0) != "RIFF" || Tag(data, 8) != "WAVE") return false;

            int format = 0, bits = 0, at = 12;
            while (at + 8 <= data.Length)
            {
                var tag = Tag(data, at);
                int length = BitConverter.ToInt32(data, at + 4);
                at += 8;
                if (length < 0) return false;
                length = Math.Min(length, data.Length - at);
                if (tag == "fmt " && length >= 16)
                {
                    format = BitConverter.ToUInt16(data, at);
                    channels = BitConverter.ToUInt16(data, at + 2);
                    rate = BitConverter.ToInt32(data, at + 4);
                    bits = BitConverter.ToUInt16(data, at + 14);
                    // The extended kind gives the real format further on.
                    if (format == 0xFFFE && length >= 26) format = BitConverter.ToUInt16(data, at + 24);
                }
                else if (tag == "data")
                {
                    bool whole = format == 1 && (bits == 8 || bits == 16 || bits == 24 || bits == 32);
                    bool fraction = format == 3 && bits == 32;
                    if ((!whole && !fraction) || channels < 1 || channels > 2 || rate < 1000 || rate > 192000) return false;
                    int size = bits / 8;
                    samples = new float[length / (size * channels) * channels];
                    for (int i = 0; i < samples.Length; i++)
                    {
                        int from = at + i * size;
                        if (fraction) samples[i] = BitConverter.ToSingle(data, from);
                        else if (size == 1) samples[i] = (data[from] - 128) / 128f;
                        else if (size == 2) samples[i] = BitConverter.ToInt16(data, from) / 32768f;
                        else if (size == 3) samples[i] = (data[from] << 8 | data[from + 1] << 16 | data[from + 2] << 24) / 2147483648f;
                        else samples[i] = BitConverter.ToInt32(data, from) / 2147483648f;
                    }
                    return samples.Length > 0;
                }
                // Chunks start on even bytes.
                at += length + (length & 1);
            }
            return false;
        }

        private static string Tag(byte[] data, int at) => Encoding.ASCII.GetString(data, at, 4);
    }
}
