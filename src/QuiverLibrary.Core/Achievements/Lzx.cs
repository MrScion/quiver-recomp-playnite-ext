using System;
using System.IO;

namespace QuiverLibrary.Core.Achievements
{
    /// <summary>
    /// Decompresses an LZX stream as Xbox 360 executables use it: the CAB variant, one stream from start to end without
    /// resets, in 32 KB frames. Written from Microsoft's description of the format ([MS-PATCH], "LZX DELTA").
    /// </summary>
    public sealed class Lzx
    {
        private const int FrameSize = 0x8000;
        private const int BlockVerbatim = 1;
        private const int BlockAligned = 2;
        private const int BlockUncompressed = 3;
        private const int LengthSymbols = 249;

        private static readonly int[] PositionSlots = { 30, 32, 34, 36, 38, 42, 50 }; // windows of 2^15 to 2^21 bytes
        private static readonly int[] ExtraBits = new int[50];
        private static readonly int[] PositionBase = new int[50];

        private readonly byte[] _in;
        private readonly byte[] _out;
        private readonly int _windowSize;
        private long _bit;

        static Lzx()
        {
            for (int slot = 0, position = 0; slot < ExtraBits.Length; slot++)
            {
                ExtraBits[slot] = slot < 4 ? 0 : Math.Min(17, slot / 2 - 1);
                PositionBase[slot] = position;
                position += 1 << ExtraBits[slot];
            }
        }

        private Lzx(byte[] input, int windowSize, int outputSize)
        {
            _in = input;
            _windowSize = windowSize;
            _out = new byte[outputSize];
        }

        /// <summary>Throws <see cref="InvalidDataException"/> when the stream is damaged.</summary>
        public static byte[] Decompress(byte[] input, int windowSize, int outputSize)
        {
            var bits = 15;
            while (bits <= 21 && 1 << bits != windowSize)
            {
                bits++;
            }

            if (bits > 21 || outputSize < 0)
            {
                throw new InvalidDataException("Bad LZX window or output size.");
            }

            return new Lzx(input, windowSize, outputSize).Run(PositionSlots[bits - 15]);
        }

        private byte[] Run(int positionSlots)
        {
            var mainLengths = new byte[256 + positionSlots * 8];
            var lengthLengths = new byte[LengthSymbols];
            var alignedLengths = new byte[8];
            int r0 = 1, r1 = 1, r2 = 1;
            var translationSize = Bits(1) == 0 ? 0 : (int)(Bits(16) << 16 | Bits(16));

            var at = 0;
            while (at < _out.Length)
            {
                var type = (int)Bits(3);
                var blockLength = (int)(Bits(16) << 8 | Bits(8));
                var end = at + blockLength;
                if (blockLength == 0 || end > _out.Length)
                {
                    throw Damaged();
                }

                if (type == BlockUncompressed)
                {
                    // Up to the next 16-bit word; a whole one when already there.
                    _bit = (_bit / 16 + 1) * 16;
                    var from = _bit / 8;
                    if (from + 12 + blockLength > _in.Length)
                    {
                        throw Damaged();
                    }

                    r0 = BitConverter.ToInt32(_in, (int)from);
                    r1 = BitConverter.ToInt32(_in, (int)from + 4);
                    r2 = BitConverter.ToInt32(_in, (int)from + 8);
                    Array.Copy(_in, from + 12, _out, at, blockLength);
                    _bit = (from + 12 + blockLength + (blockLength & 1)) * 8;
                    at = end;
                    continue;
                }

                if (type != BlockVerbatim && type != BlockAligned)
                {
                    throw Damaged();
                }

                Huffman aligned = null;
                if (type == BlockAligned)
                {
                    for (var i = 0; i < alignedLengths.Length; i++)
                    {
                        alignedLengths[i] = (byte)Bits(3);
                    }

                    aligned = new Huffman(alignedLengths);
                }

                ReadLengths(mainLengths, 0, 256);
                ReadLengths(mainLengths, 256, mainLengths.Length);
                var main = new Huffman(mainLengths);
                ReadLengths(lengthLengths, 0, lengthLengths.Length);
                var lengths = new Huffman(lengthLengths);

                while (at < end)
                {
                    var symbol = Symbol(main);
                    if (symbol < 256)
                    {
                        _out[at++] = (byte)symbol;
                    }
                    else
                    {
                        symbol -= 256;
                        var length = (symbol & 7) + 2;
                        if (length == 9)
                        {
                            length += Symbol(lengths);
                        }

                        int offset;
                        var slot = symbol >> 3;
                        switch (slot)
                        {
                            case 0:
                                offset = r0;
                                break;
                            case 1:
                                offset = r1;
                                r1 = r0;
                                r0 = offset;
                                break;
                            case 2:
                                offset = r2;
                                r2 = r0;
                                r0 = offset;
                                break;
                            default:
                                var extra = ExtraBits[slot];
                                offset = PositionBase[slot] - 2;
                                if (aligned != null && extra >= 3)
                                {
                                    offset += (int)Bits(extra - 3) << 3;
                                    offset += Symbol(aligned);
                                }
                                else
                                {
                                    offset += (int)Bits(extra);
                                }

                                r2 = r1;
                                r1 = r0;
                                r0 = offset;
                                break;
                        }

                        // A match stays in its block and its frame.
                        if (offset <= 0 || offset > at || offset > _windowSize || at + length > end || at % FrameSize + length > FrameSize)
                        {
                            throw Damaged();
                        }

                        for (var i = 0; i < length; i++, at++)
                        {
                            _out[at] = _out[at - offset];
                        }
                    }

                    // Every frame starts at a 16-bit word.
                    if (at % FrameSize == 0)
                    {
                        _bit = (_bit + 15) / 16 * 16;
                    }
                }

                if (_bit > _in.Length * 8L)
                {
                    throw Damaged();
                }
            }

            UndoCallTranslation(translationSize);
            return _out;
        }

