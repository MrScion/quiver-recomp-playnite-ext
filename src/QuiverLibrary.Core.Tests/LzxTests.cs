using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuiverLibrary.Core.Achievements;
using Xunit;

namespace QuiverLibrary.Core.Tests
{
    public class LzxTests
    {
        private const int Window = 0x8000;
        private const int Slots = 30;

        /// <summary>Bits as LZX packs them: 16-bit little-endian words, highest bit first.</summary>
        private sealed class BitWriter
        {
            private readonly List<byte> _bytes = new List<byte>();
            private uint _word;
            private int _used;

            public void Bits(uint value, int count)
            {
                for (var i = count - 1; i >= 0; i--)
                {
                    _word = _word << 1 | (value >> i & 1);
                    if (++_used == 16)
                    {
                        _bytes.Add((byte)_word);
                        _bytes.Add((byte)(_word >> 8));
                        _word = 0;
                        _used = 0;
                    }
                }
            }

            public void Align()
            {
                if (_used > 0)
                {
                    Bits(0, 16 - _used);
                }
            }

            /// <summary>Before an uncompressed block: 1 to 16 bits.</summary>
            public void AlignAlways() => Bits(0, 16 - _used);

            public void Raw(IEnumerable<byte> bytes) => _bytes.AddRange(bytes);

            public byte[] ToArray()
            {
                Align();
                return _bytes.ToArray();
            }
        }

        /// <summary>
        /// A simple LZX encoder: blocks of <paramref name="blockSize"/> bytes, all of one type (1 verbatim, 2 aligned,
        /// 3 uncompressed) or, with 0, of each in turn; every code of a tree has the same length.
        /// </summary>
        public static byte[] Encode(byte[] data, int type, int blockSize = 20001, int translationSize = 0)
        {
            var w = new BitWriter();
            w.Bits(translationSize == 0 ? 0u : 1u, 1);
            if (translationSize != 0)
            {
                w.Bits((uint)translationSize >> 16, 16);
                w.Bits((uint)translationSize & 0xFFFF, 16);
            }

            var recent = new[] { 1, 1, 1 };
            var mainBefore = 0;
            var lengthBefore = 0;
            var lastSeen = new Dictionary<int, int>();
            for (int at = 0, block = 0; at < data.Length; block++)
            {
                var kind = type == 0 ? block % 3 + 1 : type;
                var size = Math.Min(blockSize, data.Length - at);
                var end = at + size;
                w.Bits((uint)kind, 3);
                w.Bits((uint)size, 24);
                if (kind == 3)
                {
                    w.AlignAlways();
                    w.Raw(recent.SelectMany(BitConverter.GetBytes));
                    w.Raw(data.Skip(at).Take(size));
                    w.Raw(new byte[size & 1]);
                    at = end;
                    continue;
                }

                if (kind == 2)
                {
                    for (var i = 0; i < 8; i++)
                    {
                        w.Bits(3, 3);
                    }
                }

                Lengths(w, 256, mainBefore, 9);
                Lengths(w, Slots * 8, mainBefore, 9);
                Lengths(w, 249, lengthBefore, 8);
                mainBefore = 9;
                lengthBefore = 8;
                while (at < end)
                {
                    var limit = Math.Min(257, Math.Min(end - at, Window - at % Window));
                    var offset = 0;
                    var length = 0;
                    var candidates = new List<int>(recent);
                    var key = at + 2 < data.Length ? data[at] | data[at + 1] << 8 | data[at + 2] << 16 : -1;
                    if (key >= 0 && lastSeen.TryGetValue(key, out var seen) && at - seen <= Window - 3)
                    {
                        candidates.Add(at - seen);
                    }

                    foreach (var candidate in candidates.Where(c => c <= at))
                    {
                        var n = 0;
                        while (n < limit && data[at + n] == data[at + n - candidate])
                        {
                            n++;
                        }

                        if (n > length)
                        {
                            length = n;
                            offset = candidate;
                        }
                    }

                    if (key >= 0)
                    {
                        lastSeen[key] = at;
                    }

                    if (length < 2)
                    {
                        w.Bits(data[at++], 9);
                    }
                    else
                    {
                        Match(w, recent, offset, length, kind == 2);
                        at += length;
                    }

                    if (at % Window == 0)
                    {
                        w.Align();
                    }
                }
            }

            return w.ToArray();
        }

