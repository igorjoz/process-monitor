using System.Windows;
using process_monitor.ViewModels;

namespace process_monitor
{
    /// <summary>
    /// Main application window for Process Monitor
    /// MVVM pattern implementation - code-behind kept to a minimum
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainViewModel();
            DataContext = _viewModel;
        }

        protected override void OnClosed(System.EventArgs e)
        {
            base.OnClosed(e);
            _viewModel.Dispose();
        }
    }
}