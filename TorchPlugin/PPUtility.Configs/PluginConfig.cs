using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Xml.Serialization;
using Shared.Config;
using Torch;
using Torch.Views;

namespace TorchPlugin
{
    /// <summary>
    /// Configuration class for the plugin.
    /// </summary>
    [Serializable]
    public class PluginConfig : ViewModel, IPluginConfig
    {
        private bool enabled = true;
        private bool detectCodeChanges = true;
        private bool enableNotifications = true;
        private float linearVelocityThreshold = 0.1f;
        private float angularVelocityThreshold = 0.1f;
        private float clusterDetectionRadius = 15f;
        private float clusterRadius = 100f;
        private float idleThreshold = 0.1f;
        private int tickInterval = 60;
        private bool enableClustering = true;
        private int idleTicksBeforeSleep = 300;   // default ~5s at 60 TPS
        private bool debugLogging;

        public ObservableCollection<string> GridsDueForConcealment { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> ActiveConcealedGrids { get; } = new ObservableCollection<string>();

        /// <summary>
        /// List of grid names to exclude from processing
        /// </summary>
        [XmlArray("ExcludeGridsByName")]
        [XmlArrayItem("GridName")]
        public List<string> ExcludeGridsByName { get; set; } = new List<string>();

        /// <summary>
        /// List of grid IDs to exclude from processing
        /// </summary>
        [XmlArray("ExcludeGridsById")]
        [XmlArrayItem("GridId")]
        public List<long> ExcludeGridsById { get; set; } = new List<long>();

        /// <summary>
        /// Enables the plugin
        /// </summary>
        [Display(Order = 1, GroupName = "General", Name = "Enable plugin", Description = "Enable the plugin")]
        public bool Enabled
        {
            get => enabled;
            set => SetValue(ref enabled, value);
        }

        /// <summary>
        /// Enables checking for changes in patched game code (disable this on Proton/Linux)
        /// </summary>
        [Display(Order = 2, GroupName = "General", Name = "Detect code changes", Description = "Disable the plugin if any changes to the game code are detected before patching")]
        public bool DetectCodeChanges
        {
            get => detectCodeChanges;
            set => SetValue(ref detectCodeChanges, value);
        }

        /// <summary>
        /// Enables notifications when grids are woken up by the plugin
        /// </summary>
        [Display(Order = 3, GroupName = "General", Name = "Enable notifications", Description = "Show notifications when grids are woken up by the plugin")]
        public bool EnableNotifications
        {
            get => enableNotifications;
            set => SetValue(ref enableNotifications, value);
        }

        /// <summary>
        /// Below this velocity, grids may be slept
        /// </summary>
        [Display(Order = 4, GroupName = "Physics", Name = "Linear Velocity Threshold", Description = "Below this velocity, grids may be slept")]
        public float LinearVelocityThreshold
        {
            get => linearVelocityThreshold;
            set => SetValue(ref linearVelocityThreshold, value);
        }

        /// <summary>
        /// Below this angular velocity, grids may be slept
        /// </summary>
        [Display(Order = 5, GroupName = "Physics", Name = "Angular Velocity Threshold", Description = "Below this angular velocity, grids may be slept")]
        public float AngularVelocityThreshold
        {
            get => angularVelocityThreshold;
            set => SetValue(ref angularVelocityThreshold, value);
        }

        /// <summary>
        /// Radius used to detect clusters of nearby grids
        /// </summary>
        [Display(Order = 6, GroupName = "Physics", Name = "Cluster Detection Radius", Description = "Radius used to detect clusters of nearby grids")]
        public float ClusterDetectionRadius
        {
            get => clusterDetectionRadius;
            set => SetValue(ref clusterDetectionRadius, value);
        }

        /// <summary>
        /// Enables clustering of nearby grids to optimize physics processing
        /// </summary>
        [Display(Order = 7, GroupName = "Clustering", Name = "Enable clustering")]
        public bool EnableClustering { get => enableClustering; set => SetValue(ref enableClustering, value); }

        /// <summary>
        /// Distance threshold to consider grids as part of the same cluster
        /// </summary>
        [Display(Order = 8, GroupName = "Clustering", Name = "Cluster radius (m)")]
        public float ClusterRadius { get => clusterRadius; set => SetValue(ref clusterRadius, value); }

        /// <summary>
        /// Below this velocity, clusters may be slept if all grids in the cluster are below this threshold
        /// </summary>
        [Display(Order = 9, GroupName = "Clustering", Name = "Idle velocity threshold")]
        public float IdleThreshold { get => idleThreshold; set => SetValue(ref idleThreshold, value); }

        /// <summary>
        /// How often (in ticks) to update cluster states
        /// </summary>
        [Display(Order = 10, GroupName = "Clustering", Name = "Cluster tick interval (ticks)")]
        public int TickInterval { get => tickInterval; set => SetValue(ref tickInterval, value); }

        /// <summary>
        /// Number of consecutive idle ticks before a grid or cluster is put to sleep
        /// </summary>
        [Display(Order = 11, GroupName = "Clustering", Name = "Idle ticks before sleep (ticks)", Description = "Number of consecutive idle ticks before a grid or cluster is put to sleep")]
        public int IdleTicksBeforeSleep
        {
            get => idleTicksBeforeSleep;
            set => SetValue(ref idleTicksBeforeSleep, value);
        }

        /// <summary>
        /// Enables debug logging to the Torch log file
        /// </summary>
        [Display(Order = 12, GroupName = "General", Name = "Enable debug logging", Description = "Enable debug logging to the Torch log file")]
        public bool DebugLogging
        {
            get => debugLogging;
            set => SetValue(ref debugLogging, value);
        }
    }
}