        private static void Match(BitWriter w, int[] recent, int offset, int length, bool aligned)
        {
            var slot = Array.IndexOf(recent, offset);
            var extra = 0;
            var rest = 0;
            if (slot >= 0)
            {
                recent[slot] = recent[0];
                recent[0] = offset;
            }
            else
            {
                recent[2] = recent[1];
                recent[1] = recent[0];
                recent[0] = offset;
                var from = 0;
                for (slot = 0; ; slot++)
                {
                    extra = slot < 4 ? 0 : slot / 2 - 1;
                    if (offset + 2 < from + (1 << extra))
                    {
                        break;
                    }

                    from += 1 << extra;
                }

                rest = offset + 2 - from;
            }

            var header = Math.Min(length - 2, 7);
            w.Bits((uint)(256 + slot * 8 + header), 9);
            if (header == 7)
            {
                w.Bits((uint)(length - 9), 8);
            }

            // The aligned tree's 3-bit codes are the bits themselves: same output as a verbatim block.
            _ = aligned;
            w.Bits((uint)rest, extra);
        }

        /// <summary><paramref name="count"/> code lengths, all going from <paramref name="before"/> to <paramref name="now"/>.</summary>
        private static void Lengths(BitWriter w, int count, int before, int now)
        {
            for (var i = 0; i < 20; i++)
            {
                w.Bits(5, 4);
            }

            for (var left = count; left > 0;)
            {
                var delta = (uint)((before - now + 17) % 17);
                if (left >= 5)
                {
                    w.Bits(19, 5);
                    w.Bits(1, 1);
                    left -= 5;
                }
                else
                {
                    left--;
                }

                w.Bits(delta, 5);
            }
        }

        /// <summary>Over three frames: repeated text, noise and long runs.</summary>
        private static byte[] Sample()
        {
            var random = new Random(7);
            var data = new List<byte>();
            while (data.Count < 100001)
            {
                var noise = new byte[random.Next(1, 400)];
                random.NextBytes(noise);
                data.AddRange(noise);
                data.AddRange(Enumerable.Repeat((byte)random.Next(256), random.Next(1, 600)));
                data.AddRange(data.Skip(random.Next(data.Count)).Take(300).ToArray());
            }

            return data.Take(100001).ToArray();
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(0)]
        public void Decompress_GivesTheOriginalBack(int type)
        {
            var data = Sample();
            var packed = Encode(data, type);

            Assert.True(type == 3 || packed.Length < data.Length);
            Assert.Equal(data, Lzx.Decompress(packed, Window, data.Length));
        }

        [Fact]
        public void Decompress_UndoesTheCallTranslation()
        {
            // CALL at 100 to 0x1000 + 105, stored as an absolute address (0x1000 + 100).
            var plain = new byte[200];
            plain[100] = 0xE8;
            BitConverter.GetBytes(0x1000).CopyTo(plain, 101);
            var translated = (byte[])plain.Clone();
            BitConverter.GetBytes(0x1000 + 100).CopyTo(translated, 101);

            Assert.Equal(plain, Lzx.Decompress(Encode(translated, 1, translationSize: 0x10000), Window, plain.Length));
        }

        [Fact]
        public void Decompress_RejectsDamagedData()
        {
            var data = Sample();
            var packed = Encode(data, 1);

            Assert.Throws<InvalidDataException>(() => Lzx.Decompress(packed.Take(packed.Length / 2).ToArray(), Window, data.Length));
            Assert.Throws<InvalidDataException>(() => Lzx.Decompress(new byte[64], Window, 100));
            Assert.Throws<InvalidDataException>(() => Lzx.Decompress(packed, 12345, data.Length));
        }
    }
}
