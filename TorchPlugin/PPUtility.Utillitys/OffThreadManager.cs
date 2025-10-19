// csharp

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using PPUtility.Concealment;
using Shared.Logging;

namespace PPUtility.Utillitys
{
    public class OffThreadManager : IDisposable
    {
        private readonly ConcurrentDictionary<long, ConcealmentData> _allStatus = new ConcurrentDictionary<long, ConcealmentData>();
        private readonly ConcurrentQueue<Action> _mainThreadActions = new ConcurrentQueue<Action>();
        private readonly ConcurrentQueue<GridSnapshot> _snapshots = new ConcurrentQueue<GridSnapshot>();
        private CancellationTokenSource _cts;
        private Task _loopTask;
        private readonly object _startStopLock = new object();
        private readonly int _maxPerCycle;
        private readonly int _updateIntervalSeconds;
        private readonly IPluginLogger _logger;
        private readonly int _pruneIntervalLoops = 12; // every N loops run prune pass
        private readonly TimeSpan _pruneOlderThan = TimeSpan.FromHours(1); // prune entries not seen for this duration
        private int _loopCount;

        public OffThreadManager(int maxPerCycle = 100, int updateIntervalSeconds = 5, IPluginLogger logger = null)
        {
            _maxPerCycle = Math.Max(1, maxPerCycle);
            _updateIntervalSeconds = Math.Max(1, updateIntervalSeconds);
            _logger = logger;
        }

        public void Start()
        {
            lock (_startStopLock)
            {
                if (_cts != null && !_cts.IsCancellationRequested) return;
                _cts = new CancellationTokenSource();
                _loopTask = Task.Run(() => LoopAsync(_cts.Token), _cts.Token);
                _logger?.Debug("OffThreadManager started.");
            }
        }

        // synchronous compatibility wrapper
        public void Stop()
        {
            try
            {
                StopAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _logger?.Warning(ex, "Error during synchronous Stop()");
            }
        }

        public async Task StopAsync(TimeSpan? timeout = null)
        {
            Task runningTask;
            lock (_startStopLock)
            {
                if (_cts == null)
                    return;
                _cts.Cancel();
                runningTask = _loopTask ?? Task.CompletedTask;
            }

            var waitTimeout = timeout ?? TimeSpan.FromSeconds(5);
            try
            {
                var completed = await Task.WhenAny(runningTask, Task.Delay(waitTimeout)).ConfigureAwait(false);
                if (completed != runningTask)
                {
                    _logger?.Warning("OffThreadManager stop: loop did not complete within timeout.");
                }

                try { await runningTask.ConfigureAwait(false); } catch (OperationCanceledException) { /* expected */ } catch (Exception ex) { _logger?.Warning(ex, "Loop task ended with exception during StopAsync."); }
            }
            finally
            {
                lock (_startStopLock)
                {
                    try { _cts?.Dispose(); }
                    catch
                    {
                        // ignored
                    }

                    _cts = null;
                    _loopTask = null;
                    _logger?.Debug("OffThreadManager stopped.");
                }
            }
        }
        
        public Task DisposeAsync()
        {
            return StopAsync();
        }


        public void ExecuteMainThreadActions()
        {
            while (_mainThreadActions.TryDequeue(out var action))
            {
                try
                {
                    action();
                }
                catch (OperationCanceledException) { /* expected if shutdown racing */ }
                catch (Exception ex)
                {
                    _logger?.Warning(ex, "Exception while executing marshalled main-thread action.");
                }
            }
        }

        public void EnqueueSnapshot(GridSnapshot snapshot) => _snapshots.Enqueue(snapshot);

        public void EnqueueMainThreadAction(Action action) => _mainThreadActions.Enqueue(action);

        public bool TryAddGrid(long id, ConcealmentData data) => _allStatus.TryAdd(id, data);
        public bool TryRemoveGrid(long id) => _allStatus.TryRemove(id, out _);

        private async Task LoopAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var processed = 0;
                    while (processed < _maxPerCycle && _snapshots.TryDequeue(out var snap))
                    {
                        processed++;

                        try
                        {
                            _allStatus.AddOrUpdate(
                                snap.EntityId,
                                _ => new ConcealmentData(false, 0, snap.LastActivityUtc),
                                (_, prev) => prev.WithUpdatedSeen(snap.LastActivityUtc)
                            );

                            var shouldConceal = PerformCpuChecks(snap);

                            if (shouldConceal)
                            {
                                var id = snap.EntityId;
                                var name = snap.DisplayName;

                                EnqueueMainThreadAction(() =>
                                {
                                    try
                                    {
                                        // resolve entity defensively here using id/name
                                    }
                                    catch (Exception ex)
                                    {
                                        _logger?.Warning(ex, $"Marshalled action failed for entity {id} ({name})");
                                    }
                                });
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger?.Warning(ex, $"Error processing snapshot for entity {snap.EntityId}");
                        }
                    }

                    _loopCount++;
                    if (_loopCount % _pruneIntervalLoops == 0)
                    {
                        try
                        {
                            var cutoff = DateTime.UtcNow - _pruneOlderThan;
                            foreach (var kv in _allStatus)
                            {
                                var id = kv.Key;
                                var data = kv.Value;
                                if (data.LastSeenUtc < cutoff || data.CyclesSinceLastRefresh > (_pruneOlderThan.TotalSeconds / Math.Max(1, _updateIntervalSeconds) * 2))
                                {
                                    if (_allStatus.TryRemove(id, out _))
                                        _logger?.Debug($"Pruned stale ConcealmentData for entity {id}");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger?.Warning(ex, "Error during prune pass in OffThreadManager.");
                        }
                    }

                    await Task.Delay(TimeSpan.FromSeconds(_updateIntervalSeconds), token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { /* expected on shutdown */ }
            catch (Exception ex)
            {
                _logger?.Error(ex, "Unhandled exception in OffThreadManager loop.");
            }
        }

        private bool PerformCpuChecks(GridSnapshot snap)
        {
            const double linearThreshold = 0.05;
            const double angularThreshold = 0.02;
            var idle = snap.LinearSpeed <= linearThreshold && snap.AngularSpeed <= angularThreshold;
            var idleLongEnough = (DateTime.UtcNow - snap.LastActivityUtc).TotalSeconds >= 30;
            return idle && idleLongEnough;
        }

        public void Dispose() => Stop();
    }
}
