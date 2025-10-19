using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using Sandbox.ModAPI;
using TorchPlugin;
using VRage.Game.ModAPI;

/// <summary>
/// ViewModel for the Physics Performance Utility configuration.
/// </summary>
public class ConfigViewModel : INotifyPropertyChanged
{
    private readonly PhysicsPerformanceUtility _plugin;

    public ConfigViewModel(PhysicsPerformanceUtility plugin = null)
    {
        _plugin = plugin;
        LoadFromConfig();
    }

    private void LoadFromConfig()
    {
        if (_plugin?.TypedConfig == null) return;

        _enabled = _plugin.TypedConfig.Enabled;
        _enableNotifications = _plugin.TypedConfig.EnableNotifications;
        _debugLogging = _plugin.TypedConfig.DebugLogging;
        _linearVelocityThreshold = _plugin.TypedConfig.LinearVelocityThreshold;
        _angularVelocityThreshold = _plugin.TypedConfig.AngularVelocityThreshold;
        _tickInterval = _plugin.TypedConfig.TickInterval;

        // Notify all properties loaded
        OnPropertyChanged(string.Empty);
    }

    private void SaveToConfig()
    {
        if (_plugin?.TypedConfig == null) return;

        _plugin.TypedConfig.Enabled = _enabled;
        _plugin.TypedConfig.EnableNotifications = _enableNotifications;
        _plugin.TypedConfig.DebugLogging = _debugLogging;
        _plugin.TypedConfig.LinearVelocityThreshold = (float)_linearVelocityThreshold;
        _plugin.TypedConfig.AngularVelocityThreshold = (float)_angularVelocityThreshold;
        _plugin.TypedConfig.TickInterval = (int)_tickInterval;

        _plugin.SaveConfig(); // Fixed: use lowercase 'config'
    }

    private bool _enabled = true;
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled != value)
            {
                _enabled = value;
                OnPropertyChanged(nameof(Enabled));
                SaveToConfig();
            }
        }
    }

    private bool _detectCodeChanges = true;
    public bool DetectCodeChanges
    {
        get => _detectCodeChanges;
        set
        {
            if (_detectCodeChanges != value)
            {
                _detectCodeChanges = value;
                OnPropertyChanged(nameof(DetectCodeChanges));
                SaveToConfig();
            }
        }
    }

    private bool _enableNotifications = true;
    public bool EnableNotifications
    {
        get => _enableNotifications;
        set
        {
            if (_enableNotifications != value)
            {
                _enableNotifications = value;
                OnPropertyChanged(nameof(EnableNotifications));
                SaveToConfig();
            }
        }
    }

    private bool _debugLogging;
    public bool DebugLogging
    {
        get => _debugLogging;
        set
        {
            if (_debugLogging != value)
            {
                _debugLogging = value;
                OnPropertyChanged(nameof(DebugLogging));
                SaveToConfig();
            }
        }
    }

    private double _linearVelocityThreshold = 0.5;
    // Used by XAML data binding - ignore unused property warning
    public double LinearVelocityThreshold
    {
        get => _linearVelocityThreshold;
        set
        {
            if (Math.Abs(_linearVelocityThreshold - value) > double.Epsilon)
            {
                _linearVelocityThreshold = value;
                OnPropertyChanged(nameof(LinearVelocityThreshold));
                SaveToConfig();
            }
        }
    }


    private double _angularVelocityThreshold = 0.5;
    public double AngularVelocityThreshold
    {
        get => _angularVelocityThreshold;
        set
        {
            if (Math.Abs(_angularVelocityThreshold - value) > double.Epsilon)
            {
                _angularVelocityThreshold = value;
                OnPropertyChanged(nameof(AngularVelocityThreshold));
                SaveToConfig();
            }
        }
    }

    private bool _enableClustering = true;
    public bool EnableClustering
    {
        get => _enableClustering;
        set
        {
            if (_enableClustering != value)
            {
                _enableClustering = value;
                OnPropertyChanged(nameof(EnableClustering));
                SaveToConfig();
            }
        }
    }

    private double _clusterDetectionRadius = 100;
    public double ClusterDetectionRadius
    {
        get => _clusterDetectionRadius;
        set
        {
            if (Math.Abs(_clusterDetectionRadius - value) > double.Epsilon)
            {
                _clusterDetectionRadius = value;
                OnPropertyChanged(nameof(ClusterDetectionRadius));
                SaveToConfig();
            }
        }
    }

    private double _clusterRadius = 50;
    public double ClusterRadius
    {
        get => _clusterRadius;
        set
        {
            if (Math.Abs(_clusterRadius - value) > double.Epsilon)
            {
                _clusterRadius = value;
                OnPropertyChanged(nameof(ClusterRadius));
                SaveToConfig();
            }
        }
    }

    private double _idleThreshold = 0.1;
    public double IdleThreshold
    {
        get => _idleThreshold;
        set
        {
            if (Math.Abs(_idleThreshold - value) > double.Epsilon)
            {
                _idleThreshold = value;
                OnPropertyChanged(nameof(IdleThreshold));
                SaveToConfig();
            }
        }
    }

    private double _tickInterval = 60;
    public double TickInterval
    {
        get => _tickInterval;
        set
        {
            if (Math.Abs(_tickInterval - value) > double.Epsilon)
            {
                _tickInterval = value;
                OnPropertyChanged(nameof(TickInterval));
                SaveToConfig();
            }
        }
    }
    
    public void UpdateConcealmentView()
    {
        var plugin = PhysicsPerformanceUtility.Instance;
        if (plugin?.ClusterManager == null) return;

        ActiveConcealedGrids.Clear();
        foreach (var id in plugin.ClusterManager.GetConcealedGridIds())
        {
            var grid = MyAPIGateway.Entities.GetEntityById((long?)id) as IMyCubeGrid;
            ActiveConcealedGrids.Add(grid?.DisplayName ?? $"Grid {id}");
        }
    }


    private string _statusText = "Ready";
    public string StatusText
    {
        get => _statusText;
        set
        {
            if (_statusText != value)
            {
                _statusText = value;
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    private ObservableCollection<string> _gridsDueForConcealment = new ObservableCollection<string>();
    public ObservableCollection<string> GridsDueForConcealment
    {
        get => _gridsDueForConcealment;
        set
        {
            _gridsDueForConcealment = value;
            OnPropertyChanged(nameof(GridsDueForConcealment));
        }
    }

    private ObservableCollection<string> _activeConcealedGrids = new ObservableCollection<string>();
    public ObservableCollection<string> ActiveConcealedGrids
    {
        get => _activeConcealedGrids;
        set
        {
            _activeConcealedGrids = value;
            OnPropertyChanged(nameof(ActiveConcealedGrids));
        }
    }

    public event PropertyChangedEventHandler PropertyChanged;
    protected void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
