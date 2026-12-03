using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsCareToolkit.Core.Storage;

namespace WindowsCareToolkit.App
{
    internal sealed partial class MainWindow
    {
        private CancellationTokenSource duplicateScan;

        private void BuildDuplicates()
        {
            FlowLayoutPanel actions;
            Label status;
            var list = MakeList(false, "Размер файла", "Путь");
            AddPage("Дубликаты", "Сравнение файлов от 1 МиБ по размеру и SHA-256. Дубликаты показаны группами для ручного разбора.", list, out actions, out status);
            var scan = MakeButton("Найти дубликаты");
            var cancel = MakeButton("Остановить", false);
            var open = MakeButton("Открыть папку", false);
            cancel.Enabled = open.Enabled = false;
            actions.Controls.AddRange(new Control[] { scan, cancel, open, MakeExportButton(list) });
            EnableOpening(list, open, status);
            cancel.Click += delegate { if (duplicateScan != null) duplicateScan.Cancel(); };
            scan.Click += async delegate
            {
                string root = ChooseFolder();
                if (root == null) return;
                scan.Enabled = false;
                cancel.Enabled = true;
                list.Items.Clear();
                list.Groups.Clear();
                status.Text = "Поиск файлов…";
                using (var source = new CancellationTokenSource())
                {
                    duplicateScan = source;
                    var progress = new Progress<string>(message =>
                    {
                        if (duplicateScan == source && !IsDisposed) status.Text = message;
                    });
                    try
                    {
                        var result = await Task.Run(() => DuplicateScanner.Find(root, 1024L * 1024, source.Token, progress));
                        list.BeginUpdate();
                        try
                        {
                            foreach (var group in result.Groups.OrderByDescending(item => item.Files[0].Bytes * (item.Files.Count - 1L)))
                            {
                                var heading = new ListViewGroup(string.Format("{0} · совпадений: {1}", FormatBytes(group.Files[0].Bytes), group.Files.Count));
                                list.Groups.Add(heading);
                                foreach (var file in group.Files.OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase))
                                    list.Items.Add(new ListViewItem(new[] { FormatBytes(file.Bytes), file.Path }, heading) { Tag = Path.GetDirectoryName(file.Path) });
                            }
                        }
                        finally { list.EndUpdate(); }
                        status.Text = string.Format("Групп совпадений: {0:N0} · файлов в группах: {1:N0} · ошибок чтения или изменённых файлов: {2:N0}",
                            result.Groups.Count, list.Items.Count, result.Skipped);
                        AddHistory("Дубликаты · " + root + " · " + status.Text);
                    }
                    catch (OperationCanceledException) { status.Text = "Поиск остановлен."; }
                    catch (Exception error) { status.Text = error.Message; }
                    finally
                    {
                        duplicateScan = null;
                        scan.Enabled = true;
                        cancel.Enabled = false;
                    }
                }
            };
        }
    }
}
