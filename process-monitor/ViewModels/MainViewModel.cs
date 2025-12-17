using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using process_monitor.Commands;
using process_monitor.Models;
using process_monitor.Services;

namespace process_monitor.ViewModels
{
    /// <summary>
    /// Główny ViewModel dla okna głównego aplikacji
    /// Implementacja wzorca MVVM
    /// </summary>
    public class MainViewModel : ViewModelBase, IDisposable
    {
        private readonly ProcessService _processService;
        private readonly TrackingService _trackingService;
        private CancellationTokenSource? _autoRefreshCts;
        
        private ObservableCollection<ProcessInfoModel> _processes;
        private ProcessInfoModel? _selectedProcess;
        private ProcessInfoModel? _selectedProcessDetails;
        private string _filterText = string.Empty;
        private bool _isAutoRefreshEnabled;
        private int _refreshIntervalSeconds = 5;
        private int _samplingIntervalMs = 1000;
        private bool _isLoading;
        private string _statusMessage = "Gotowy";
        private ProcessPriorityClass? _selectedPriority;

        private ICollectionView _processesView;

        public MainViewModel()
        {
            _processService = new ProcessService();
            _trackingService = new TrackingService(_processService);
            _processes = new ObservableCollection<ProcessInfoModel>();
            _processesView = CollectionViewSource.GetDefaultView(_processes);
            _processesView.Filter = FilterProcess;

            // Inicjalizacja komend
            RefreshCommand = new AsyncRelayCommand(RefreshProcessesAsync);
            StartAutoRefreshCommand = new RelayCommand(StartAutoRefresh, () => !IsAutoRefreshEnabled);
            StopAutoRefreshCommand = new RelayCommand(StopAutoRefresh, () => IsAutoRefreshEnabled);
            ToggleTrackingCommand = new AsyncRelayCommand(ToggleTrackingAsync, _ => SelectedProcess != null);
            ChangePriorityCommand = new RelayCommand(ChangePriority, () => SelectedProcess != null && SelectedPriority != null);
            KillProcessCommand = new RelayCommand(KillProcess, () => SelectedProcess != null);
            OpenTrackedWindowCommand = new RelayCommand(OpenTrackedWindow);

            // Początkowe odświeżenie
            _ = RefreshProcessesAsync(null);
        }

        #region Properties

        public ObservableCollection<ProcessInfoModel> Processes => _processes;

        public ICollectionView ProcessesView => _processesView;

        public ObservableCollection<TrackedProcessModel> TrackedProcesses => _trackingService.TrackedProcesses;

