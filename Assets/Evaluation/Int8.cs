// Ported from NumberHardwareCalculateStructure model/gates.mjs
// Copyright (c) 2026 radiann_kswg. MIT License (see LICENSE).
using System;

namespace NumberHardware
{
    /// <summary>INT8 の語と演算。語は D15〜D8 が D7 の写しになった 16 bit。</summary>
    public static class Int8
    {
        public const int Min = -128, Max = 127;

        public static uint Encode(int value)
        {
            if (value < Min || value > Max) throw new ArgumentOutOfRangeException(nameof(value));
            return (uint)value & 0xffff;
        }

        /// <summary>受け取る側の検査。写しになっていない語は偽。</summary>
        public static bool IsValid(uint word) => word <= 0x007f || (word >= 0xff80 && word <= 0xffff);

        public static int Decode(uint word)
        {
            if (!IsValid(word)) throw new ArgumentOutOfRangeException(nameof(word));
            return (short)word;
        }

        /// <summary>4 bit の加算器 2 段。最初の桁上げは 0。</summary>
        public static (uint word, Observation seen) Add(uint a, uint b)
        {
            uint lo = (a & 15) + (b & 15);
            uint hi = ((a >> 4) & 15) + ((b >> 4) & 15) + (lo >> 4);
            uint y = ((hi & 15) << 4) | (lo & 15);
            bool n = (y & 128) != 0;
            return (Extend(y), new Observation((~(a ^ b) & (a ^ y) & 128) != 0, new Flags(hi >= 16, y == 0, n), null));
        }

        /// <summary>符号なし 4×4 の部分積 4 つ。符号の補正は上位バイトだけに効く。</summary>
        public static (uint word, Observation seen) Mul(uint a, uint b)
        {
            uint al = a & 15, ah = (a >> 4) & 15, bl = b & 15, bh = (b >> 4) & 15;
            uint unsigned = al * bl + ((al * bh + ah * bl) << 4) + ((ah * bh) << 8);
            uint correction = ((a & 128) != 0 ? b & 255 : 0) + ((b & 128) != 0 ? a & 255 : 0);
            uint full = unchecked(unsigned - (correction << 8)) & 0xffff;
            uint word = Extend(full & 255);
            return (word, new Observation(full != word, null, (ushort)full));
        }

        static uint Extend(uint low) => (low & 128) != 0 ? low | 0xff00 : low;
    }
}
