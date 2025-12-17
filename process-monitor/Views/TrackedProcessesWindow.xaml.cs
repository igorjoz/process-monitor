using System.Windows;
using process_monitor.Services;
using process_monitor.ViewModels;

namespace process_monitor.Views
{
    /// <summary>
    /// Window displaying the list of tracked processes with memory information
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
