using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Burst.Intrinsics;

namespace CustomECS
{
    /// <summary>
    /// 通用位图批量展开工具集（Burst + 多平�?SIMD 加速）�?    /// �?ulong*�?4-bit word）或 uint*�?2-bit word）位图一次性展开为连续的 float / int / long 数组�?    /// 方便后续�?SIMD 逐元素乘法运算，消除逐实体位提取的循环开销�?    ///
    /// 平台策略�?    ///   �?PC (x86_64)：优�?AVX2�?-wide），回退 SSE2�?-wide），最终标�?    ///   �?Android/iOS (ARM)：优�?Neon�?-wide），回退标量
    ///   �?其他平台：纯标量（Burst 仍可自动向量化）
    ///
    /// 所有方法均标记 [BurstCompile]，Burst 在编译期根据目标平台剪除不可达分支�?    /// </summary>
    public static unsafe class BitMaskExpand
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static v256 Expand8ToInt32_Avx2(uint chunk, v256 bitMask, v256 zero, v256 one)
        {
            var broadcast = X86.Avx.mm256_set1_epi32((int)chunk);
            var masked = X86.Avx2.mm256_and_si256(broadcast, bitMask);
            var nonZero = X86.Avx2.mm256_cmpgt_epi32(masked, zero);
            return X86.Avx2.mm256_and_si256(nonZero, one);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static v128 Expand4ToInt32_Sse2(uint chunk, v128 bitMask, v128 zero, v128 one)
        {
            var broadcast = X86.Sse2.set1_epi32((int)chunk);
            var masked = X86.Sse2.and_si128(broadcast, bitMask);
            var nonZero = X86.Sse2.cmpgt_epi32(masked, zero);
            return X86.Sse2.and_si128(nonZero, one);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static v128 Expand4ToFloatV128_Sse2(uint chunk, v128 bitMask, v128 zero, v128 one)
        {
            return X86.Sse2.cvtepi32_ps(Expand4ToInt32_Sse2(chunk, bitMask, zero, one));
        }

#if UNITY_ANDROID || UNITY_IOS
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static v128 Expand4ToInt32_Neon(uint chunk, v128 bitMask, v128 zero, v128 one)
        {
            var broadcast = new v128((int)chunk);
            var masked = Arm.Neon.vandq_s32(broadcast, bitMask);
            var nonZero = Arm.Neon.vcgtq_s32(masked, zero);
            return Arm.Neon.vandq_s32(nonZero, one);
        }
#endif

        // ══════════════════════════════════════════════════════════════════�?        //  ulong* (64-bit word) 位图展开
        // ══════════════════════════════════════════════════════════════════�?
        #region ulong* �?float

        /// <summary>
        /// �?64-bit word 位图批量展开�?float 数组�?        /// 自动选择当前平台最�?SIMD 路径：AVX2 �?SSE2 �?Neon �?标量�?        /// </summary>
        /// <param name="mask">位图起始指针（ulong 数组）�?/param>
        /// <param name="dst">目标 float 数组指针，调用方保证长度 >= count�?/param>
        /// <param name="count">需展开的位数量�?/param>
        [BurstCompile]
        public static void ToFloat(ulong* mask, float* dst, int count)
        {
#if !UNITY_ANDROID && !UNITY_IOS
            if (X86.Avx2.IsAvx2Supported)
            {
                ToFloat_Avx2(mask, dst, count);
                return;
            }
            if (X86.Sse2.IsSse2Supported)
            {
                ToFloat_Sse2(mask, dst, count);
                return;
            }
#endif
#if UNITY_ANDROID || UNITY_IOS
            if (Arm.Neon.IsNeonSupported)
            {
                ToFloat_Neon(mask, dst, count);
                return;
            }
#endif
            ToFloat_Scalar(mask, dst, count);
        }

        /// <summary>
        /// 标量回退�?4-bit word 位图 �?float 数组�?        /// �?word 分组，内循环各迭代独立无依赖，Burst 可自动向量化�?        /// </summary>
        [BurstCompile]
        public static void ToFloat_Scalar(ulong* mask, float* dst, int count)
        {
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                float* p = dst + (w << 6);
                for (int b = 0; b < 64; b++)
                    p[b] = (float)((word >> b) & 1UL);
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                float* p = dst + (fullWords << 6);
                for (int b = 0; b < tail; b++)
                    p[b] = (float)((word >> b) & 1UL);
            }
        }

        /// <summary>
        /// SSE2 路径：每�?4 �?�?4 float�?28-bit 向量）�?        /// </summary>
        [BurstCompile]
        private static void ToFloat_Sse2(ulong* mask, float* dst, int count)
        {
            var one = X86.Sse2.set1_epi32(1);
            var zero = X86.Sse2.setzero_si128();
            var bitMask = X86.Sse2.set_epi32(8, 4, 2, 1);
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                float* p = dst + (w << 6);
                for (int b = 0; b < 64; b += 4)
                {
                    var bits = Expand4ToInt32_Sse2((uint)(word >> b), bitMask, zero, one);
                    var result = X86.Sse2.cvtepi32_ps(bits);
                    X86.Sse.storeu_ps(p + b, result);
                }
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                float* p = dst + (fullWords << 6);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var bits = Expand4ToInt32_Sse2((uint)(word >> b), bitMask, zero, one);
                    var result = X86.Sse2.cvtepi32_ps(bits);
                    X86.Sse.storeu_ps(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (float)((word >> b) & 1UL);
            }
        }

        /// <summary>
        /// AVX2 路径：每�?8 �?�?8 float�?56-bit 向量）�?        /// </summary>
        [BurstCompile]
        private static void ToFloat_Avx2(ulong* mask, float* dst, int count)
        {
            var one = X86.Avx.mm256_set1_epi32(1);
            var zero = X86.Avx.mm256_setzero_si256();
            var bitMask = X86.Avx.mm256_set_epi32(128, 64, 32, 16, 8, 4, 2, 1);
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                float* p = dst + (w << 6);
                for (int b = 0; b < 64; b += 8)
                {
                    var bits = Expand8ToInt32_Avx2((uint)(word >> b), bitMask, zero, one);
                    var result = X86.Avx.mm256_cvtepi32_ps(bits);
                    X86.Avx.mm256_storeu_ps(p + b, result);
                }
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                float* p = dst + (fullWords << 6);
                int aligned = tail & ~7;
                for (int b = 0; b < aligned; b += 8)
                {
                    var bits = Expand8ToInt32_Avx2((uint)(word >> b), bitMask, zero, one);
                    var result = X86.Avx.mm256_cvtepi32_ps(bits);
                    X86.Avx.mm256_storeu_ps(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (float)((word >> b) & 1UL);
            }
        }

        /// <summary>
        /// ARM Neon 路径：每�?4 �?�?4 float�?28-bit 向量）�?        /// </summary>
#if UNITY_ANDROID || UNITY_IOS
        [BurstCompile]
        private static void ToFloat_Neon(ulong* mask, float* dst, int count)
        {
            var one = new v128(1);
            var zero = new v128(0);
            var bitMask = new v128(1, 2, 4, 8);
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                float* p = dst + (w << 6);
                for (int b = 0; b < 64; b += 4)
                {
                    var intVec = Expand4ToInt32_Neon((uint)(word >> b), bitMask, zero, one);
                    var floatVec = Arm.Neon.vcvtq_f32_s32(intVec);
                    Arm.Neon.vst1q_f32(p + b, floatVec);
                }
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                float* p = dst + (fullWords << 6);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var intVec = Expand4ToInt32_Neon((uint)(word >> b), bitMask, zero, one);
                    var floatVec = Arm.Neon.vcvtq_f32_s32(intVec);
                    Arm.Neon.vst1q_f32(p + b, floatVec);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (float)((word >> b) & 1UL);
            }
        }

#endif

        #endregion

        #region ulong* �?int

        /// <summary>
        /// �?64-bit word 位图批量展开�?int 数组�?        /// 自动选择当前平台最�?SIMD 路径：AVX2 �?SSE2 �?Neon �?标量�?        /// </summary>
        /// <param name="mask">位图起始指针（ulong 数组）�?/param>
        /// <param name="dst">目标 int 数组指针，调用方保证长度 >= count�?/param>
        /// <param name="count">需展开的位数量�?/param>
        [BurstCompile]
        public static void ToInt(ulong* mask, int* dst, int count)
        {
#if !UNITY_ANDROID && !UNITY_IOS
            if (X86.Avx2.IsAvx2Supported)
            {
                ToInt_Avx2(mask, dst, count);
                return;
            }
            if (X86.Sse2.IsSse2Supported)
            {
                ToInt_Sse2(mask, dst, count);
                return;
            }
#endif
#if UNITY_ANDROID || UNITY_IOS
            if (Arm.Neon.IsNeonSupported)
            {
                ToInt_Neon(mask, dst, count);
                return;
            }
#endif
            ToInt_Scalar(mask, dst, count);
        }

        /// <summary>
        /// 标量回退�?4-bit word 位图 �?int 数组�?        /// </summary>
        [BurstCompile]
        public static void ToInt_Scalar(ulong* mask, int* dst, int count)
        {
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                int* p = dst + (w << 6);
                for (int b = 0; b < 64; b++)
                    p[b] = (int)((word >> b) & 1UL);
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                int* p = dst + (fullWords << 6);
                for (int b = 0; b < tail; b++)
                    p[b] = (int)((word >> b) & 1UL);
            }
        }

