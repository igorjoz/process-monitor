using System;
using System.Collections.ObjectModel;
using process_monitor.ViewModels;

namespace process_monitor.Models
{
    /// <summary>
    /// Model representing a memory sample over time
    /// </summary>
    public class MemorySampleModel
    {
        public DateTime Timestamp { get; set; }
        public long WorkingSet64 { get; set; }
        public long PrivateMemorySize64 { get; set; }

        public string WorkingSetFormatted => FormatBytes(WorkingSet64);
        public string PrivateMemoryFormatted => FormatBytes(PrivateMemorySize64);

        private static string FormatBytes(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            int order = 0;
            double size = bytes;
            while (size >= 1024 && order < sizes.Length - 1)
            {
                order++;
                size /= 1024;
            }
            return $"{size:0.##} {sizes[order]}";
        }
    }

    /// <summary>
    /// Model representing a tracked process with memory history
    /// </summary>
    public class TrackedProcessModel : ViewModelBase
    {
        private bool _isActive;
        private DateTime? _endTime;
        private long _currentWorkingSet;
        private long _minWorkingSet;
        private long _maxWorkingSet;
        private long _avgWorkingSet;

        public int ProcessId { get; set; }
        public string ProcessName { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }

        public DateTime? EndTime
        {
            get => _endTime;
            set => SetProperty(ref _endTime, value);
        }

        public bool IsActive
        {
            get => _isActive;
            set => SetProperty(ref _isActive, value);
        }

        public long CurrentWorkingSet
        {
            get => _currentWorkingSet;
            set => SetProperty(ref _currentWorkingSet, value);
        }

        public long MinWorkingSet
        {
            get => _minWorkingSet;
            set => SetProperty(ref _minWorkingSet, value);
        }

        public long MaxWorkingSet
        {
            get => _maxWorkingSet;
            set => SetProperty(ref _maxWorkingSet, value);
        }

        public long AvgWorkingSet
        {
            get => _avgWorkingSet;
            set => SetProperty(ref _avgWorkingSet, value);
        }

        public string CurrentWorkingSetFormatted => FormatBytes(CurrentWorkingSet);
        public string MinWorkingSetFormatted => FormatBytes(MinWorkingSet);
        public string MaxWorkingSetFormatted => FormatBytes(MaxWorkingSet);
        public string AvgWorkingSetFormatted => FormatBytes(AvgWorkingSet);

        public ObservableCollection<MemorySampleModel> MemorySamples { get; set; } = new();

        public string Status => IsActive ? "Aktywny" : "Zakończony";

        public string TooltipText
        {
            get
            {
                var duration = (EndTime ?? DateTime.Now) - StartTime;
                return $"Proces: {ProcessName} (PID: {ProcessId})\n" +
                       $"Śledzony od: {StartTime:HH:mm:ss}\n" +
                       $"Czas śledzenia: {duration:hh\\:mm\\:ss}\n" +
                       $"Status: {Status}\n" +
                       $"Pamięć: Min={MinWorkingSetFormatted}, Max={MaxWorkingSetFormatted}, Avg={AvgWorkingSetFormatted}";
            }
        }

        public TimeSpan TrackingDuration => (EndTime ?? DateTime.Now) - StartTime;

        private static string FormatBytes(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            int order = 0;
            double size = bytes;
            while (size >= 1024 && order < sizes.Length - 1)
            {
                order++;
                size /= 1024;
            }
            return $"{size:0.##} {sizes[order]}";
        }

        public void UpdateStatistics()
        {
            if (MemorySamples.Count == 0) return;

            long min = long.MaxValue;
            long max = long.MinValue;
            long sum = 0;

            foreach (var sample in MemorySamples)
            {
                if (sample.WorkingSet64 < min) min = sample.WorkingSet64;
                if (sample.WorkingSet64 > max) max = sample.WorkingSet64;
                sum += sample.WorkingSet64;
            }

            MinWorkingSet = min;
            MaxWorkingSet = max;
            AvgWorkingSet = sum / MemorySamples.Count;

            OnPropertyChanged(nameof(MinWorkingSetFormatted));
            OnPropertyChanged(nameof(MaxWorkingSetFormatted));
            OnPropertyChanged(nameof(AvgWorkingSetFormatted));
            OnPropertyChanged(nameof(TooltipText));
        }
    }
}
