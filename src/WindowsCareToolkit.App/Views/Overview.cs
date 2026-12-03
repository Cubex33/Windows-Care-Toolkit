using System;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsCareToolkit.Core.SystemInfo;

namespace WindowsCareToolkit.App
{
    internal sealed partial class MainWindow
    {
        private void BuildOverview()
        {
            FlowLayoutPanel actions;
            Label status;
            var drives = MakeList(false, "Том", "Использование");
            var layout = AddPage("Обзор", "Состояние оперативной памяти и свободное место на локальных накопителях.", drives, out actions, out status);
            var cards = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 3, Margin = Padding.Empty };
            for (int index = 0; index < 3; index++)
                cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            Label memoryValue, storageValue, systemValue;
            cards.Controls.Add(MetricCard("Загрузка ОЗУ", out memoryValue), 0, 0);
            cards.Controls.Add(MetricCard("Свободно на дисках", out storageValue), 1, 0);
            cards.Controls.Add(MetricCard("Логические процессоры", out systemValue), 2, 0);
            systemValue.Text = Environment.ProcessorCount.ToString("N0");
            var metrics = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = Padding.Empty };
            metrics.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
            metrics.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
            layout.Controls.Remove(status);
            metrics.Controls.Add(cards, 0, 0);
            metrics.Controls.Add(status, 0, 1);
            layout.Controls.Add(metrics, 0, 3);
            layout.RowStyles[3].Height = 117;
            var refresh = MakeButton("Обновить обзор");
            var open = MakeButton("Открыть диск", false);
            var export = MakeExportButton(drives);
            open.Enabled = false;
            actions.Controls.AddRange(new Control[] { refresh, open, export });
            EnableOpening(drives, open, status);

            refresh.Click += async delegate
            {
                refresh.Enabled = false;
                status.Text = "Сбор данных…";
                try
                {
                    var snapshot = await Task.Run(() => new { Memory = SystemMonitor.ReadMemory(), Volumes = SystemMonitor.ReadFixedVolumes() });
                    var memory = snapshot.Memory;
                    memoryValue.Text = memory.TotalBytes == 0 ? "—" : (memory.UsedBytes / (double)memory.TotalBytes).ToString("P0");
                    storageValue.Text = FormatBytes(snapshot.Volumes.Sum(volume => volume.FreeBytes));
                    var rows = snapshot.Volumes.Select(volume =>
                    {
                        long size = volume.CapacityBytes;
                        long free = volume.FreeBytes;
                        string detail = string.Format("{0} свободно из {1} · занято {2:P0} · {3}", FormatBytes(free),
                            FormatBytes(size), size == 0 ? 0 : (size - free) / (double)size, volume.Format);
                        return new ListViewItem(new[] { volume.Path, detail }) { Tag = volume.Path };
                    });
                    ReplaceRows(drives, rows);
                    status.Text = string.Format("ОЗУ · занято {0} из {1} · свободно {2}", FormatBytes(memory.UsedBytes),
                        FormatBytes(memory.TotalBytes), FormatBytes(memory.AvailableBytes));
                }
                catch (Exception error) { status.Text = error.Message; }
                finally { refresh.Enabled = true; }
            };
            Shown += delegate { refresh.PerformClick(); };
        }

        private static Control MetricCard(string title, out Label value)
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 0, 9, 5),
                Padding = new Padding(13, 8, 10, 7) };
            var caption = new Label { Dock = DockStyle.Top, Text = title, ForeColor = Muted, Height = 21, AutoEllipsis = true };
            value = new Label { Dock = DockStyle.Fill, Text = "—", ForeColor = Accent, TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI Semibold", 20), AutoEllipsis = true };
            card.Controls.Add(value);
            card.Controls.Add(caption);
            return card;
        }
    }
}
