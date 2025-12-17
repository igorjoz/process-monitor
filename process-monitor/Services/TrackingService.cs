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
    /// Serwis do śledzenia procesów z wykorzystaniem asynchronicznych tasków
    /// Implementacja wzorca async timer dla każdego śledzonego procesu
    /// </summary>
    public class TrackingService : IDisposable
    {
        private readonly ProcessService _processService;
        private readonly ConcurrentDictionary<int, TrackingTask> _trackingTasks;
        private readonly ObservableCollection<TrackedProcessModel> _trackedProcesses;
        private int _samplingIntervalMs = 1000; // Domyślny interwał próbkowania: 1 sekunda
        private bool _disposed;

        /// <summary>
        /// Klasa wewnętrzna reprezentująca zadanie śledzenia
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
        /// Kolekcja śledzonych procesów (bindowalna)
        /// </summary>
        public ObservableCollection<TrackedProcessModel> TrackedProcesses => _trackedProcesses;

        /// <summary>
        /// Interwał próbkowania w milisekundach
        /// </summary>
        public int SamplingIntervalMs
        {
            get => _samplingIntervalMs;
            set => _samplingIntervalMs = Math.Max(100, value); // Minimum 100ms
        }

        /// <summary>
        /// Rozpoczyna śledzenie procesu - tworzy oddzielny task dla danego procesu
        /// </summary>
        public async Task<bool> StartTrackingAsync(int processId, string processName)
        {
            if (_trackingTasks.ContainsKey(processId))
                return false; // Już śledzony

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

            // Dodaj do kolekcji na UI thread
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _trackedProcesses.Add(trackedProcess);
            });

            // Uruchom asynchroniczny timer w oddzielnym tasku
            trackingTask.Task = Task.Run(() => MonitorProcessAsync(processId, trackingTask.CancellationTokenSource.Token));

            return true;
        }

        /// <summary>
        /// Zatrzymuje śledzenie procesu
        /// </summary>
        public async Task<bool> StopTrackingAsync(int processId)
        {
            if (!_trackingTasks.TryRemove(processId, out var trackingTask))
                return false;

            // Anuluj task monitorowania
            trackingTask.CancellationTokenSource.Cancel();

            try
            {
                if (trackingTask.Task != null)
                    await trackingTask.Task;
            }
            catch (OperationCanceledException) { }

            // Zaktualizuj informacje o zakończeniu
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                trackingTask.TrackedProcess.EndTime = DateTime.Now;
                trackingTask.TrackedProcess.IsActive = false;
            });

            trackingTask.CancellationTokenSource.Dispose();
            return true;
        }

        /// <summary>
        /// Sprawdza czy proces jest śledzony
        /// </summary>
        public bool IsTracking(int processId)
        {
            return _trackingTasks.ContainsKey(processId);
        }

        /// <summary>
        /// Pobiera informacje o śledzonym procesie
        /// </summary>
        public TrackedProcessModel? GetTrackedProcess(int processId)
        {
            if (_trackingTasks.TryGetValue(processId, out var task))
                return task.TrackedProcess;
            return null;
        }

        /// <summary>
        /// Asynchroniczny timer monitorujący proces - realizacja koncepcji async timer w formie tasku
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
                    // Pobierz dane o pamięci procesu
                    var memoryInfo = _processService.GetProcessMemory(processId);

                    if (memoryInfo.HasValue)
                    {
                        var sample = new MemorySampleModel
                        {
                            Timestamp = DateTime.Now,
                            WorkingSet64 = memoryInfo.Value.workingSet,
                            PrivateMemorySize64 = memoryInfo.Value.privateMemory
                        };

                        // Aktualizuj na UI thread
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            trackedProcess.MemorySamples.Add(sample);
                            trackedProcess.CurrentWorkingSet = sample.WorkingSet64;
                            trackedProcess.UpdateStatistics();
                        });
                    }
                    else
                    {
                        // Proces zakończył się
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            trackedProcess.IsActive = false;
                            trackedProcess.EndTime = DateTime.Now;
                        });

                        // Usuń z aktywnych zadań
                        _trackingTasks.TryRemove(processId, out _);
                        break;
                    }

                    // Async delay - realizacja async timera
                    await Task.Delay(_samplingIntervalMs, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception)
                {
                    // Kontynuuj monitorowanie mimo błędów
                    await Task.Delay(_samplingIntervalMs, cancellationToken);
                }
            }
        }

        /// <summary>
        /// Czyści nieaktywne (zakończone) procesy z listy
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
