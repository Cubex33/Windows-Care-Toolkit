using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace WindowsCareToolkit.Core.Storage
{
    internal sealed class DuplicateGroup
    {
        public readonly List<DiskFile> Files = new List<DiskFile>();
    }

    internal sealed class DuplicateResult
    {
        public readonly List<DuplicateGroup> Groups = new List<DuplicateGroup>();
        public int Skipped;
    }

    internal static class DuplicateScanner
    {
        public static DuplicateResult Find(string root, long minimumBytes, CancellationToken cancellation, IProgress<string> progress)
        {
            var folders = new Stack<string>();
            var sizes = new Dictionary<long, List<DiskFile>>();
            var result = new DuplicateResult();
            if (!FileSystemChecks.HasPlainParents(root))
                throw new IOException("Выберите обычную папку на диске без символических ссылок.");

            folders.Push(root);
            int examined = 0;
            while (folders.Count > 0)
            {
                cancellation.ThrowIfCancellationRequested();
                string folder = folders.Pop();
                try
                {
                    if (!FileSystemChecks.HasPlainParents(folder)) continue;
                    foreach (string path in Directory.EnumerateFileSystemEntries(folder))
                    {
                        cancellation.ThrowIfCancellationRequested();
                        try
                        {
                            var attributes = File.GetAttributes(path);
                            if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                            if ((attributes & FileAttributes.Directory) != 0)
                            {
                                folders.Push(path);
                                continue;
                            }
                            examined++;
                            if (examined % 2500 == 0) progress.Report(string.Format("Проверено имён файлов: {0:N0}", examined));
                            var file = new FileInfo(path);
                            long size = file.Length;
                            if (size < minimumBytes) continue;
                            List<DiskFile> sameSize;
                            if (!sizes.TryGetValue(size, out sameSize))
                                sizes.Add(size, sameSize = new List<DiskFile>());
                            sameSize.Add(new DiskFile { Path = file.FullName, Bytes = size, LastWriteUtc = file.LastWriteTimeUtc });
                        }
                        catch (Exception error) { if (!FileSystemChecks.IsIoError(error)) throw; result.Skipped++; }
                    }
                }
                catch (Exception error) { if (!FileSystemChecks.IsIoError(error)) throw; result.Skipped++; }
            }

            int hashed = 0;
            int candidates = sizes.Values.Where(group => group.Count > 1).Sum(group => group.Count);
            progress.Report(string.Format("Сравнение содержимого: 0 из {0:N0}", candidates));
            byte[] buffer = new byte[256 * 1024];
            using (var sha = SHA256.Create())
            {
                foreach (var sameSize in sizes.Values.Where(group => group.Count > 1))
                {
                    var hashes = new Dictionary<string, DuplicateGroup>();
                    foreach (var file in sameSize)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        try
                        {
                            var info = new FileInfo(file.Path);
                            if (!FileSystemChecks.HasPlainParents(info.DirectoryName) || (info.Attributes & FileAttributes.ReparsePoint) != 0 ||
                                info.Length != file.Bytes || info.LastWriteTimeUtc != file.LastWriteUtc)
                            {
                                result.Skipped++;
                                continue;
                            }

                            sha.Initialize();
                            using (var stream = new FileStream(file.Path, FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length, FileOptions.SequentialScan))
                            {
                                info.Refresh();
                                if (stream.Length != file.Bytes || info.LastWriteTimeUtc != file.LastWriteUtc)
                                {
                                    result.Skipped++;
                                    continue;
                                }

                                int read;
                                while ((read = stream.Read(buffer, 0, buffer.Length)) != 0)
                                {
                                    cancellation.ThrowIfCancellationRequested();
                                    sha.TransformBlock(buffer, 0, read, null, 0);
                                }
                                sha.TransformFinalBlock(buffer, 0, 0);
                                string hash = Convert.ToBase64String(sha.Hash);
                                DuplicateGroup group;
                                if (!hashes.TryGetValue(hash, out group))
                                    hashes.Add(hash, group = new DuplicateGroup());
                                group.Files.Add(file);
                            }
                        }
                        catch (Exception error) { if (!FileSystemChecks.IsIoError(error)) throw; result.Skipped++; }
                        finally
                        {
                            hashed++;
                            if (hashed % 50 == 0) progress.Report(string.Format("Сравнение содержимого: {0:N0} из {1:N0}", hashed, candidates));
                        }
                    }
                    result.Groups.AddRange(hashes.Values.Where(group => group.Files.Count > 1));
                }
            }
            return result;
        }
    }
}