        /// <summary>
        /// SSE2 路径：每�?4 �?�?4 int�?28-bit 向量）�?        /// </summary>
        [BurstCompile]
        private static void ToInt_Sse2(ulong* mask, int* dst, int count)
        {
            var one = X86.Sse2.set1_epi32(1);
            var zero = X86.Sse2.setzero_si128();
            var bitMask = X86.Sse2.set_epi32(8, 4, 2, 1);
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                int* p = dst + (w << 6);
                for (int b = 0; b < 64; b += 4)
                {
                    var result = Expand4ToInt32_Sse2((uint)(word >> b), bitMask, zero, one);
                    X86.Sse2.storeu_si128(p + b, result);
                }
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                int* p = dst + (fullWords << 6);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var result = Expand4ToInt32_Sse2((uint)(word >> b), bitMask, zero, one);
                    X86.Sse2.storeu_si128(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (int)((word >> b) & 1UL);
            }
        }

        /// <summary>
        /// AVX2 路径：每�?8 �?�?8 int�?56-bit 向量）�?        /// </summary>
        [BurstCompile]
        private static void ToInt_Avx2(ulong* mask, int* dst, int count)
        {
            var one = X86.Avx.mm256_set1_epi32(1);
            var zero = X86.Avx.mm256_setzero_si256();
            var bitMask = X86.Avx.mm256_set_epi32(128, 64, 32, 16, 8, 4, 2, 1);
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                int* p = dst + (w << 6);
                for (int b = 0; b < 64; b += 8)
                {
                    var result = Expand8ToInt32_Avx2((uint)(word >> b), bitMask, zero, one);
                    X86.Avx.mm256_storeu_si256(p + b, result);
                }
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                int* p = dst + (fullWords << 6);
                int aligned = tail & ~7;
                for (int b = 0; b < aligned; b += 8)
                {
                    var result = Expand8ToInt32_Avx2((uint)(word >> b), bitMask, zero, one);
                    X86.Avx.mm256_storeu_si256(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (int)((word >> b) & 1UL);
            }
        }

        /// <summary>
        /// ARM Neon 路径：每�?4 �?�?4 int�?28-bit 向量）�?        /// </summary>
#if UNITY_ANDROID || UNITY_IOS
        [BurstCompile]
        private static void ToInt_Neon(ulong* mask, int* dst, int count)
        {
            var one = new v128(1);
            var zero = new v128(0);
            var bitMask = new v128(1, 2, 4, 8);
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                int* p = dst + (w << 6);
                for (int b = 0; b < 64; b += 4)
                {
                    var result = Expand4ToInt32_Neon((uint)(word >> b), bitMask, zero, one);
                    Arm.Neon.vst1q_s32(p + b, result);
                }
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                int* p = dst + (fullWords << 6);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var result = Expand4ToInt32_Neon((uint)(word >> b), bitMask, zero, one);
                    Arm.Neon.vst1q_s32(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (int)((word >> b) & 1UL);
            }
        }

#endif

        #endregion

        #region ulong* �?long

        /// <summary>
        /// �?64-bit word 位图批量展开�?long 数组�?        /// 自动选择当前平台最�?SIMD 路径：SSE2�?-wide�?�?Neon�?-wide�?�?标量�?        /// 注：long �?8 字节�?28-bit 向量仅容�?2 �?long；AVX2 可容�?4 个�?        /// </summary>
        /// <param name="mask">位图起始指针（ulong 数组）�?/param>
        /// <param name="dst">目标 long 数组指针，调用方保证长度 >= count�?/param>
        /// <param name="count">需展开的位数量�?/param>
        [BurstCompile]
        public static void ToLong(ulong* mask, long* dst, int count)
        {
#if !UNITY_ANDROID && !UNITY_IOS
            if (X86.Avx2.IsAvx2Supported)
            {
                ToLong_Avx2(mask, dst, count);
                return;
            }
            if (X86.Sse2.IsSse2Supported)
            {
                ToLong_Sse2(mask, dst, count);
                return;
            }
#endif
#if UNITY_ANDROID || UNITY_IOS
            if (Arm.Neon.IsNeonSupported)
            {
                ToLong_Neon(mask, dst, count);
                return;
            }
#endif
            ToLong_Scalar(mask, dst, count);
        }

        /// <summary>
        /// 标量回退�?4-bit word 位图 �?long 数组�?        /// </summary>
        [BurstCompile]
        public static void ToLong_Scalar(ulong* mask, long* dst, int count)
        {
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                long* p = dst + (w << 6);
                for (int b = 0; b < 64; b++)
                    p[b] = (long)((word >> b) & 1UL);
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                long* p = dst + (fullWords << 6);
                for (int b = 0; b < tail; b++)
                    p[b] = (long)((word >> b) & 1UL);
            }
        }

