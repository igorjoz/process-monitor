using System.Windows;
using process_monitor.Services;
using process_monitor.ViewModels;

namespace process_monitor.Views
{
    /// <summary>
    /// Okno wyświetlające listę śledzonych procesów z informacjami o pamięci
    /// </summary>
    public partial class TrackedProcessesWindow : Window
    {
        public TrackedProcessesWindow(TrackingService trackingService)
        {
            InitializeComponent();
            DataContext = new TrackedProcessesViewModel(trackingService);
        }
    }
}
