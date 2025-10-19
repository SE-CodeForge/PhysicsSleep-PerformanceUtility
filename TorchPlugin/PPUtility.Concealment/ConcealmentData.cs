using System;

namespace PPUtility.Concealment
{
    /// <summary>
    /// Data class representing concealment status of an entity.
    /// </summary>
    public class ConcealmentData
    {
        public bool Concealed { get; }
        public int CyclesSinceLastRefresh { get; }
        public DateTime LastSeenUtc { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="ConcealmentData"/> class.
        /// </summary>
        /// <param name="concealed"></param>
        /// <param name="cyclesSinceLastRefresh"></param>
        /// <param name="lastSeenUtc"></param>
        public ConcealmentData(bool concealed, int cyclesSinceLastRefresh, DateTime lastSeenUtc)
        {
            Concealed = concealed;
            CyclesSinceLastRefresh = cyclesSinceLastRefresh;
            LastSeenUtc = lastSeenUtc;
        }

        /// <summary>
        /// Returns a new instance with updated last seen time and incremented refresh cycle count.
        /// </summary>
        /// <param name="lastSeenUtc"></param>
        /// <returns></returns>
        public ConcealmentData WithUpdatedSeen(DateTime lastSeenUtc)
            => new ConcealmentData(Concealed, CyclesSinceLastRefresh + 1, lastSeenUtc);

        /// <summary>
        /// Returns a new instance with updated concealed status.
        /// </summary>
        /// <param name="concealed"></param>
        /// <returns></returns>
        public ConcealmentData WithConcealed(bool concealed)
            => new ConcealmentData(concealed, CyclesSinceLastRefresh, LastSeenUtc);
    }
}