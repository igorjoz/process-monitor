using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using process_monitor.ViewModels;

namespace process_monitor.Models
{
    /// <summary>
    /// Model reprezentujący informacje o wątku procesu
    /// </summary>
    public class ThreadInfoModel
    {
        public int Id { get; set; }
        public string State { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;
        public TimeSpan TotalProcessorTime { get; set; }
        public DateTime StartTime { get; set; }
    }

    /// <summary>
    /// Model reprezentujący informacje o module procesu
    /// </summary>
    public class ModuleInfoModel
    {
        public string Name { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public long MemorySize { get; set; }
        public string MemorySizeFormatted => FormatBytes(MemorySize);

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
    /// Model reprezentujący informacje o procesie
    /// </summary>
    public class ProcessInfoModel : ViewModelBase
    {
        private bool _isTracked;
        private DateTime? _trackingStartTime;
        private long _workingSet64;
        private long _privateMemorySize64;
        private double _cpuUsage;

        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public ProcessPriorityClass Priority { get; set; }
        public DateTime StartTime { get; set; }
        public int ThreadCount { get; set; }
        public int HandleCount { get; set; }

        public long WorkingSet64
        {
            get => _workingSet64;
            set => SetProperty(ref _workingSet64, value);
        }

        public long PrivateMemorySize64
        {
            get => _privateMemorySize64;
            set => SetProperty(ref _privateMemorySize64, value);
        }

        public double CpuUsage
        {
            get => _cpuUsage;
            set => SetProperty(ref _cpuUsage, value);
        }

        public string WorkingSetFormatted => FormatBytes(WorkingSet64);
        public string PrivateMemoryFormatted => FormatBytes(PrivateMemorySize64);

        public bool IsTracked
        {
            get => _isTracked;
            set
            {
                if (SetProperty(ref _isTracked, value))
                {
                    if (value && !_trackingStartTime.HasValue)
                        TrackingStartTime = DateTime.Now;
                    else if (!value)
                        TrackingStartTime = null;
                    OnPropertyChanged(nameof(TooltipText));
                }
            }
        }

        public DateTime? TrackingStartTime
        {
            get => _trackingStartTime;
            set => SetProperty(ref _trackingStartTime, value);
        }

        public string TooltipText
        {
            get
            {
                if (IsTracked && TrackingStartTime.HasValue)
                    return $"Proces: {Name} (PID: {Id})\nŚledzony od: {TrackingStartTime:HH:mm:ss}\nCzas śledzenia: {DateTime.Now - TrackingStartTime:hh\\:mm\\:ss}";
                return $"Proces: {Name} (PID: {Id})\nNie śledzony";
            }
        }

        public ObservableCollection<ThreadInfoModel> Threads { get; set; } = new();
        public ObservableCollection<ModuleInfoModel> Modules { get; set; } = new();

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

        public ProcessInfoModel Clone()
        {
            return new ProcessInfoModel
            {
                Id = this.Id,
                Name = this.Name,
                FileName = this.FileName,
                Priority = this.Priority,
                StartTime = this.StartTime,
                ThreadCount = this.ThreadCount,
                HandleCount = this.HandleCount,
                WorkingSet64 = this.WorkingSet64,
                PrivateMemorySize64 = this.PrivateMemorySize64,
                CpuUsage = this.CpuUsage,
                IsTracked = this.IsTracked,
                TrackingStartTime = this.TrackingStartTime
            };
        }
    }
}
