using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using process_monitor.Models;

namespace process_monitor.Services
{
    /// <summary>
    /// Service for tracking processes using asynchronous tasks
    /// Async timer pattern implementation for each tracked process
    /// </summary>
    public class TrackingService : IDisposable
    {
        private readonly ProcessService _processService;
        private readonly ConcurrentDictionary<int, TrackingTask> _trackingTasks;
        private readonly ObservableCollection<TrackedProcessModel> _trackedProcesses;
        private int _samplingIntervalMs = 1000; // Default sampling interval: 1 second
        private bool _disposed;

        /// <summary>
        /// Inner class representing a tracking task
        /// </summary>
        private class TrackingTask
        {
            public CancellationTokenSource CancellationTokenSource { get; set; } = new();
            public Task? Task { get; set; }
            public TrackedProcessModel TrackedProcess { get; set; } = null!;
        }

        public TrackingService(ProcessService processService)
        {
            _processService = processService;
            _trackingTasks = new ConcurrentDictionary<int, TrackingTask>();
            _trackedProcesses = new ObservableCollection<TrackedProcessModel>();
        }

        /// <summary>
        /// Collection of tracked processes (bindable)
        /// </summary>
        public ObservableCollection<TrackedProcessModel> TrackedProcesses => _trackedProcesses;

        /// <summary>
        /// Sampling interval in milliseconds
        /// </summary>
        public int SamplingIntervalMs
        {
            get => _samplingIntervalMs;
            set => _samplingIntervalMs = Math.Max(100, value); // Minimum 100ms
        }

        /// <summary>
        /// Starts tracking a process - creates a dedicated task for that process
        /// </summary>
        public async Task<bool> StartTrackingAsync(int processId, string processName)
        {
            if (_trackingTasks.ContainsKey(processId))
                return false; // Already tracked

            var trackedProcess = new TrackedProcessModel
            {
                ProcessId = processId,
                ProcessName = processName,
                StartTime = DateTime.Now,
                IsActive = true
            };

            var trackingTask = new TrackingTask
            {
                TrackedProcess = trackedProcess
            };

            if (!_trackingTasks.TryAdd(processId, trackingTask))
                return false;

            // Add to the collection on the UI thread
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _trackedProcesses.Add(trackedProcess);
            });

            // Start the async timer in a separate task
            trackingTask.Task = Task.Run(() => MonitorProcessAsync(processId, trackingTask.CancellationTokenSource.Token));

            return true;
        }

        /// <summary>
        /// Stops tracking a process
        /// </summary>
        public async Task<bool> StopTrackingAsync(int processId)
        {
            if (!_trackingTasks.TryRemove(processId, out var trackingTask))
                return false;

            // Cancel the monitoring task
            trackingTask.CancellationTokenSource.Cancel();

            try
            {
                if (trackingTask.Task != null)
                    await trackingTask.Task;
            }
            catch (OperationCanceledException) { }

            // Update end information
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                trackingTask.TrackedProcess.EndTime = DateTime.Now;
                trackingTask.TrackedProcess.IsActive = false;
            });

            trackingTask.CancellationTokenSource.Dispose();
            return true;
        }

        /// <summary>
        /// Checks whether the process is being tracked
        /// </summary>
        public bool IsTracking(int processId)
        {
            return _trackingTasks.ContainsKey(processId);
        }

        /// <summary>
        /// Gets information about a tracked process
        /// </summary>
        public TrackedProcessModel? GetTrackedProcess(int processId)
        {
            if (_trackingTasks.TryGetValue(processId, out var task))
                return task.TrackedProcess;
            return null;
        }

        /// <summary>
        /// Asynchronous timer that monitors a process - async timer concept implemented as a task
        /// </summary>
        private async Task MonitorProcessAsync(int processId, CancellationToken cancellationToken)
        {
            if (!_trackingTasks.TryGetValue(processId, out var trackingTask))
                return;

            var trackedProcess = trackingTask.TrackedProcess;

            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    // Get process memory data
                    var memoryInfo = _processService.GetProcessMemory(processId);

                    if (memoryInfo.HasValue)
                    {
                        var sample = new MemorySampleModel
                        {
                            Timestamp = DateTime.Now,
                            WorkingSet64 = memoryInfo.Value.workingSet,
                            PrivateMemorySize64 = memoryInfo.Value.privateMemory
                        };

                        // Update on the UI thread
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            trackedProcess.MemorySamples.Add(sample);
                            trackedProcess.CurrentWorkingSet = sample.WorkingSet64;
                            trackedProcess.UpdateStatistics();
                        });
                    }
                    else
                    {
                        // Process has exited
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            trackedProcess.IsActive = false;
                            trackedProcess.EndTime = DateTime.Now;
                        });

                        // Remove from active tasks
                        _trackingTasks.TryRemove(processId, out _);
                        break;
                    }

                    // Async delay - implements the async timer
                    await Task.Delay(_samplingIntervalMs, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception)
                {
                    // Continue monitoring despite errors
                    await Task.Delay(_samplingIntervalMs, cancellationToken);
                }
            }
        }

        /// <summary>
        /// Removes inactive (finished) processes from the list
        /// </summary>
        public void ClearInactiveProcesses()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                for (int i = _trackedProcesses.Count - 1; i >= 0; i--)
                {
                    if (!_trackedProcesses[i].IsActive)
                    {
                        _trackedProcesses.RemoveAt(i);
                    }
                }
            });
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            foreach (var task in _trackingTasks.Values)
            {
                task.CancellationTokenSource.Cancel();
                task.CancellationTokenSource.Dispose();
            }

            _trackingTasks.Clear();
        }
    }
}
