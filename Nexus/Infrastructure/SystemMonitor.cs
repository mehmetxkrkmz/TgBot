using System;
using System.Diagnostics;
using System.Threading;
using System.Timers;
using Nexus.Shared;
using Timer = System.Timers.Timer;

namespace Nexus.Infrastructure;

/// <summary>
/// System monitoring using PerformanceCounter
/// </summary>
public class SystemMonitor : IDisposable
{
    private readonly PerformanceCounter _cpuCounter;
    private readonly PerformanceCounter _memoryCounter;
    private readonly PerformanceCounter _diskCounter;
    private readonly Timer _timer;
    private readonly Action<SystemStats> _onStatsUpdated;
    private bool _disposed;

    public SystemMonitor(Action<SystemStats> onStatsUpdated, int checkIntervalMs = 30000)
    {
        _onStatsUpdated = onStatsUpdated;

        // CPU Counter
        _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");

        // Memory Counter
        _memoryCounter = new PerformanceCounter("Memory", "Available MBytes");

        // Disk Counter (C: drive)
        _diskCounter = new PerformanceCounter("LogicalDisk", "% Free Space", "C:");

        // Set up timer for periodic updates
        _timer = new Timer(checkIntervalMs);
        _timer.Elapsed += OnTimerElapsed;
        _timer.AutoReset = true;
        _timer.Start();
    }

    private void OnTimerElapsed(object? sender, ElapsedEventArgs e)
    {
        try
        {
            UpdateStats();
        }
        catch (Exception ex)
        {
            // Performance counters may fail in some contexts
            Console.WriteLine($"Monitoring error: {ex.Message}");
        }
    }

    private void UpdateStats()
    {
        try
        {
            // CPU usage
            float cpuUsage = _cpuCounter.NextValue();
            Thread.Sleep(100); // Small delay for accurate reading
            cpuUsage = _cpuCounter.NextValue();

            // Memory - calculate used percentage
            long totalPhysicalMem = 0;
            long availPhysicalMem = (long)_memoryCounter.NextValue();

            // Try to get total memory
            try
            {
                using var totalMemCounter = new PerformanceCounter("Memory", "Total Physical Memory");
                totalPhysicalMem = (long)totalMemCounter.NextValue();
            }
            catch { }

            long usedMem = totalPhysicalMem - availPhysicalMem;
            float memUsage = totalPhysicalMem > 0
                ? (float)(usedMem / (double)totalPhysicalMem) * 100
                : 0;

            // Disk usage (free space percentage)
            float diskFree = _diskCounter.NextValue();
            float diskUsage = 100 - diskFree;

            // Create stats object
            var stats = new SystemStats
            {
                CpuUsage = cpuUsage,
                MemoryUsage = memUsage,
                DiskUsage = diskUsage,
                Timestamp = DateTime.UtcNow
            };

            _onStatsUpdated(stats);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Stats update error: {ex.Message}");
        }
    }

    public SystemStats GetCurrentStats()
    {
        try
        {
            float cpuUsage = _cpuCounter.NextValue();
            Thread.Sleep(100);
            cpuUsage = _cpuCounter.NextValue();

            long totalPhysicalMem = 0;
            long availPhysicalMem = (long)_memoryCounter.NextValue();

            try
            {
                using var totalMemCounter = new PerformanceCounter("Memory", "Total Physical Memory");
                totalPhysicalMem = (long)totalMemCounter.NextValue();
            }
            catch { }

            long usedMem = totalPhysicalMem - availPhysicalMem;
            float memUsage = totalPhysicalMem > 0
                ? (float)(usedMem / (double)totalPhysicalMem) * 100
                : 0;

            float diskFree = _diskCounter.NextValue();
            float diskUsage = 100 - diskFree;

            return new SystemStats
            {
                CpuUsage = cpuUsage,
                MemoryUsage = memUsage,
                DiskUsage = diskUsage,
                Timestamp = DateTime.UtcNow
            };
        }
        catch
        {
            return new SystemStats();
        }
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                _timer?.Dispose();
                _cpuCounter?.Dispose();
                _memoryCounter?.Dispose();
                _diskCounter?.Dispose();
            }
            _disposed = true;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// System statistics data class
/// </summary>
public class SystemStats
{
    public double CpuUsage { get; set; }
    public double MemoryUsage { get; set; }
    public double DiskUsage { get; set; }
    public DateTime Timestamp { get; set; }

    public SystemStats()
    {
        CpuUsage = 0;
        MemoryUsage = 0;
        DiskUsage = 0;
        Timestamp = DateTime.UtcNow;
    }
}