        /// <summary>
        /// SSE2 路径：每�?2 �?�?2 long�?28-bit 向量容纳 2 × int64）�?        /// </summary>
        /// <summary>
        /// AVX2 path: expands 4 bits into 4 int64 lanes per iteration.
        /// </summary>
        [BurstCompile]
        private static void ToLong_Avx2(ulong* mask, long* dst, int count)
        {
            var one128 = X86.Sse2.set1_epi32(1);
            var zero128 = X86.Sse2.setzero_si128();
            var bitMask128 = X86.Sse2.set_epi32(8, 4, 2, 1);
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                long* p = dst + (w << 6);
                for (int b = 0; b < 64; b += 4)
                {
                    var bits32 = Expand4ToInt32_Sse2((uint)(word >> b), bitMask128, zero128, one128);
                    var result = X86.Avx2.mm256_cvtepi32_epi64(bits32);
                    X86.Avx.mm256_storeu_si256(p + b, result);
                }
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                long* p = dst + (fullWords << 6);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var bits32 = Expand4ToInt32_Sse2((uint)(word >> b), bitMask128, zero128, one128);
                    var result = X86.Avx2.mm256_cvtepi32_epi64(bits32);
                    X86.Avx.mm256_storeu_si256(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (long)((word >> b) & 1UL);
            }
        }

