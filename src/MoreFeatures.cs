using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualBasic.Devices;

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
        if (!Scanner.HasPlainParents(root))
            throw new IOException("Выберите обычную папку на диске без символических ссылок.");

        folders.Push(root);
        int examined = 0;
        while (folders.Count > 0)
        {
            cancellation.ThrowIfCancellationRequested();
            string folder = folders.Pop();
            try
            {
                if (!Scanner.HasPlainParents(folder)) continue;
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
                    catch (Exception error) { if (!Scanner.IsIoError(error)) throw; result.Skipped++; }
                }
            }
            catch (Exception error) { if (!Scanner.IsIoError(error)) throw; result.Skipped++; }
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
                        if (!Scanner.HasPlainParents(info.DirectoryName) || (info.Attributes & FileAttributes.ReparsePoint) != 0 ||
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
                    catch (Exception error) { if (!Scanner.IsIoError(error)) throw; result.Skipped++; }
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

internal sealed partial class MainWindow
{
    private readonly ListView history = MakeList(false, "Время", "Операция");
    private CancellationTokenSource duplicateScan;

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
                var snapshot = await Task.Run(() =>
                {
                    var memory = new ComputerInfo();
                    long total = (long)memory.TotalPhysicalMemory;
                    long available = (long)memory.AvailablePhysicalMemory;
                    var rows = new List<ListViewItem>();
                    long freeTotal = 0;
                    foreach (var drive in DriveInfo.GetDrives().Where(item => item.DriveType == DriveType.Fixed))
                    {
                        try
                        {
                            if (!drive.IsReady) continue;
                            long size = drive.TotalSize;
                            long free = drive.TotalFreeSpace;
                            freeTotal += free;
                            string detail = string.Format("{0} свободно из {1} · занято {2:P0} · {3}",
                                FormatBytes(free), FormatBytes(size), size == 0 ? 0 : (size - free) / (double)size, drive.DriveFormat);
                            rows.Add(new ListViewItem(new[] { drive.Name, detail }) { Tag = drive.RootDirectory.FullName });
                        }
                        catch (Exception error) { if (!Scanner.IsIoError(error)) throw; }
                    }
                    return Tuple.Create(total, available, rows, freeTotal);
                });
                memoryValue.Text = snapshot.Item1 == 0 ? "—" : ((snapshot.Item1 - snapshot.Item2) / (double)snapshot.Item1).ToString("P0");
                storageValue.Text = FormatBytes(snapshot.Item4);
                drives.Items.Clear();
                drives.Items.AddRange(snapshot.Item3.ToArray());
                status.Text = string.Format("ОЗУ · занято {0} из {1} · свободно {2}", FormatBytes(snapshot.Item1 - snapshot.Item2),
                    FormatBytes(snapshot.Item1), FormatBytes(snapshot.Item2));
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

    private void BuildHistory()
    {
        FlowLayoutPanel actions;
        Label status;
        AddPage("Журнал", "Завершённые операции текущего сеанса. Сохраните журнал в CSV, чтобы оставить копию.", history, out actions, out status);
        actions.Controls.Add(MakeExportButton(history));
    }

    private void AddHistory(string description)
    {
        history.Items.Insert(0, new ListViewItem(new[] { DateTime.Now.ToString("HH:mm:ss"), description }));
        if (history.Items.Count > 500) history.Items.RemoveAt(500);
    }

    private string ChooseFolder()
    {
        using (var picker = new FolderBrowserDialog { Description = "Выберите папку или диск", ShowNewFolderButton = false })
            return picker.ShowDialog(this) == DialogResult.OK ? picker.SelectedPath : null;
    }

    private void EnableOpening(ListView list, Button button, Label status)
    {
        list.SelectedIndexChanged += delegate { button.Enabled = list.SelectedItems.Count > 0; };
        button.Click += delegate
        {
            if (list.SelectedItems.Count == 0) return;
            try { Process.Start((string)list.SelectedItems[0].Tag); }
            catch (Exception error) { status.Text = error.Message; }
        };
    }

    private Button MakeExportButton(ListView list)
    {
        var export = MakeButton("Сохранить CSV", false);
        export.Click += delegate
        {
            if (list.Items.Count == 0)
            {
                MessageBox.Show(this, "Сначала получите результаты.", "Экспорт");
                return;
            }
            using (var dialog = new SaveFileDialog { Filter = "Таблица CSV (*.csv)|*.csv", FileName = "Poryadok.csv", OverwritePrompt = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (var writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(true)))
                    {
                        bool groups = list.Groups.Count > 0;
                        var columns = list.Columns.Cast<ColumnHeader>().Select(column => CsvValue(column.Text));
                        writer.WriteLine((groups ? CsvValue("Группа") + ";" : "") + string.Join(";", columns));
                        foreach (ListViewItem row in list.Items)
                        {
                            var values = row.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(cell => CsvValue(cell.Text));
                            writer.WriteLine((groups ? CsvValue(row.Group == null ? "" : (row.Group.ListView.Groups.IndexOf(row.Group) + 1).ToString()) + ";" : "")
                                + string.Join(";", values));
                        }
                    }
                }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Ошибка экспорта"); }
            }
        };
        return export;
    }

    private static string CsvValue(string value)
    {
        string significant = value.TrimStart();
        if (significant.Length > 0 && "=+-@".IndexOf(significant[0]) >= 0)
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

