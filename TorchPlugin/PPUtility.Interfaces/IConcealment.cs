using System.Collections.Generic;

namespace PPUtility.Interfaces
{
    /// <summary>
    /// Interface for managing concealment of entities.
    /// </summary>
    public interface IConcealment
    {
        /// <summary>
        /// Conceal the specified entities.
        /// </summary>
        /// <param name="entityIds"></param>
        void Conceal(IEnumerable<long> entityIds);
        
        /// <summary>
        /// Reveal the specified entities.
        /// </summary>
        /// <param name="entityIds"></param>
        void Reveal(IEnumerable<long> entityIds);
        
        /// <summary>
        /// Check if the specified entity is concealed.
        /// </summary>
        /// <param name="entityId"></param>
        /// <returns></returns>
        bool IsConcealed(long entityId);
    }
}