        [BurstCompile]
        private static void ToLong_Sse2(ulong* mask, long* dst, int count)
        {
            var one = X86.Sse2.set1_epi32(1);
            var zero = X86.Sse2.setzero_si128();
            var bitMask = X86.Sse2.set_epi32(8, 4, 2, 1);
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                long* p = dst + (w << 6);
                for (int b = 0; b < 64; b += 4)
                {
                    var bits = Expand4ToInt32_Sse2((uint)(word >> b), bitMask, zero, one);
                    X86.Sse2.storeu_si128(p + b, X86.Sse2.unpacklo_epi32(bits, zero));
                    X86.Sse2.storeu_si128(p + b + 2, X86.Sse2.unpackhi_epi32(bits, zero));
                }
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                long* p = dst + (fullWords << 6);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var bits = Expand4ToInt32_Sse2((uint)(word >> b), bitMask, zero, one);
                    X86.Sse2.storeu_si128(p + b, X86.Sse2.unpacklo_epi32(bits, zero));
                    X86.Sse2.storeu_si128(p + b + 2, X86.Sse2.unpackhi_epi32(bits, zero));
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (long)((word >> b) & 1UL);
            }
        }

        /// <summary>
        /// ARM Neon path: vectorized bit extraction with scalar int64 stores.
        /// </summary>
