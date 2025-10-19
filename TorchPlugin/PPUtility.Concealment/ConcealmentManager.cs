using System.Collections.Generic;
using PPUtility.Interfaces;

namespace PPUtility.Concealment
{
    /// <summary>
    /// Manages concealment of entities.
    /// </summary>
    public class ConcealmentManager : IConcealment 
    {
        private readonly HashSet<long> _concealedEntities = new HashSet<long>();
 
        /// <summary>
        /// Conceal the specified entities.
        /// </summary>
        /// <param name="entityIds"></param>
        public void Conceal(IEnumerable<long> entityIds)
        {
            foreach (var id in entityIds)
            {
                _concealedEntities.Add(id);
            }
        }
        
        /// <summary>
        /// Reveal the specified entities.
        /// </summary>
        /// <param name="entityIds"></param>
        public void Reveal(IEnumerable<long> entityIds)
        {
            foreach (var id in entityIds)
            {
                _concealedEntities.Remove(id);
            }
        }
 
        /// <summary>
        /// Check if the specified entity is concealed.
        /// </summary>
        /// <param name="entityId"></param>
        /// <returns></returns>
        public bool IsConcealed(long entityId)
        {
            return _concealedEntities.Contains(entityId);
        }
    }
}
