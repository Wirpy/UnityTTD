using System;
using System.IO;

namespace UnityTTD.Core
{
    /// <summary>
    /// Unpacks .xz data (LZMA2), which .NET cannot do by itself. Written from the published
    /// descriptions of the two formats. Checksums are not verified: whatever comes out is
    /// checked as it is read.
    /// </summary>
    internal static class XzDecoder
    {
        public static byte[] Unpack(byte[] data, int largest)
        {
            try
            {
                return new Decoder(data, largest).Stream();
            }
            catch (IndexOutOfRangeException error)
            {
                throw new InvalidDataException("The compressed data is cut short or damaged.", error);
            }
        }

        private sealed class Decoder
        {
            private readonly byte[] input;
            private readonly int largest;
            private int at;
            private byte[] output = new byte[1 << 16];
            private int length;
            /// <summary>Where the part that may be copied from begins.</summary>
            private int dictionaryStart;

            // The range coder.
            private uint range, code;

            // The model, reset now and then.
            private int lc, lp, pb, state, rep0, rep1, rep2, rep3;
            private ushort[] literals, isMatch, isRep, isRepG0, isRepG1, isRepG2, isRep0Long, posSlot, posSpecial, align;
            private LengthModel matchLength, repLength;

            private sealed class LengthModel
            {
                public readonly ushort[] Choice = New(2), Low = New(16 << 3), Mid = New(16 << 3), High = New(256);
            }

            public Decoder(byte[] input, int largest)
            {
                this.input = input;
                this.largest = largest;
            }

            public byte[] Stream()
            {
                byte[] magic = { 0xFD, 0x37, 0x7A, 0x58, 0x5A, 0x00 };
                for (int i = 0; i < magic.Length; i++)
                {
                    if (input[i] != magic[i]) throw new InvalidDataException("This is not xz data.");
                }
                int check = input[7] & 15;
                int checkSize = check == 0 ? 0 : 4 << ((check - 1) / 3);
                at = 12;
                // A block header starts with its size; the index after the last block with 0.
                while (input[at] != 0)
                {
                    int start = at;
                    int headerSize = (input[at] + 1) * 4;
                    int flags = input[at + 1];
                    at += 2;
                    if ((flags & 3) != 0) throw new InvalidDataException("Only plain LZMA2 is understood.");
                    if ((flags & 0x40) != 0) Number();
                    if ((flags & 0x80) != 0) Number();
                    if (Number() != 0x21) throw new InvalidDataException("Only plain LZMA2 is understood.");
                    at = start + headerSize;
                    int dataStart = at;
                    Chunks();
                    at += (4 - (at - dataStart) % 4) % 4;
                    at += checkSize;
                }
                var result = new byte[length];
                Array.Copy(output, result, length);
                return result;
            }

            private long Number()
            {
                long value = 0;
                for (int shift = 0; shift < 63; shift += 7)
                {
                    byte next = input[at++];
                    value |= (long)(next & 0x7F) << shift;
                    if ((next & 0x80) == 0) return value;
                }
                throw new InvalidDataException("A number in the data is too long.");
            }

            private void Chunks()
            {
                bool haveModel = false;
                while (true)
                {
                    int control = input[at++];
                    if (control == 0) return;
                    if (control < 0x80)
                    {
                        if (control > 2) throw new InvalidDataException("The compressed data is damaged.");
                        if (control == 1) dictionaryStart = length;
                        int size = (input[at] << 8 | input[at + 1]) + 1;
                        at += 2;
                        Grow(size);
                        Array.Copy(input, at, output, length, size);
                        at += size;
                        length += size;
                        continue;
                    }

                    int unpacked = ((control & 0x1F) << 16 | input[at] << 8 | input[at + 1]) + 1;
                    int packed = (input[at + 2] << 8 | input[at + 3]) + 1;
                    at += 4;
                    int reset = (control >> 5) & 3;
                    if (reset >= 2)
                    {
                        int properties = input[at++];
                        if (properties >= 9 * 5 * 5) throw new InvalidDataException("The compressed data is damaged.");
                        lc = properties % 9;
                        lp = properties / 9 % 5;
                        pb = properties / 45;
                        if (lc + lp > 4) throw new InvalidDataException("The compressed data is damaged.");
                        haveModel = true;
                    }
                    if (!haveModel) throw new InvalidDataException("The compressed data is damaged.");
                    if (reset >= 1) Reset();
                    if (reset == 3) dictionaryStart = length;

                    int end = at + packed;
                    // The first byte of the range coder is always 0.
                    at++;
                    range = 0xFFFFFFFF;
                    code = 0;
                    for (int i = 0; i < 4; i++) code = code << 8 | input[at++];
                    Grow(unpacked);
                    Lzma(length + unpacked);
                    at = end;
                }
            }

            private void Grow(int more)
            {
                if ((long)length + more > largest) throw new InvalidDataException("That file unpacks to more than is allowed.");
                if (length + more <= output.Length) return;
                int size = output.Length;
                while (size < length + more) size *= 2;
                Array.Resize(ref output, size);
            }

            private static ushort[] New(int count)
            {
                var probabilities = new ushort[count];
                for (int i = 0; i < count; i++) probabilities[i] = 1024;
                return probabilities;
            }

