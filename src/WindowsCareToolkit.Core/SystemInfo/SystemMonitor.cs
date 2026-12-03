using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.VisualBasic.Devices;
using WindowsCareToolkit.Core.Storage;

namespace WindowsCareToolkit.Core.SystemInfo
{
    internal sealed class MemorySnapshot
    {
        public long TotalBytes;
        public long AvailableBytes;
        public long UsedBytes { get { return TotalBytes - AvailableBytes; } }
    }

    internal sealed class ProcessMemory
    {
        public string Name;
        public int Id;
        public long WorkingSetBytes;
    }

    internal sealed class VolumeSnapshot
    {
        public string Path;
        public string Format;
        public long CapacityBytes;
        public long FreeBytes;
    }

    internal static class SystemMonitor
    {
        public static MemorySnapshot ReadMemory()
        {
            var info = new ComputerInfo();
            ulong total = info.TotalPhysicalMemory;
            ulong available = Math.Min(total, info.AvailablePhysicalMemory);
            return new MemorySnapshot { TotalBytes = (long)total, AvailableBytes = (long)available };
        }

        public static List<ProcessMemory> ReadProcesses()
        {
            var rows = new List<ProcessMemory>();
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        rows.Add(new ProcessMemory { Name = process.ProcessName, Id = process.Id, WorkingSetBytes = process.WorkingSet64 });
                    }
                    catch (InvalidOperationException) { }
                    catch (Win32Exception) { }
                }
            }
            return rows;
        }

        public static List<VolumeSnapshot> ReadFixedVolumes()
        {
            var volumes = new List<VolumeSnapshot>();
            foreach (var drive in DriveInfo.GetDrives().Where(item => item.DriveType == DriveType.Fixed))
            {
                try
                {
                    if (!drive.IsReady) continue;
                    volumes.Add(new VolumeSnapshot {
                        Path = drive.RootDirectory.FullName, Format = drive.DriveFormat,
                        CapacityBytes = drive.TotalSize, FreeBytes = drive.TotalFreeSpace
                    });
                }
                catch (Exception error) { if (!FileSystemChecks.IsIoError(error)) throw; }
            }
            return volumes;
        }
    }
}
