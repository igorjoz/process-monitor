using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using process_monitor.Models;

namespace process_monitor.Services
{
    /// <summary>
    /// Service for retrieving information about system processes
    /// </summary>
    public class ProcessService
    {
        /// <summary>
        /// Gets a list of all processes in the system
        /// </summary>
        public List<ProcessInfoModel> GetAllProcesses()
        {
            var processes = new List<ProcessInfoModel>();
            
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    var processInfo = new ProcessInfoModel
                    {
                        Id = process.Id,
                        Name = process.ProcessName,
                        WorkingSet64 = process.WorkingSet64,
                        PrivateMemorySize64 = process.PrivateMemorySize64,
                        ThreadCount = process.Threads.Count,
                        HandleCount = process.HandleCount
                    };

                    try
                    {
                        processInfo.Priority = process.PriorityClass;
                    }
                    catch
                    {
                        processInfo.Priority = ProcessPriorityClass.Normal;
                    }

                    try
                    {
                        processInfo.StartTime = process.StartTime;
                    }
                    catch
                    {
                        processInfo.StartTime = DateTime.MinValue;
                    }

                    try
                    {
                        processInfo.FileName = process.MainModule?.FileName ?? string.Empty;
                    }
                    catch
                    {
                        processInfo.FileName = string.Empty;
                    }

                    processes.Add(processInfo);
                }
                catch
                {
                    // Ignore processes we don't have access to
                }
                finally
                {
                    process.Dispose();
                }
            }

            return processes.OrderBy(p => p.Name).ToList();
        }

        /// <summary>
        /// Gets detailed process information including threads and modules
        /// </summary>
        public ProcessInfoModel? GetProcessDetails(int processId)
        {
            try
            {
                var process = Process.GetProcessById(processId);
                
                var processInfo = new ProcessInfoModel
                {
                    Id = process.Id,
                    Name = process.ProcessName,
                    WorkingSet64 = process.WorkingSet64,
                    PrivateMemorySize64 = process.PrivateMemorySize64,
                    ThreadCount = process.Threads.Count,
                    HandleCount = process.HandleCount
                };

                try { processInfo.Priority = process.PriorityClass; } catch { }
                try { processInfo.StartTime = process.StartTime; } catch { }
                try { processInfo.FileName = process.MainModule?.FileName ?? string.Empty; } catch { }

                // Get thread information
                try
                {
                    foreach (ProcessThread thread in process.Threads)
                    {
                        try
                        {
                            processInfo.Threads.Add(new ThreadInfoModel
                            {
                                Id = thread.Id,
                                State = thread.ThreadState.ToString(),
                                Priority = thread.PriorityLevel.ToString(),
                                TotalProcessorTime = thread.TotalProcessorTime,
                                StartTime = thread.StartTime
                            });
                        }
                        catch
                        {
                            processInfo.Threads.Add(new ThreadInfoModel
                            {
                                Id = thread.Id,
                                State = "Niedostępny",
                                Priority = "Niedostępny"
                            });
                        }
                    }
                }
                catch { }

                // Get module information
                try
                {
                    foreach (ProcessModule module in process.Modules)
                    {
                        try
                        {
                            processInfo.Modules.Add(new ModuleInfoModel
                            {
                                Name = module.ModuleName,
                                FileName = module.FileName,
                                MemorySize = module.ModuleMemorySize
                            });
                        }
                        catch { }
                    }
                }
                catch { }

                process.Dispose();
                return processInfo;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Changes a process priority
        /// </summary>
        public bool SetProcessPriority(int processId, ProcessPriorityClass priority)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                process.PriorityClass = priority;
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Kills a process
        /// </summary>
        public bool KillProcess(int processId)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                process.Kill();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Gets current process memory usage
        /// </summary>
        public (long workingSet, long privateMemory)? GetProcessMemory(int processId)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                return (process.WorkingSet64, process.PrivateMemorySize64);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Checks whether a process exists
        /// </summary>
        public bool IsProcessRunning(int processId)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                return !process.HasExited;
            }
            catch
            {
                return false;
            }
        }
    }
}
