using System.Collections.Generic;

namespace TorchPlugin.PPUtillity.Grid
{
    /// <summary>
    /// A simple object pool for List<T> to reduce allocations.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    public static class ListPool<T>
    {
        private static readonly Stack<List<T>> _pool = new Stack<List<T>>();
        private static readonly object _lock = new object();

        public static List<T> Get()
        {
            lock (_lock)
            {
                return _pool.Count > 0 ? _pool.Pop() : new List<T>();
            }
        }

        /// <summary>
        /// Releases a List<T> back to the pool after clearing it.
        /// </summary>
        /// <param name="list"></param>
        public static void Release(List<T> list)
        {
            if (list == null) return;
            list.Clear();
            lock (_lock)
            {
                _pool.Push(list);
            }
        }
    }
}
