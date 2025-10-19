// csharp
// File: `TorchPlugin/PPUtility.Utillitys/GridSnapshot.cs`

using System;

namespace PPUtility.Utillitys
{
    /// <summary>
    /// Represents a snapshot of a grid's state at a specific moment in time.
    /// </summary>
    public readonly struct GridSnapshot
    {
        public readonly long EntityId;
        public readonly string DisplayName;
        public readonly double LinearSpeed;
        public readonly double AngularSpeed;
        public readonly DateTime LastActivityUtc;

        /// <summary>
        /// Initializes a new instance of the <see cref="GridSnapshot"/> struct.
        /// </summary>
        public GridSnapshot(long entityId, string displayName, double linearSpeed, double angularSpeed, DateTime lastActivityUtc)
        {
            EntityId = entityId;
            DisplayName = displayName;
            LinearSpeed = linearSpeed;
            AngularSpeed = angularSpeed;
            LastActivityUtc = lastActivityUtc;
        }
    }
}