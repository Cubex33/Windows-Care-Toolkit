using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace WindowsCareToolkit.App
{
    internal sealed partial class MainWindow
    {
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
}
