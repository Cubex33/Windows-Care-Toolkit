using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace WindowsCareToolkit.Core.SystemInfo
{
    internal sealed class StartupEntry
    {
        public string Name;
        public string Source;
        public string Command;
    }

    internal sealed class StartupSnapshot
    {
        public List<StartupEntry> Entries;
        public int UnavailableSources;
    }

    internal static class StartupInventory
    {
        public static StartupSnapshot Read()
        {
            var entries = new List<StartupEntry>();
            int unavailable = 0;
            unavailable += TryRead(() => ReadFolder(entries, Environment.SpecialFolder.Startup, "Папка пользователя"));
            unavailable += TryRead(() => ReadFolder(entries, Environment.SpecialFolder.CommonStartup, "Общая папка"));
            unavailable += TryRead(() => ReadRegistry(entries, RegistryHive.CurrentUser, RegistryView.Default, "Пользователь"));
            unavailable += TryRead(() => ReadRegistry(entries, RegistryHive.LocalMachine, RegistryView.Default,
                Environment.Is64BitOperatingSystem ? "Компьютер · 64 бит" : "Компьютер"));
            if (Environment.Is64BitOperatingSystem)
                unavailable += TryRead(() => ReadRegistry(entries, RegistryHive.LocalMachine, RegistryView.Registry32, "Компьютер · 32 бита"));
            return new StartupSnapshot
            {
                Entries = entries.OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).ToList(),
                UnavailableSources = unavailable
            };
        }

        private static int TryRead(Action read)
        {
            try
            {
                read();
                return 0;
            }
            catch (Exception error) when (WindowsCareToolkit.Core.Storage.FileSystemChecks.IsIoError(error))
            {
                return 1;
            }
        }

        private static void ReadFolder(List<StartupEntry> entries, Environment.SpecialFolder location, string source)
        {
            string folder = Environment.GetFolderPath(location);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;

            foreach (string path in Directory.EnumerateFiles(folder))
            {
                if (string.Equals(Path.GetFileName(path), "desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                entries.Add(new StartupEntry { Name = Path.GetFileNameWithoutExtension(path), Source = source, Command = path });
            }
        }

        private static void ReadRegistry(List<StartupEntry> entries, RegistryHive hive, RegistryView view, string source)
        {
            using (var root = RegistryKey.OpenBaseKey(hive, view))
            {
                foreach (string kind in new[] { "Run", "RunOnce" })
                {
                    using (var key = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\" + kind))
                    {
                        if (key == null) continue;
                        foreach (string name in key.GetValueNames())
                        {
                            string command = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                            if (!string.IsNullOrWhiteSpace(command))
                                entries.Add(new StartupEntry { Name = name, Source = source + " · " + kind, Command = command });
                        }
                    }
                }
            }
        }
    }
}