        /// <summary>The x86 CALL (E8) preprocessing, when the stream says it was used.</summary>
        private void UndoCallTranslation(int translationSize)
        {
            if (translationSize == 0)
            {
                return;
            }

            for (var frame = 0; frame < _out.Length && frame / FrameSize < 32768; frame += FrameSize)
            {
                var last = Math.Min(FrameSize, _out.Length - frame) - 10;
                for (var i = 0; i < last; i++)
                {
                    var at = frame + i;
                    if (_out[at] != 0xE8)
                    {
                        continue;
                    }

                    var absolute = BitConverter.ToInt32(_out, at + 1);
                    if (absolute >= -at && absolute < translationSize)
                    {
                        var relative = absolute >= 0 ? absolute - at : absolute + translationSize;
                        for (var b = 0; b < 4; b++)
                        {
                            _out[at + 1 + b] = (byte)(relative >> (8 * b));
                        }
                    }

                    i += 4;
                }
            }
        }

        /// <summary>Code lengths, kept as differences from the previous block's and compressed with a small tree of their own.</summary>
        private void ReadLengths(byte[] lengths, int from, int to)
        {
            var preLengths = new byte[20];
            for (var i = 0; i < preLengths.Length; i++)
            {
                preLengths[i] = (byte)Bits(4);
            }

            var pre = new Huffman(preLengths);
            for (var i = from; i < to;)
            {
                var symbol = Symbol(pre);
                int run;
                byte value = 0;
                switch (symbol)
                {
                    case 17:
                        run = (int)Bits(4) + 4;
                        break;
                    case 18:
                        run = (int)Bits(5) + 20;
                        break;
                    case 19:
                        run = (int)Bits(1) + 4;
                        var delta = Symbol(pre);
                        if (delta > 16)
                        {
                            throw Damaged();
                        }

                        value = (byte)((lengths[i] - delta + 17) % 17);
                        break;
                    default:
                        run = 1;
                        value = (byte)((lengths[i] - symbol + 17) % 17);
                        break;
                }

                if (i + run > to)
                {
                    throw Damaged();
                }

                for (; run > 0; run--)
                {
                    lengths[i++] = value;
                }
            }
        }

        private int Symbol(Huffman tree)
        {
            var entry = tree.MaxLength == 0 ? 0 : tree.Table[Peek16() >> (16 - tree.MaxLength)];
            if (entry == 0)
            {
                throw Damaged();
            }

            _bit += entry & 31;
            return entry >> 5;
        }

        /// <summary>Up to 17 bits.</summary>
        private uint Bits(int count)
        {
            if (count > 16)
            {
                return Bits(count - 16) << 16 | Bits(16);
            }

            var value = count == 0 ? 0 : Peek16() >> (16 - count);
            _bit += count;
            return value;
        }

        /// <summary>The next 16 bits: little-endian 16-bit words, highest bit first; zeros after the end.</summary>
        private uint Peek16()
        {
            var word = _bit / 16 * 2;
            return ((Word(word) << 16 | Word(word + 2)) >> (16 - (int)(_bit % 16))) & 0xFFFF;
        }

        private uint Word(long at)
        {
            return at + 1 < _in.Length ? (uint)(_in[at] | _in[at + 1] << 8) : 0;
        }

        private static InvalidDataException Damaged() => new InvalidDataException("Damaged LZX data.");

        /// <summary>Canonical Huffman code as a lookup table: symbol &lt;&lt; 5 | code length, 0 = no such code.</summary>
        private sealed class Huffman
        {
            public Huffman(byte[] lengths)
            {
                foreach (var length in lengths)
                {
                    MaxLength = Math.Max(MaxLength, length);
                }

                Table = new int[1 << MaxLength];
                var next = 0;
                for (var length = 1; length <= MaxLength; length++)
                {
                    var span = 1 << (MaxLength - length);
                    for (var symbol = 0; symbol < lengths.Length; symbol++)
                    {
                        if (lengths[symbol] != length)
                        {
                            continue;
                        }

                        if (next + span > Table.Length)
                        {
                            throw Damaged();
                        }

                        for (var i = 0; i < span; i++)
                        {
                            Table[next++] = symbol << 5 | length;
                        }
                    }
                }
            }

            /// <summary>0 for a tree without codes, which a block may have when it doesn't use it.</summary>
            public int MaxLength { get; }

            public int[] Table { get; }
        }
    }
}
