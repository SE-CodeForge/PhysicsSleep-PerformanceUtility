using System.Collections.Generic;
using PPUtility.Concealment;
using PPUtility.Interfaces;

namespace TorchPlugin
{
    /// <summary>
    /// Wrapper class for concealment functionality.
    /// </summary>
    public static class ConcealmentWrapper
    {
        public static IConcealment Instance { get; set; } = new ConcealmentManager();
        
        /// <summary>
        /// Conceal the specified entities.
        /// </summary>
        /// <param name="entityIds"></param>
        public static void ConcealEntities(IEnumerable<long> entityIds)
        {
            Instance?.Conceal(entityIds);
        }

        /// <summary>
        /// Reveal the specified entities.
        /// </summary>
        /// <param name="entityIds"></param>
        public static void RevealEntities(IEnumerable<long> entityIds)
        {
            Instance?.Reveal(entityIds);
        }
        
        /// <summary>
        /// Check if the specified entity is concealed.
        /// </summary>
        /// <param name="entityId"></param>
        /// <returns></returns>
        public static bool IsConcealed(long entityId)
        {
            return Instance?.IsConcealed(entityId) ?? false;
        }
    }
}