        public ProcessInfoModel? SelectedProcess
        {
            get => _selectedProcess;
            set
            {
                if (SetProperty(ref _selectedProcess, value))
                {
                    OnPropertyChanged(nameof(CanManageProcess));
                    if (value != null)
                    {
                        SelectedPriority = value.Priority;
                    }
                    LoadProcessDetailsAsync(value);
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public ProcessInfoModel? SelectedProcessDetails
        {
            get => _selectedProcessDetails;
            set => SetProperty(ref _selectedProcessDetails, value);
        }

        public string FilterText
        {
            get => _filterText;
            set
            {
                if (SetProperty(ref _filterText, value))
                {
                    _processesView.Refresh();
                }
            }
        }

        public bool IsAutoRefreshEnabled
        {
            get => _isAutoRefreshEnabled;
            set => SetProperty(ref _isAutoRefreshEnabled, value);
        }

        public int RefreshIntervalSeconds
        {
            get => _refreshIntervalSeconds;
            set => SetProperty(ref _refreshIntervalSeconds, Math.Max(1, value));
        }

        public int SamplingIntervalMs
        {
            get => _samplingIntervalMs;
            set
            {
                if (SetProperty(ref _samplingIntervalMs, Math.Max(100, value)))
                {
                    _trackingService.SamplingIntervalMs = _samplingIntervalMs;
                }
            }
        }

        public bool IsLoading
        {
            get => _isLoading;
            set => SetProperty(ref _isLoading, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public bool CanManageProcess => SelectedProcess != null;

        public ProcessPriorityClass? SelectedPriority
        {
            get => _selectedPriority;
            set
            {
                if (SetProperty(ref _selectedPriority, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public Array PriorityClasses => Enum.GetValues(typeof(ProcessPriorityClass));

        #endregion

        #region Commands

        public ICommand RefreshCommand { get; }
        public ICommand StartAutoRefreshCommand { get; }
        public ICommand StopAutoRefreshCommand { get; }
        public ICommand ToggleTrackingCommand { get; }
        public ICommand ChangePriorityCommand { get; }
        public ICommand KillProcessCommand { get; }
        public ICommand OpenTrackedWindowCommand { get; }

        #endregion

        #region Methods

        /// <summary>
        /// Odświeża listę procesów asynchronicznie
        /// </summary>
        private async Task RefreshProcessesAsync(object? parameter)
        {
            IsLoading = true;
            StatusMessage = "Odświeżanie listy procesów...";

            try
            {
                var processes = await Task.Run(() => _processService.GetAllProcesses());

                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    // Zachowaj informacje o śledzeniu
                    var trackedIds = _processes.Where(p => p.IsTracked)
                        .ToDictionary(p => p.Id, p => p.TrackingStartTime);

                    _processes.Clear();
                    foreach (var process in processes)
                    {
                        if (trackedIds.TryGetValue(process.Id, out var startTime))
                        {
                            process.IsTracked = true;
                            process.TrackingStartTime = startTime;
                        }
                        
                        // Sprawdź czy jest aktywnie śledzony przez serwis
                        if (_trackingService.IsTracking(process.Id))
                        {
                            process.IsTracked = true;
                            var tracked = _trackingService.GetTrackedProcess(process.Id);
                            if (tracked != null)
                                process.TrackingStartTime = tracked.StartTime;
                        }

                        _processes.Add(process);
                    }

                    _processesView.Refresh();
                });

                StatusMessage = $"Znaleziono {processes.Count} procesów. Ostatnie odświeżenie: {DateTime.Now:HH:mm:ss}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Błąd podczas odświeżania: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        /// <summary>
        /// Ładuje szczegóły wybranego procesu
        /// </summary>
        private async void LoadProcessDetailsAsync(ProcessInfoModel? process)
        {
            if (process == null)
            {
                SelectedProcessDetails = null;
                return;
            }

            try
            {
                var details = await Task.Run(() => _processService.GetProcessDetails(process.Id));
                if (details != null)
                {
                    details.IsTracked = _trackingService.IsTracking(process.Id);
                    var tracked = _trackingService.GetTrackedProcess(process.Id);
                    if (tracked != null)
                        details.TrackingStartTime = tracked.StartTime;
                }
                SelectedProcessDetails = details;
            }
            catch
            {
                SelectedProcessDetails = null;
            }
        }

        /// <summary>
        /// Uruchamia automatyczne odświeżanie
        /// </summary>
        private void StartAutoRefresh()
        {
            if (IsAutoRefreshEnabled) return;

            _autoRefreshCts = new CancellationTokenSource();
            IsAutoRefreshEnabled = true;

            _ = AutoRefreshLoopAsync(_autoRefreshCts.Token);
        }

        /// <summary>
        /// Zatrzymuje automatyczne odświeżanie
        /// </summary>
        private void StopAutoRefresh()
        {
            _autoRefreshCts?.Cancel();
            _autoRefreshCts?.Dispose();
            _autoRefreshCts = null;
            IsAutoRefreshEnabled = false;
        }

        /// <summary>
        /// Pętla automatycznego odświeżania z wykorzystaniem async/await
        /// </summary>
        private async Task AutoRefreshLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(RefreshIntervalSeconds * 1000, cancellationToken);
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        await RefreshProcessesAsync(null);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        /// <summary>
        /// Włącza/wyłącza śledzenie wybranego procesu
        /// </summary>
        private async Task ToggleTrackingAsync(object? parameter)
        {
            if (SelectedProcess == null) return;

            var processId = SelectedProcess.Id;
            var processName = SelectedProcess.Name;

            if (_trackingService.IsTracking(processId))
            {
                await _trackingService.StopTrackingAsync(processId);
                SelectedProcess.IsTracked = false;
                SelectedProcess.TrackingStartTime = null;
                StatusMessage = $"Zakończono śledzenie procesu: {processName}";
            }
            else
            {
                await _trackingService.StartTrackingAsync(processId, processName);
                SelectedProcess.IsTracked = true;
                var tracked = _trackingService.GetTrackedProcess(processId);
                if (tracked != null)
                    SelectedProcess.TrackingStartTime = tracked.StartTime;
                StatusMessage = $"Rozpoczęto śledzenie procesu: {processName}";
            }

            OnPropertyChanged(nameof(SelectedProcess));
            if (SelectedProcessDetails != null)
            {
                SelectedProcessDetails.IsTracked = SelectedProcess.IsTracked;
                SelectedProcessDetails.TrackingStartTime = SelectedProcess.TrackingStartTime;
            }
        }

        /// <summary>
        /// Zmienia priorytet procesu
        /// </summary>
        private void ChangePriority()
        {
            if (SelectedProcess == null || SelectedPriority == null) return;

            if (_processService.SetProcessPriority(SelectedProcess.Id, SelectedPriority.Value))
            {
                SelectedProcess.Priority = SelectedPriority.Value;
                StatusMessage = $"Zmieniono priorytet procesu {SelectedProcess.Name} na {SelectedPriority}";
                LoadProcessDetailsAsync(SelectedProcess);
            }
            else
            {
                StatusMessage = $"Nie udało się zmienić priorytetu procesu {SelectedProcess.Name}";
                MessageBox.Show($"Nie udało się zmienić priorytetu procesu {SelectedProcess.Name}.\nMoże być wymagane uruchomienie jako administrator.",
                    "Błąd", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        /// <summary>
        /// Zabija wybrany proces
        /// </summary>
        private void KillProcess()
        {
            if (SelectedProcess == null) return;

            var result = MessageBox.Show(
                $"Czy na pewno chcesz zakończyć proces {SelectedProcess.Name} (PID: {SelectedProcess.Id})?",
                "Potwierdzenie",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            // Najpierw zatrzymaj śledzenie jeśli jest aktywne
            if (_trackingService.IsTracking(SelectedProcess.Id))
            {
                _ = _trackingService.StopTrackingAsync(SelectedProcess.Id);
            }

            if (_processService.KillProcess(SelectedProcess.Id))
            {
                StatusMessage = $"Zakończono proces: {SelectedProcess.Name}";
                _ = RefreshProcessesAsync(null);
            }
            else
            {
                StatusMessage = $"Nie udało się zakończyć procesu {SelectedProcess.Name}";
                MessageBox.Show($"Nie udało się zakończyć procesu {SelectedProcess.Name}.\nMoże być wymagane uruchomienie jako administrator.",
                    "Błąd", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        /// <summary>
        /// Otwiera okno śledzonych procesów
        /// </summary>
        private void OpenTrackedWindow()
        {
            var window = new Views.TrackedProcessesWindow(_trackingService);
            window.Show();
        }

        /// <summary>
        /// Filtruje procesy według tekstu filtru
        /// </summary>
        private bool FilterProcess(object item)
        {
            if (string.IsNullOrWhiteSpace(FilterText))
                return true;

            if (item is ProcessInfoModel process)
            {
                return process.Name.Contains(FilterText, StringComparison.OrdinalIgnoreCase) ||
                       process.Id.ToString().Contains(FilterText);
            }

            return false;
        }

        public void Dispose()
        {
            StopAutoRefresh();
            _trackingService.Dispose();
        }

        #endregion
    }
}
