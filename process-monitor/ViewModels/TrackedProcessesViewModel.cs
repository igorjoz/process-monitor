using System.Collections.ObjectModel;
using System.Windows.Input;
using process_monitor.Commands;
using process_monitor.Models;
using process_monitor.Services;

namespace process_monitor.ViewModels
{
    /// <summary>
    /// ViewModel for the tracked processes window
    /// </summary>
    public class TrackedProcessesViewModel : ViewModelBase
    {
        private readonly TrackingService _trackingService;
        private TrackedProcessModel? _selectedTrackedProcess;

        public TrackedProcessesViewModel(TrackingService trackingService)
        {
            _trackingService = trackingService;
            
            ClearInactiveCommand = new RelayCommand(ClearInactive);
            StopTrackingCommand = new AsyncRelayCommand(StopTrackingAsync, _ => SelectedTrackedProcess?.IsActive == true);
        }

        public ObservableCollection<TrackedProcessModel> TrackedProcesses => _trackingService.TrackedProcesses;

        public TrackedProcessModel? SelectedTrackedProcess
        {
            get => _selectedTrackedProcess;
            set
            {
                if (SetProperty(ref _selectedTrackedProcess, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public ICommand ClearInactiveCommand { get; }
        public ICommand StopTrackingCommand { get; }

        private void ClearInactive()
        {
            _trackingService.ClearInactiveProcesses();
        }

        private async Task StopTrackingAsync(object? parameter)
        {
            if (SelectedTrackedProcess == null) return;
            await _trackingService.StopTrackingAsync(SelectedTrackedProcess.ProcessId);
        }
    }
}
