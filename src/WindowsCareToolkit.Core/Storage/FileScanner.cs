using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace WindowsCareToolkit.Core.Storage
{
    internal static class FileScanner
    {

        public static ScanResult FindCleanupCandidates(string root, int ageDays)
        {
            return ScanFiles(root, true, ageDays, 0, CancellationToken.None);
        }

        public static ScanResult FindLargestFiles(string root, long minimumBytes, CancellationToken cancellation)
        {
            return ScanFiles(root, false, 0, minimumBytes, cancellation);
        }

        private static ScanResult ScanFiles(string root, bool tempOnly, int ageDays, long minimumBytes, CancellationToken cancellation)
        {
            var result = new ScanResult();
            if (!FileSystemChecks.HasPlainParents(root))
                throw new IOException("Выберите обычную папку на диске без символических ссылок.");

            var directories = new Stack<string>();
            directories.Push(root);
            var cutoff = DateTime.UtcNow.AddDays(-ageDays);
            while (directories.Count > 0)
            {
                cancellation.ThrowIfCancellationRequested();
                var directory = directories.Pop();
                try
                {
                    if (!FileSystemChecks.HasPlainParents(directory)) continue;
                    foreach (var path in Directory.EnumerateFileSystemEntries(directory))
                    {
                        cancellation.ThrowIfCancellationRequested();
                        try
                        {
                            var attributes = File.GetAttributes(path);
                            if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                            if ((attributes & FileAttributes.Directory) != 0)
                            {
                                directories.Push(path);
                                continue;
                            }

                            var file = new FileInfo(path);
                            if (tempOnly && file.LastWriteTimeUtc >= cutoff) continue;
                            long length = file.Length;
                            if (!tempOnly && length < minimumBytes) continue;
                            result.Count++;
                            result.Bytes += length;
                            var entry = new DiskFile { Path = file.FullName, Bytes = length, LastWriteUtc = file.LastWriteTimeUtc };
                            if (tempOnly)
                                result.Files.Add(entry);
                            else
                            {
                                int index = result.Files.FindIndex(item => item.Bytes < length);
                                if (index >= 0) result.Files.Insert(index, entry);
                                else if (result.Files.Count < 100) result.Files.Add(entry);
                                if (result.Files.Count > 100) result.Files.RemoveAt(100);
                            }
                        }
                        catch (Exception error) { if (!FileSystemChecks.IsIoError(error)) throw; result.Skipped++; }
                    }
                }
                catch (Exception error) { if (!FileSystemChecks.IsIoError(error)) throw; result.Skipped++; }
            }
            return result;
        }

        public static ScanResult CleanFiles(string root, IEnumerable<DiskFile> files, int ageDays)
        {
            var report = new ScanResult();
            string prefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var cutoff = DateTime.UtcNow.AddDays(-ageDays);
            foreach (var entry in files)
            {
                try
                {
                    var file = new FileInfo(entry.Path);
                    if (!file.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                        !FileSystemChecks.HasPlainParents(file.DirectoryName) ||
                        (file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0 ||
                        file.LastWriteTimeUtc >= cutoff || file.LastWriteTimeUtc != entry.LastWriteUtc || file.Length != entry.Bytes)
                    {
                        report.Skipped++;
                        continue;
                    }
                    file.Delete();
                    report.Count++;
                    report.Bytes += entry.Bytes;
                }
                catch (Exception error) { if (!FileSystemChecks.IsIoError(error)) throw; report.Skipped++; }
            }
            return report;
        }
    }
}