            private void Reset()
            {
                state = rep0 = rep1 = rep2 = rep3 = 0;
                literals = New(0x300 << (lc + lp));
                isMatch = New(12 << 4);
                isRep = New(12);
                isRepG0 = New(12);
                isRepG1 = New(12);
                isRepG2 = New(12);
                isRep0Long = New(12 << 4);
                posSlot = New(4 << 6);
                posSpecial = New(115);
                align = New(16);
                matchLength = new LengthModel();
                repLength = new LengthModel();
            }

            private void Normalise()
            {
                if (range >= 1u << 24) return;
                range <<= 8;
                code = code << 8 | input[at++];
            }

            private int Bit(ushort[] model, int index)
            {
                Normalise();
                uint probability = model[index];
                uint bound = (range >> 11) * probability;
                if (code < bound)
                {
                    range = bound;
                    model[index] = (ushort)(probability + ((2048 - probability) >> 5));
                    return 0;
                }
                range -= bound;
                code -= bound;
                model[index] = (ushort)(probability - (probability >> 5));
                return 1;
            }

            private int Direct(int bits)
            {
                int result = 0;
                while (bits-- > 0)
                {
                    Normalise();
                    range >>= 1;
                    int bit = code >= range ? 1 : 0;
                    if (bit == 1) code -= range;
                    result = result << 1 | bit;
                }
                return result;
            }

            private int Tree(ushort[] model, int offset, int bits)
            {
                int node = 1;
                for (int i = 0; i < bits; i++) node = node << 1 | Bit(model, offset + node);
                return node - (1 << bits);
            }

            private int ReverseTree(ushort[] model, int offset, int bits)
            {
                int node = 1, result = 0;
                for (int i = 0; i < bits; i++)
                {
                    int bit = Bit(model, offset + node);
                    node = node << 1 | bit;
                    result |= bit << i;
                }
                return result;
            }

            private int Length(LengthModel model, int position)
            {
                if (Bit(model.Choice, 0) == 0) return Tree(model.Low, position << 3, 3);
                if (Bit(model.Choice, 1) == 0) return 8 + Tree(model.Mid, position << 3, 3);
                return 16 + Tree(model.High, 0, 8);
            }

            private void Lzma(int end)
            {
                while (length < end)
                {
                    int since = length - dictionaryStart;
                    int position = since & ((1 << pb) - 1);
                    if (Bit(isMatch, state << 4 | position) == 0)
                    {
                        Literal(since);
                        continue;
                    }

                    int size;
                    if (Bit(isRep, state) == 0)
                    {
                        rep3 = rep2;
                        rep2 = rep1;
                        rep1 = rep0;
                        size = Length(matchLength, position);
                        state = state < 7 ? 7 : 10;
                        int slot = Tree(posSlot, Math.Min(size, 3) << 6, 6);
                        if (slot < 4) rep0 = slot;
                        else
                        {
                            int bits = (slot >> 1) - 1;
                            rep0 = (2 | (slot & 1)) << bits;
                            if (slot < 14) rep0 += ReverseTree(posSpecial, rep0 - slot, bits);
                            else
                            {
                                rep0 += Direct(bits - 4) << 4;
                                rep0 += ReverseTree(align, 0, 4);
                            }
                        }
                    }
                    else
                    {
                        if (Bit(isRepG0, state) == 0)
                        {
                            if (Bit(isRep0Long, state << 4 | position) == 0)
                            {
                                state = state < 7 ? 9 : 11;
                                Copy(1, end);
                                continue;
                            }
                        }
                        else
                        {
                            int distance;
                            if (Bit(isRepG1, state) == 0) distance = rep1;
                            else
                            {
                                if (Bit(isRepG2, state) == 0) distance = rep2;
                                else
                                {
                                    distance = rep3;
                                    rep3 = rep2;
                                }
                                rep2 = rep1;
                            }
                            rep1 = rep0;
                            rep0 = distance;
                        }
                        size = Length(repLength, position);
                        state = state < 7 ? 8 : 11;
                    }
                    Copy(size + 2, end);
                }
            }

            private void Copy(int size, int end)
            {
                if (rep0 < 0 || rep0 >= length - dictionaryStart || length + size > end) throw new InvalidDataException("The compressed data is damaged.");
                for (int i = 0; i < size; i++, length++) output[length] = output[length - rep0 - 1];
            }

            private void Literal(int since)
            {
                int previous = since > 0 ? output[length - 1] : 0;
                int table = 0x300 * (((since & ((1 << lp) - 1)) << lc) + (previous >> (8 - lc)));
                int symbol = 1;
                if (state >= 7)
                {
                    if (rep0 >= since) throw new InvalidDataException("The compressed data is damaged.");
                    int match = output[length - rep0 - 1];
                    while (symbol < 0x100)
                    {
                        int matchBit = (match >> 7) & 1;
                        match <<= 1;
                        int bit = Bit(literals, table + ((1 + matchBit) << 8) + symbol);
                        symbol = symbol << 1 | bit;
                        if (matchBit != bit) break;
                    }
                }
                while (symbol < 0x100) symbol = symbol << 1 | Bit(literals, table + symbol);
                output[length++] = (byte)symbol;
                state = state < 4 ? 0 : state < 10 ? state - 3 : state - 6;
            }
        }
    }
}
