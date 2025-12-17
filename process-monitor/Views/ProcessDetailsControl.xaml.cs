using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using process_monitor.Models;

namespace process_monitor.Views
{
    /// <summary>
    /// UserControl do wyświetlania szczegółów procesu (wzorzec master/detail)
    /// Demonstracja koncepcji UserControl
    /// </summary>
    public partial class ProcessDetailsControl : UserControl, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public ProcessDetailsControl()
        {
            InitializeComponent();
        }

        /// <summary>
        /// DependencyProperty dla bindowania procesu
        /// </summary>
        public static readonly DependencyProperty ProcessProperty =
            DependencyProperty.Register(
                nameof(Process),
                typeof(ProcessInfoModel),
                typeof(ProcessDetailsControl),
                new PropertyMetadata(null, OnProcessChanged));

        public ProcessInfoModel? Process
        {
            get => (ProcessInfoModel?)GetValue(ProcessProperty);
            set => SetValue(ProcessProperty, value);
        }

        private static void OnProcessChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ProcessDetailsControl control)
            {
                control.OnPropertyChanged(nameof(ThreadsHeader));
                control.OnPropertyChanged(nameof(ModulesHeader));
            }
        }

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public string ThreadsHeader => $"Wątki ({Process?.Threads.Count ?? 0})";
        public string ModulesHeader => $"Moduły ({Process?.Modules.Count ?? 0})";
    }
}
