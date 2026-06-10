using System.Diagnostics;
using System.Runtime.CompilerServices;
using Box2DSharp.Common;

namespace FixedBox2DV3
{
    public enum BodyType
    {
        StaticBody = 0,
        KinematicBody = 1,
        DynamicBody = 2,
        BodyTypeCount
    }

    public static class Core
    {
        public const int NullIndex = -1;

#if DEBUG
        public const bool B2Debug = true;
#else
        public const bool B2Debug = false;
#endif

#if BOX2D_VALIDATE
        public const bool B2Validate = B2Debug;
#else
        public const bool B2Validate = false;
#endif

        public static readonly int BodyTypeCount = (int)BodyType.BodyTypeCount;

        public const int InitialCapacity = 16;

        public const bool ForceOverflow = false;

        public const int OverflowIndex = GraphColorCount - 1;

        public const int SimdWidth = 4;

        public const int SimdShift = 2;

        public const int MaxPolygonVertices = 8;

        public const int DefaultCategoryBits = 1;

        public const ulong DefaultMaskBits = ulong.MaxValue;

        public static readonly FP LengthUnitsPerMeter = FP.One;

        public static readonly FP Huge = (FP)100000 * LengthUnitsPerMeter;

        public const int MaxWorkers = 64;

        public const int GraphColorCount = 12;

        public static readonly FP LinearSlop = (FP)0.005m * LengthUnitsPerMeter;

        public const int MaxWorlds = 128;

        public static readonly FP MaxRotation = FP.Pi / (FP)4;

        public static readonly FP SpeculativeDistance = (FP)4 * LinearSlop;

        public static readonly FP AabbMargin = FP.EN1 * LengthUnitsPerMeter;

        public static readonly FP TimeToSleep = (FP)0.5m;

        public const int SecretCookie = 1152023;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsValid(FP value)
        {
            return value != FP.MaxValue && value != FP.MinValue;
        }

        /// <summary>
        /// 获取当前长度单位与米的换算比例。
        /// 如需自定义比例，请直接修改 LengthUnitsPerMeter 的初始化值并重新编译。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FP GetLengthUnitsPerMeter()
        {
            return LengthUnitsPerMeter;
        }

        public static System.Version GetVersion()
        {
            return new System.Version(3, 1, 0);
        }

        public static ulong ShapePairKey(int k1, int k2)
        {
            return k1 < k2 ? (ulong)k1 << 32 | (uint)k2 : (ulong)k2 << 32 | (uint)k1;
        }
    }
}
