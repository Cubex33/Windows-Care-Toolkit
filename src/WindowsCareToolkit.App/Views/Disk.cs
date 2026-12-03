using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsCareToolkit.Core.Storage;

namespace WindowsCareToolkit.App
{
    internal sealed partial class MainWindow
    {
        private void BuildDisk()
        {
            FlowLayoutPanel actions;
            Label status;
            var list = MakeList(false, "Размер", "Путь");
            AddPage("Место на диске", "Выберите папку или диск. Будут показаны до 100 самых крупных файлов от заданного размера.", list, out actions, out status);
            var scan = MakeButton("Выбрать папку и сканировать");
            var open = MakeButton("Показать папку", false);
            var threshold = new ComboBox { Width = 115, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 4, 8, 0),
                AccessibleName = "Минимальный размер файла" };
            threshold.Items.AddRange(new object[] { "От 1 МиБ", "От 10 МиБ", "От 100 МиБ", "От 1 ГиБ" });
            threshold.SelectedIndex = 1;
            long[] sizesInMiB = { 1, 10, 100, 1024 };
            var cancel = MakeButton("Остановить", false);
            System.Threading.CancellationTokenSource currentScan = null;
            cancel.Enabled = false;
            cancel.Click += delegate { if (currentScan != null) currentScan.Cancel(); };
            actions.Controls.AddRange(new Control[] { threshold, scan, cancel, open, MakeExportButton(list) });
            open.Enabled = false;
            list.SelectedIndexChanged += delegate { open.Enabled = scan.Enabled && list.SelectedItems.Count > 0; };
            open.Click += delegate
            {
                if (list.SelectedItems.Count == 0) return;
                try { Process.Start(Path.GetDirectoryName(((DiskFile)list.SelectedItems[0].Tag).Path)); }
                catch (Exception error) { status.Text = error.Message; }
            };
            scan.Click += async delegate
            {
                string root = ChooseFolder();
                if (root == null) return;
                scan.Enabled = open.Enabled = threshold.Enabled = false;
                cancel.Enabled = true;
                long minimumBytes = sizesInMiB[threshold.SelectedIndex] * 1024 * 1024;
                var source = new System.Threading.CancellationTokenSource();
                currentScan = source;
                list.Items.Clear();
                status.Text = "Сканирование: " + root;
                try
                {
                    var result = await Task.Run(() => FileScanner.FindLargestFiles(root, minimumBytes, source.Token));
                    ShowFiles(list, result.Files);
                    status.Text = string.Format("Файлов от 10 МиБ: {0:N0} · {1} · ошибок доступа или чтения: {2:N0}",
                        result.Count, FormatBytes(result.Bytes), result.Skipped);
                    AddHistory("Место на диске · " + root + " · " + status.Text);
                }
                catch (OperationCanceledException) { status.Text = "Сканирование остановлено."; }
                catch (Exception error) { status.Text = error.Message; }
                finally
                {
                    currentScan = null;
                    source.Dispose();
                    cancel.Enabled = false;
                    scan.Enabled = threshold.Enabled = true;
                    open.Enabled = list.SelectedItems.Count > 0;
                }
            };
        }
    }
}
