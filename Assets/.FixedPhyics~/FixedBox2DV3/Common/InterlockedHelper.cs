using System.Runtime.CompilerServices;
using System.Threading;

namespace FixedBox2DV3
{
    public static class InterlockedHelper
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe uint Exchange(ref uint location1, uint value)
        {
            fixed (uint* ptr = &location1)
            {
                return (uint)Interlocked.Exchange(ref *(int*)ptr, (int)value);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe uint CompareExchange(ref uint location1, uint value, uint comparand)
        {
            fixed (uint* ptr = &location1)
            {
                return (uint)Interlocked.CompareExchange(ref *(int*)ptr, (int)value, (int)comparand);
            }
        }
    }
}
