using System.Collections.Generic;

namespace FixedBox2DV3.Integration.ECS
{
    /// <summary>
    /// Maps managed object references to blittable int handles for ECS components.
    /// Main-thread only; never accessed from Burst jobs.
    /// Handle 0 is reserved for null.
    /// </summary>
    public static class UserDataRegistry
    {
        static readonly Dictionary<int, object> _store = new Dictionary<int, object>();
        static readonly Queue<int> _freeHandles = new Queue<int>();
        static int _nextHandle = 1;

        public static int Register(object userData)
        {
            if (userData == null)
                return 0;

            int handle;
            if (_freeHandles.Count > 0)
                handle = _freeHandles.Dequeue();
            else
                handle = _nextHandle++;

            _store[handle] = userData;
            return handle;
        }

        public static object Lookup(int handle)
        {
            if (handle == 0)
                return null;
            _store.TryGetValue(handle, out var value);
            return value;
        }

        public static void Release(int handle)
        {
            if (handle == 0)
                return;
            if (_store.Remove(handle))
                _freeHandles.Enqueue(handle);
        }

        public static void Clear()
        {
            _store.Clear();
            _freeHandles.Clear();
            _nextHandle = 1;
        }
    }
}
