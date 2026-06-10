namespace FixedBox2DV3
{
    public static class BitTool
    {
        public static int CTZ32(uint block)
        {
            if (block == 0) return 32;
            int n = 0;
            if ((block & 0x0000FFFF) == 0) { n += 16; block >>= 16; }
            if ((block & 0x000000FF) == 0) { n += 8;  block >>= 8; }
            if ((block & 0x0000000F) == 0) { n += 4;  block >>= 4; }
            if ((block & 0x00000003) == 0) { n += 2;  block >>= 2; }
            if ((block & 0x00000001) == 0) { n += 1; }
            return n;
        }

        public static int CLZ32(uint value)
        {
            if (value == 0) return 32;
            int n = 0;
            if (value <= 0x0000FFFF) { n += 16; value <<= 16; }
            if (value <= 0x00FFFFFF) { n += 8;  value <<= 8; }
            if (value <= 0x0FFFFFFF) { n += 4;  value <<= 4; }
            if (value <= 0x3FFFFFFF) { n += 2;  value <<= 2; }
            if (value <= 0x7FFFFFFF) { n += 1; }
            return n;
        }

        public static int CTZ64(ulong block)
        {
            if (block == 0) return 64;
            uint lo = (uint)block;
            if (lo != 0) return CTZ32(lo);
            return 32 + CTZ32((uint)(block >> 32));
        }

        public static bool IsPowerOf2(int x)
        {
            return (x & (x - 1)) == 0;
        }

        public static int BoundingPowerOf2(int x)
        {
            if (x <= 1)
            {
                return 1;
            }

            return 32 - CLZ32((uint)x - 1);
        }

        public static int RoundUpPowerOf2(int x)
        {
            if (x <= 1)
            {
                return 1;
            }

            return 1 << (32 - CLZ32((uint)x - 1));
        }
    }
}