#if UNITY_ANDROID || UNITY_IOS
        [BurstCompile]
        private static void ToLong_Neon(ulong* mask, long* dst, int count)
        {
            var one = new v128(1);
            var zero = new v128(0);
            var bitMask = new v128(1, 2, 4, 8);
            int fullWords = count >> 6;
            int tail = count & 63;

            for (int w = 0; w < fullWords; w++)
            {
                ulong word = mask[w];
                long* p = dst + (w << 6);
                for (int b = 0; b < 64; b += 4)
                {
                    var bits = Expand4ToInt32_Neon((uint)(word >> b), bitMask, zero, one);
                    p[b] = bits.SInt0;
                    p[b + 1] = bits.SInt1;
                    p[b + 2] = bits.SInt2;
                    p[b + 3] = bits.SInt3;
                }
            }

            if (tail > 0)
            {
                ulong word = mask[fullWords];
                long* p = dst + (fullWords << 6);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var bits = Expand4ToInt32_Neon((uint)(word >> b), bitMask, zero, one);
                    p[b] = bits.SInt0;
                    p[b + 1] = bits.SInt1;
                    p[b + 2] = bits.SInt2;
                    p[b + 3] = bits.SInt3;
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (long)((word >> b) & 1UL);
            }
        }

#endif

        #endregion

        // ══════════════════════════════════════════════════════════════════�?        //  uint* (32-bit word) 位图展开
        // ══════════════════════════════════════════════════════════════════�?
        #region uint* �?float

        /// <summary>
        /// �?32-bit word 位图批量展开�?float 数组�?        /// 适用�?CompanionSlotMask 等以 uint/uint* 存储的短位图�?        /// 自动选择当前平台最�?SIMD 路径�?        /// </summary>
        /// <param name="mask">位图起始指针（uint 数组）�?/param>
        /// <param name="dst">目标 float 数组指针，调用方保证长度 >= count�?/param>
        /// <param name="count">需展开的位数量�?/param>
        [BurstCompile]
        public static void ToFloat(uint* mask, float* dst, int count)
        {
#if !UNITY_ANDROID && !UNITY_IOS
            if (X86.Avx2.IsAvx2Supported)
            {
                ToFloat_Avx2_U32(mask, dst, count);
                return;
            }
            if (X86.Sse2.IsSse2Supported)
            {
                ToFloat_Sse2_U32(mask, dst, count);
                return;
            }
#endif
#if UNITY_ANDROID || UNITY_IOS
            if (Arm.Neon.IsNeonSupported)
            {
                ToFloat_Neon_U32(mask, dst, count);
                return;
            }
#endif
            ToFloat_Scalar_U32(mask, dst, count);
        }

        /// <summary>
        /// 标量回退�?2-bit word 位图 �?float 数组�?        /// </summary>
        [BurstCompile]
        public static void ToFloat_Scalar_U32(uint* mask, float* dst, int count)
        {
            int fullWords = count >> 5;
            int tail = count & 31;

            for (int w = 0; w < fullWords; w++)
            {
                uint word = mask[w];
                float* p = dst + (w << 5);
                for (int b = 0; b < 32; b++)
                    p[b] = (float)((word >> b) & 1u);
            }

            if (tail > 0)
            {
                uint word = mask[fullWords];
                float* p = dst + (fullWords << 5);
                for (int b = 0; b < tail; b++)
                    p[b] = (float)((word >> b) & 1u);
            }
        }

        /// <summary>
        /// SSE2 路径（uint*）：每次 4 �?�?4 float�?        /// </summary>
        [BurstCompile]
        private static void ToFloat_Sse2_U32(uint* mask, float* dst, int count)
        {
            var one = X86.Sse2.set1_epi32(1);
            var zero = X86.Sse2.setzero_si128();
            var bitMask = X86.Sse2.set_epi32(8, 4, 2, 1);
            int fullWords = count >> 5;
            int tail = count & 31;

            for (int w = 0; w < fullWords; w++)
            {
                uint word = mask[w];
                float* p = dst + (w << 5);
                for (int b = 0; b < 32; b += 4)
                {
                    var bits = Expand4ToInt32_Sse2(word >> b, bitMask, zero, one);
                    var result = X86.Sse2.cvtepi32_ps(bits);
                    X86.Sse.storeu_ps(p + b, result);
                }
            }

            if (tail > 0)
            {
                uint word = mask[fullWords];
                float* p = dst + (fullWords << 5);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var bits = Expand4ToInt32_Sse2(word >> b, bitMask, zero, one);
                    var result = X86.Sse2.cvtepi32_ps(bits);
                    X86.Sse.storeu_ps(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (float)((word >> b) & 1u);
            }
        }

        /// <summary>
        /// AVX2 路径（uint*）：每次 8 �?�?8 float�?        /// </summary>
        [BurstCompile]
        private static void ToFloat_Avx2_U32(uint* mask, float* dst, int count)
        {
            var one = X86.Avx.mm256_set1_epi32(1);
            var zero = X86.Avx.mm256_setzero_si256();
            var bitMask = X86.Avx.mm256_set_epi32(128, 64, 32, 16, 8, 4, 2, 1);
            int fullWords = count >> 5;
            int tail = count & 31;

            for (int w = 0; w < fullWords; w++)
            {
                uint word = mask[w];
                float* p = dst + (w << 5);
                for (int b = 0; b < 32; b += 8)
                {
                    var bits = Expand8ToInt32_Avx2(word >> b, bitMask, zero, one);
                    var result = X86.Avx.mm256_cvtepi32_ps(bits);
                    X86.Avx.mm256_storeu_ps(p + b, result);
                }
            }

            if (tail > 0)
            {
                uint word = mask[fullWords];
                float* p = dst + (fullWords << 5);
                int aligned = tail & ~7;
                for (int b = 0; b < aligned; b += 8)
                {
                    var bits = Expand8ToInt32_Avx2(word >> b, bitMask, zero, one);
                    var result = X86.Avx.mm256_cvtepi32_ps(bits);
                    X86.Avx.mm256_storeu_ps(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (float)((word >> b) & 1u);
            }
        }

        /// <summary>
        /// ARM Neon 路径（uint*）：每次 4 �?�?4 float�?        /// </summary>
#if UNITY_ANDROID || UNITY_IOS
        [BurstCompile]
        private static void ToFloat_Neon_U32(uint* mask, float* dst, int count)
        {
            var one = new v128(1);
            var zero = new v128(0);
            var bitMask = new v128(1, 2, 4, 8);
            int fullWords = count >> 5;
            int tail = count & 31;

            for (int w = 0; w < fullWords; w++)
            {
                uint word = mask[w];
                float* p = dst + (w << 5);
                for (int b = 0; b < 32; b += 4)
                {
                    var intVec = Expand4ToInt32_Neon(word >> b, bitMask, zero, one);
                    var floatVec = Arm.Neon.vcvtq_f32_s32(intVec);
                    Arm.Neon.vst1q_f32(p + b, floatVec);
                }
            }

            if (tail > 0)
            {
                uint word = mask[fullWords];
                float* p = dst + (fullWords << 5);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var intVec = Expand4ToInt32_Neon(word >> b, bitMask, zero, one);
                    var floatVec = Arm.Neon.vcvtq_f32_s32(intVec);
                    Arm.Neon.vst1q_f32(p + b, floatVec);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (float)((word >> b) & 1u);
            }
        }

#endif

        #endregion

        #region uint* �?int

        /// <summary>
        /// �?32-bit word 位图批量展开�?int 数组�?        /// 自动选择当前平台最�?SIMD 路径�?        /// </summary>
        /// <param name="mask">位图起始指针（uint 数组）�?/param>
        /// <param name="dst">目标 int 数组指针，调用方保证长度 >= count�?/param>
        /// <param name="count">需展开的位数量�?/param>
        [BurstCompile]
        public static void ToInt(uint* mask, int* dst, int count)
        {
#if !UNITY_ANDROID && !UNITY_IOS
            if (X86.Avx2.IsAvx2Supported)
            {
                ToInt_Avx2_U32(mask, dst, count);
                return;
            }
            if (X86.Sse2.IsSse2Supported)
            {
                ToInt_Sse2_U32(mask, dst, count);
                return;
            }
#endif
#if UNITY_ANDROID || UNITY_IOS
            if (Arm.Neon.IsNeonSupported)
            {
                ToInt_Neon_U32(mask, dst, count);
                return;
            }
#endif
            ToInt_Scalar_U32(mask, dst, count);
        }

        /// <summary>
        /// 标量回退�?2-bit word 位图 �?int 数组�?        /// </summary>
        [BurstCompile]
        public static void ToInt_Scalar_U32(uint* mask, int* dst, int count)
        {
            int fullWords = count >> 5;
            int tail = count & 31;

            for (int w = 0; w < fullWords; w++)
            {
                uint word = mask[w];
                int* p = dst + (w << 5);
                for (int b = 0; b < 32; b++)
                    p[b] = (int)((word >> b) & 1u);
            }

            if (tail > 0)
            {
                uint word = mask[fullWords];
                int* p = dst + (fullWords << 5);
                for (int b = 0; b < tail; b++)
                    p[b] = (int)((word >> b) & 1u);
            }
        }

        /// <summary>
        /// SSE2 路径（uint*）：每次 4 �?�?4 int�?        /// </summary>
        /// <summary>
        /// AVX2 path (uint*): expands 8 bits into 8 int lanes per iteration.
        /// </summary>
        [BurstCompile]
        private static void ToInt_Avx2_U32(uint* mask, int* dst, int count)
        {
            var one = X86.Avx.mm256_set1_epi32(1);
            var zero = X86.Avx.mm256_setzero_si256();
            var bitMask = X86.Avx.mm256_set_epi32(128, 64, 32, 16, 8, 4, 2, 1);
            int fullWords = count >> 5;
            int tail = count & 31;

            for (int w = 0; w < fullWords; w++)
            {
                uint word = mask[w];
                int* p = dst + (w << 5);
                for (int b = 0; b < 32; b += 8)
                {
                    var result = Expand8ToInt32_Avx2(word >> b, bitMask, zero, one);
                    X86.Avx.mm256_storeu_si256(p + b, result);
                }
            }

            if (tail > 0)
            {
                uint word = mask[fullWords];
                int* p = dst + (fullWords << 5);
                int aligned = tail & ~7;
                for (int b = 0; b < aligned; b += 8)
                {
                    var result = Expand8ToInt32_Avx2(word >> b, bitMask, zero, one);
                    X86.Avx.mm256_storeu_si256(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (int)((word >> b) & 1u);
            }
        }

        [BurstCompile]
        private static void ToInt_Sse2_U32(uint* mask, int* dst, int count)
        {
            var one = X86.Sse2.set1_epi32(1);
            var zero = X86.Sse2.setzero_si128();
            var bitMask = X86.Sse2.set_epi32(8, 4, 2, 1);
            int fullWords = count >> 5;
            int tail = count & 31;

            for (int w = 0; w < fullWords; w++)
            {
                uint word = mask[w];
                int* p = dst + (w << 5);
                for (int b = 0; b < 32; b += 4)
                {
                    var result = Expand4ToInt32_Sse2(word >> b, bitMask, zero, one);
                    X86.Sse2.storeu_si128(p + b, result);
                }
            }

            if (tail > 0)
            {
                uint word = mask[fullWords];
                int* p = dst + (fullWords << 5);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var result = Expand4ToInt32_Sse2(word >> b, bitMask, zero, one);
                    X86.Sse2.storeu_si128(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (int)((word >> b) & 1u);
            }
        }

        /// <summary>
        /// ARM Neon 路径（uint*）：每次 4 �?�?4 int�?        /// </summary>
#if UNITY_ANDROID || UNITY_IOS
        [BurstCompile]
        private static void ToInt_Neon_U32(uint* mask, int* dst, int count)
        {
            var one = new v128(1);
            var zero = new v128(0);
            var bitMask = new v128(1, 2, 4, 8);
            int fullWords = count >> 5;
            int tail = count & 31;

            for (int w = 0; w < fullWords; w++)
            {
                uint word = mask[w];
                int* p = dst + (w << 5);
                for (int b = 0; b < 32; b += 4)
                {
                    var result = Expand4ToInt32_Neon(word >> b, bitMask, zero, one);
                    Arm.Neon.vst1q_s32(p + b, result);
                }
            }

            if (tail > 0)
            {
                uint word = mask[fullWords];
                int* p = dst + (fullWords << 5);
                int aligned = tail & ~3;
                for (int b = 0; b < aligned; b += 4)
                {
                    var result = Expand4ToInt32_Neon(word >> b, bitMask, zero, one);
                    Arm.Neon.vst1q_s32(p + b, result);
                }
                for (int b = aligned; b < tail; b++)
                    p[b] = (int)((word >> b) & 1u);
            }
        }

#endif

        #endregion
    }
}
