using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsCareToolkit.Core.SystemInfo;

namespace WindowsCareToolkit.App
{
    internal sealed partial class MainWindow
    {
        private void BuildMemory()
        {
            FlowLayoutPanel actions;
            Label status;
            var list = MakeList(false, "ОЗУ", "Процесс");
            AddPage("Оперативная память", "Текущее использование ОЗУ и рабочие наборы процессов. Общие страницы могут учитываться в нескольких процессах.", list, out actions, out status);
            var refresh = MakeButton("Обновить данные");
            var live = new CheckBox { Text = "Автообновление (5 с)", AutoSize = true, Margin = new Padding(4, 8, 14, 0) };
            var timer = new Timer { Interval = 5000 };
            actions.Controls.AddRange(new Control[] { refresh, live, MakeExportButton(list) });
            live.CheckedChanged += delegate
            {
                timer.Enabled = live.Checked;
                if (live.Checked) refresh.PerformClick();
            };
            timer.Tick += delegate { if (activePage == "Оперативная память") refresh.PerformClick(); };
            FormClosed += delegate { timer.Dispose(); };
            status.Text = "Нажмите «Обновить данные» для снимка.";
            refresh.Click += async delegate
            {
                refresh.Enabled = false;
                status.Text = "Чтение данных…";
                try
                {
                    var snapshot = await Task.Run(() => new { Memory = SystemMonitor.ReadMemory(), Processes = SystemMonitor.ReadProcesses() });
                    var processes = snapshot.Processes.OrderByDescending(process => process.WorkingSetBytes).Select(process =>
                        new ListViewItem(new[] { FormatBytes(process.WorkingSetBytes), process.Name + " · PID " + process.Id }));
                    ReplaceRows(list, processes);
                    var memory = snapshot.Memory;
                    status.Text = string.Format("Занято {0} из {1} ({2:P0}) · доступно {3}", FormatBytes(memory.UsedBytes),
                        FormatBytes(memory.TotalBytes), memory.TotalBytes == 0 ? 0 : memory.UsedBytes / (double)memory.TotalBytes, FormatBytes(memory.AvailableBytes));
                }
                catch (Exception error) { status.Text = error.Message; }
                finally { refresh.Enabled = true; }
            };
        }
    }
}
