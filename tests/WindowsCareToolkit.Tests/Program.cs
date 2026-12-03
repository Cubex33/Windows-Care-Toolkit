using System;
using System.IO;
using System.Linq;
using System.Threading;
using WindowsCareToolkit.Core.Storage;
using WindowsCareToolkit.Core.SystemInfo;

internal sealed class ScannerChecks : IProgress<string>
{
    public void Report(string status) { }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
    }

    public static void Main()
    {
        string root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "check-v2-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        try
        {
            var data = new byte[1024 * 1024];
            string first = Path.Combine(root, "original.bin");
            string second = Path.Combine(root, "copy.bin");
            string different = Path.Combine(root, "different.bin");
            File.WriteAllBytes(first, data);
            File.WriteAllBytes(second, data);
            data[data.Length - 1] = 42;
            File.WriteAllBytes(different, data);
            File.SetLastWriteTimeUtc(first, DateTime.UtcNow.AddDays(-3));

            Require(FileScanner.FindCleanupCandidates(root, 1).Count == 1, "Custom age should find a three-day-old file");
            Require(FileScanner.FindCleanupCandidates(root, 7).Count == 0, "Longer age should exclude the same file");
            Require(FileScanner.FindLargestFiles(root, data.Length, CancellationToken.None).Count == 3, "Disk threshold should include files at the limit");
            Require(FileScanner.FindLargestFiles(root, data.Length + 1, CancellationToken.None).Count == 0, "Disk threshold should exclude smaller files");

            var progress = new ScannerChecks();
            var duplicates = DuplicateScanner.Find(root, data.Length, CancellationToken.None, progress);
            Require(duplicates.Groups.Count == 1 && duplicates.Groups[0].Files.Count == 2, "Expected one group with two files");
            Require(duplicates.Groups[0].Files.All(file => file.Path != different), "Files with equal sizes but different contents must not match");
            Require(duplicates.Skipped == 0, "Fixture scan should not skip entries");
            var cancelled = new CancellationToken(true);
            try
            {
                DuplicateScanner.Find(root, data.Length, cancelled, progress);
                throw new Exception("Duplicate scan ignored cancellation");
            }
            catch (OperationCanceledException) { }
            try
            {
                FileScanner.FindLargestFiles(root, data.Length, cancelled);
                throw new Exception("Disk scan ignored cancellation");
            }
            catch (OperationCanceledException) { }
            var preview = FileScanner.FindCleanupCandidates(root, 1);
            File.SetLastWriteTimeUtc(first, DateTime.UtcNow.AddDays(-2));
            var changed = FileScanner.CleanFiles(root, preview.Files, 1);
            Require(changed.Count == 0 && changed.Skipped == 1 && File.Exists(first), "Changed preview must be skipped");
            preview = FileScanner.FindCleanupCandidates(root, 1);
            var cleaned = FileScanner.CleanFiles(root, preview.Files, 1);
            Require(cleaned.Count == 1 && !File.Exists(first) && File.Exists(second) && File.Exists(different), "Cleanup must remove only the approved file");

            var memory = SystemMonitor.ReadMemory();
            Require(memory.TotalBytes > 0 && memory.AvailableBytes <= memory.TotalBytes, "Invalid RAM snapshot");
            Require(SystemMonitor.ReadProcesses().Count > 0, "Process inventory is empty");
            SystemMonitor.ReadFixedVolumes();
            Require(StartupInventory.Read().Entries != null, "Missing startup inventory");
            Console.WriteLine("PASS: cleanup safety, disk threshold, duplicate grouping, cancellation, memory and startup inventory");
        }
        finally { Directory.Delete(root, true); }
    }
}
