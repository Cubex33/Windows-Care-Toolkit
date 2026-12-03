using System;
using System.Collections.Generic;

namespace WindowsCareToolkit.Core.Storage
{
    internal sealed class DiskFile
    {
        public string Path;
        public DateTime LastWriteUtc;
        public long Bytes;
    }

    internal sealed class ScanResult
    {
        public readonly List<DiskFile> Files = new List<DiskFile>();
        public int Skipped;
        public long Bytes;
        public int Count;
    }
}
