using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class StartupEntry
{
    public string Name;
    public string Source;
    public string Command;
}

internal static class StartupInventory
{
    public static List<StartupEntry> Read()
    {
        var entries = new List<StartupEntry>();
        ReadFolder(entries, Environment.SpecialFolder.Startup, "Папка пользователя");
        ReadFolder(entries, Environment.SpecialFolder.CommonStartup, "Общая папка");
        ReadRegistry(entries, RegistryHive.CurrentUser, RegistryView.Default, "Пользователь");
        ReadRegistry(entries, RegistryHive.LocalMachine, RegistryView.Default, Environment.Is64BitOperatingSystem ? "Компьютер · 64 бит" : "Компьютер");
        if (Environment.Is64BitOperatingSystem)
            ReadRegistry(entries, RegistryHive.LocalMachine, RegistryView.Registry32, "Компьютер · 32 бита");
        return entries.OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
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

internal sealed partial class MainWindow
{
    private void BuildStartup()
    {
        FlowLayoutPanel actions;
        Label status;
        var list = MakeList(false, "Источник", "Запись автозапуска");
        AddPage("Автозапуск", "Записи из папок автозапуска и разделов реестра Run и RunOnce. Для управления откройте Диспетчер задач.", list, out actions, out status);
        var refresh = MakeButton("Проверить");
        var copy = MakeButton("Копировать команду", false);
        var manage = MakeButton("Диспетчер задач", false);
        actions.Controls.AddRange(new Control[] { refresh, copy, manage, MakeExportButton(list) });
        copy.Enabled = false;
        status.Text = "Выберите запись после проверки, чтобы увидеть её команду.";
        list.SelectedIndexChanged += delegate
        {
            copy.Enabled = list.SelectedItems.Count > 0;
            if (copy.Enabled) status.Text = ((StartupEntry)list.SelectedItems[0].Tag).Command;
        };
        copy.Click += delegate
        {
            if (list.SelectedItems.Count == 0) return;
            try { Clipboard.SetText(((StartupEntry)list.SelectedItems[0].Tag).Command); }
            catch (System.Runtime.InteropServices.ExternalException) { status.Text = "Буфер обмена занят. Повторите попытку."; }
        };
        manage.Click += delegate { LaunchWindowsTool("Taskmgr.exe", "", status); };
        refresh.Click += async delegate
        {
            refresh.Enabled = false;
            status.Text = "Чтение записей автозапуска…";
            try
            {
                var entries = await Task.Run(() => StartupInventory.Read());
                list.BeginUpdate();
                try
                {
                    list.Items.Clear();
                    foreach (var entry in entries)
                        list.Items.Add(new ListViewItem(new[] { entry.Source, entry.Name + "  ·  " + entry.Command }) { Tag = entry, ToolTipText = entry.Command });
                }
                finally { list.EndUpdate(); }
                status.Text = string.Format("Найдено записей: {0:N0}", entries.Count);
            }
            catch (Exception error) { status.Text = error.Message; }
            finally { refresh.Enabled = true; }
        };
        list.ShowItemToolTips = true;
    }

    private sealed class WindowsTool
    {
        public readonly string Name;
        public readonly string Purpose;
        public readonly string Executable;
        public readonly string Arguments;

        public WindowsTool(string name, string purpose, string executable, string arguments = "")
        {
            Name = name;
            Purpose = purpose;
            Executable = executable;
            Arguments = arguments;
        }
    }

    private void BuildWindowsTools()
    {
        var tools = new[]
        {
            new WindowsTool("Диспетчер задач", "Процессы, производительность и управление автозагрузкой", "Taskmgr.exe"),
            new WindowsTool("Монитор ресурсов", "Загрузка процессора, памяти, диска и сети", "resmon.exe"),
            new WindowsTool("Управление дисками", "Просмотр дисков, разделов и букв томов", "mmc.exe", "diskmgmt.msc"),
            new WindowsTool("Просмотр событий", "Системные события, предупреждения и ошибки Windows", "mmc.exe", "eventvwr.msc"),
            new WindowsTool("Диспетчер устройств", "Подключённое оборудование и драйверы", "mmc.exe", "devmgmt.msc"),
            new WindowsTool("Сведения о системе", "Комплектующие, версия Windows и конфигурация", "msinfo32.exe"),
            new WindowsTool("Установленные программы", "Классический список программ и их удаление", "control.exe", "appwiz.cpl")
        };
        FlowLayoutPanel actions;
        Label status;
        var list = MakeList(false, "Инструмент", "Назначение");
        AddPage("Инструменты Windows", "Выберите инструмент и нажмите «Открыть» или дважды щёлкните по строке.", list, out actions, out status);
        list.Resize += delegate
        {
            list.Columns[0].Width = 230;
            list.Columns[1].Width = Math.Max(150, list.ClientSize.Width - 255);
        };
        foreach (var tool in tools)
            list.Items.Add(new ListViewItem(new[] { tool.Name, tool.Purpose }) { Tag = tool });
        var open = MakeButton("Открыть");
        open.Enabled = false;
        actions.Controls.Add(open);
        list.SelectedIndexChanged += delegate { open.Enabled = list.SelectedItems.Count > 0; };
        EventHandler launch = delegate
        {
            if (list.SelectedItems.Count == 0) return;
            var tool = (WindowsTool)list.SelectedItems[0].Tag;
            LaunchWindowsTool(tool.Executable, tool.Arguments, status);
        };
        open.Click += launch;
        list.ItemActivate += launch;
    }

    private static void LaunchWindowsTool(string executable, string arguments, Label status)
    {
        try
        {
            string system = Environment.SystemDirectory;
            string file = Path.Combine(system, executable);
            var settings = new ProcessStartInfo(file, arguments) { WorkingDirectory = system, UseShellExecute = true };
            using (Process.Start(settings)) { }
            status.Text = "Команда запуска отправлена.";
        }
        catch (Exception error) { status.Text = error.Message; }
    }
}
