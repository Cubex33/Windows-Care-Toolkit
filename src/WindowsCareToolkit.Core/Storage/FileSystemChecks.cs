using System;
using System.IO;

namespace WindowsCareToolkit.Core.Storage
{
    internal static class FileSystemChecks
    {
        public static bool IsIoError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is System.Security.SecurityException;
        }

        public static bool HasPlainParents(string path)
        {
            for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
                if ((dir.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                    return false;
            return true;
        }
    }
}
