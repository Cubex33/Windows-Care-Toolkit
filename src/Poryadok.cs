using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualBasic.Devices;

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

internal static class Scanner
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

    public static ScanResult Scan(string root, bool tempOnly)
    {
        return ScanFiles(root, tempOnly, 7);
    }

    public static ScanResult ScanFiles(string root, bool tempOnly, int ageDays,
        long minimumBytes = 10L * 1024 * 1024, System.Threading.CancellationToken cancellation = default(System.Threading.CancellationToken))
    {
        var result = new ScanResult();
        if (!HasPlainParents(root))
            throw new IOException("Выберите обычную папку на диске без символических ссылок.");

        var directories = new Stack<string>();
        directories.Push(root);
        var cutoff = DateTime.UtcNow.AddDays(-ageDays);
        while (directories.Count > 0)
        {
            cancellation.ThrowIfCancellationRequested();
            var directory = directories.Pop();
            try
            {
                if (!HasPlainParents(directory)) continue;
                foreach (var path in Directory.EnumerateFileSystemEntries(directory))
                {
                    cancellation.ThrowIfCancellationRequested();
                    try
                    {
                        var attributes = File.GetAttributes(path);
                        if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                        if ((attributes & FileAttributes.Directory) != 0)
                        {
                            directories.Push(path);
                            continue;
                        }

                        var file = new FileInfo(path);
                        if (tempOnly && file.LastWriteTimeUtc >= cutoff) continue;
                        long length = file.Length;
                        if (!tempOnly && length < minimumBytes) continue;
                        result.Count++;
                        result.Bytes += length;
                        var entry = new DiskFile { Path = file.FullName, Bytes = length, LastWriteUtc = file.LastWriteTimeUtc };
                        if (tempOnly)
                            result.Files.Add(entry);
                        else
                        {
                            int index = result.Files.FindIndex(item => item.Bytes < length);
                            if (index >= 0) result.Files.Insert(index, entry);
                            else if (result.Files.Count < 100) result.Files.Add(entry);
                            if (result.Files.Count > 100) result.Files.RemoveAt(100);
                        }
                    }
                    catch (Exception error) { if (!IsIoError(error)) throw; result.Skipped++; }
                }
            }
            catch (Exception error) { if (!IsIoError(error)) throw; result.Skipped++; }
        }
        return result;
    }

    public static ScanResult Clean(string root, IEnumerable<DiskFile> files)
    {
        return CleanFiles(root, files, 7);
    }

    public static ScanResult CleanFiles(string root, IEnumerable<DiskFile> files, int ageDays)
    {
        var report = new ScanResult();
        string prefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var cutoff = DateTime.UtcNow.AddDays(-ageDays);
        foreach (var entry in files)
        {
            try
            {
                var file = new FileInfo(entry.Path);
                if (!file.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                    !HasPlainParents(file.DirectoryName) ||
                    (file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0 ||
                    file.LastWriteTimeUtc >= cutoff || file.LastWriteTimeUtc != entry.LastWriteUtc || file.Length != entry.Bytes)
                {
                    report.Skipped++;
                    continue;
                }
                file.Delete();
                report.Count++;
                report.Bytes += entry.Bytes;
            }
            catch (Exception error) { if (!IsIoError(error)) throw; report.Skipped++; }
        }
        return report;
    }
}

internal sealed partial class MainWindow : Form
{
    private static readonly Color Ink = Color.FromArgb(24, 37, 55);
    private static readonly Color Muted = Color.FromArgb(72, 89, 111);
    private static readonly Color Accent = Color.FromArgb(13, 99, 92);
    private readonly string tempRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp");
    private ScanResult tempResult;
    private readonly Button clean = MakeButton("Удалить отмеченные", false);
    private readonly ListView tempList = MakeList(true, "Размер", "Путь");
    private static readonly Color Canvas = Color.FromArgb(244, 247, 251);
    private static readonly Color Rail = Color.FromArgb(19, 33, 51);
    private readonly Panel pageHost = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Canvas };
    private readonly FlowLayoutPanel navigation = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false,
        FlowDirection = FlowDirection.TopDown, AutoScroll = true, Padding = new Padding(12, 8, 12, 8) };
    private readonly Dictionary<string, Panel> pages = new Dictionary<string, Panel>();
    private readonly Dictionary<string, Button> navigationButtons = new Dictionary<string, Button>();
    private string activePage;

    public MainWindow()
    {
        Text = "Порядок для Windows";
        AutoScaleMode = AutoScaleMode.Dpi;
        Size = new Size(1210, 770);
        MinimumSize = new Size(1060, 620);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        BackColor = Canvas;
        ForeColor = Ink;

        var frame = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 2, Margin = Padding.Empty };
        frame.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224));
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var menu = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = Padding.Empty, BackColor = Rail };
        menu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        menu.RowStyles.Add(new RowStyle(SizeType.Absolute, 89));
        menu.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        menu.Controls.Add(new Label { Text = "Порядок", ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 23),
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(21, 0, 0, 0) }, 0, 0);
        menu.Controls.Add(navigation, 0, 1);
        frame.Controls.Add(menu, 0, 0);
        frame.Controls.Add(pageHost, 1, 0);
        Controls.Add(frame);

        BuildOverview();
        BuildCleanup();
        BuildMemory();
        BuildDisk();
        BuildDuplicates();
        BuildStartup();
        BuildWindowsTools();
        BuildHistory();
        ShowPage("Обзор");
    }

    private void ShowPage(string name)
    {
        if (activePage == name) return;
        pageHost.SuspendLayout();
        try
        {
            if (activePage != null)
            {
                pages[activePage].Hide();
                navigationButtons[activePage].BackColor = Rail;
                navigationButtons[activePage].ForeColor = Color.FromArgb(203, 217, 231);
            }
            activePage = name;
            pages[name].Show();
            pages[name].BringToFront();
            navigationButtons[name].BackColor = Color.FromArgb(37, 71, 88);
            navigationButtons[name].ForeColor = Color.White;
        }
        finally { pageHost.ResumeLayout(); }
    }

    private static Button MakeButton(string title, bool primary = true)
    {
        var button = new Button { Text = title, AutoSize = true, Height = 36, Padding = new Padding(10, 0, 10, 0),
            FlatStyle = FlatStyle.Flat, BackColor = primary ? Accent : Color.FromArgb(235, 241, 246),
            ForeColor = primary ? Color.White : Ink, Cursor = Cursors.Hand, Margin = new Padding(0, 0, 8, 0) };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private static ListView MakeList(bool checks, string value, string description)
    {
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = checks,
            ForeColor = Ink, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Margin = Padding.Empty, HideSelection = false };
        list.Columns.Add(value, 132);
        list.Columns.Add(description, 430);
        list.Resize += delegate { list.Columns[1].Width = Math.Max(150, list.ClientSize.Width - 157); };
        return list;
    }

    private TableLayoutPanel AddPage(string name, string help, Control list, out FlowLayoutPanel actions, out Label status)
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Canvas, Padding = new Padding(27, 18, 27, 24), Visible = false };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false, AutoScroll = true };
        status = new Label { Dock = DockStyle.Fill, ForeColor = Muted, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        layout.Controls.Add(new Label { Text = name, Dock = DockStyle.Fill, ForeColor = Ink,
            Font = new Font("Segoe UI Semibold", 24), TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty }, 0, 0);
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = help, ForeColor = Muted, Margin = new Padding(2, 3, 0, 0) }, 0, 1);
        layout.Controls.Add(actions, 0, 2);
        layout.Controls.Add(status, 0, 3);
        layout.Controls.Add(list, 0, 4);
        page.Controls.Add(layout);
        pageHost.Controls.Add(page);
        pages.Add(name, page);
        var link = new Button { Text = name, AccessibleName = name, Width = 198, Height = 43, TextAlign = ContentAlignment.MiddleLeft,
            FlatStyle = FlatStyle.Flat, BackColor = Rail, ForeColor = Color.FromArgb(203, 217, 231),
            Padding = new Padding(12, 0, 0, 0), Margin = new Padding(0, 0, 0, 4), Cursor = Cursors.Hand };
        link.FlatAppearance.BorderSize = 0;
        link.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 65, 84);
        link.Click += delegate { ShowPage(name); };
        navigationButtons.Add(name, link);
        navigation.Controls.Add(link);
        return layout;
    }

    private void BuildCleanup()
    {
        FlowLayoutPanel actions;
        Label status;
        AddPage("Очистка", "Выберите область и минимальный возраст файлов в днях. Отметьте файлы после сканирования.", tempList, out actions, out status);
        var scan = MakeButton("Найти файлы");
        var all = MakeButton("Выбрать все", false);
        all.Enabled = clean.Enabled = false;
        var area = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(0, 4, 8, 0) };
        area.Items.AddRange(new object[] { "Временные файлы", "Кэш DirectX", "Дампы сбоев" });
        var local = Path.GetDirectoryName(tempRoot);
        string[] roots = { tempRoot, Path.Combine(local, "D3DSCache"), Path.Combine(local, "CrashDumps") };
        var age = new NumericUpDown { Minimum = 1, Maximum = 365, Value = 7, Width = 58, Margin = new Padding(0, 4, 8, 0),
            AccessibleName = "Минимальный возраст файлов в днях" };
        actions.Controls.AddRange(new Control[] { area, age, scan, all, clean });
        area.SelectedIndex = 0;
        int scannedAge = 7;
        string scannedRoot = tempRoot;
        EventHandler reset = delegate
        {
            tempResult = null;
            tempList.Items.Clear();
            all.Enabled = clean.Enabled = false;
            status.Text = roots[area.SelectedIndex];
        };
        area.SelectedIndexChanged += reset;
        age.ValueChanged += reset;
        status.Text = tempRoot;
        all.Click += delegate
        {
            bool check = tempList.CheckedItems.Count != tempList.Items.Count;
            tempList.BeginUpdate();
            try { foreach (ListViewItem item in tempList.Items) item.Checked = check; }
            finally { tempList.EndUpdate(); }
        };
        tempList.ItemCheck += delegate(object sender, ItemCheckEventArgs change)
        {
            if (IsHandleCreated && scan.Enabled && tempResult != null)
                clean.Enabled = tempList.CheckedItems.Count + (change.NewValue == CheckState.Checked ? 1 : -1) > 0;
        };
        scan.Click += async delegate
        {
            scan.Enabled = all.Enabled = clean.Enabled = area.Enabled = age.Enabled = false;
            scannedRoot = roots[area.SelectedIndex];
            scannedAge = (int)age.Value;
            tempResult = null;
            tempList.Items.Clear();
            status.Text = "Сканирование…";
            try
            {
                if (!Directory.Exists(scannedRoot))
                {
                    status.Text = "Папка отсутствует или недоступна. " + scannedRoot;
                    return;
                }
                tempResult = await Task.Run(() => Scanner.ScanFiles(scannedRoot, true, scannedAge));
                ShowFiles(tempList, tempResult.Files.OrderByDescending(file => file.Bytes));
                status.Text = string.Format("Найдено {0:N0} · {1} · ошибок доступа или чтения: {2:N0}", tempResult.Count, FormatBytes(tempResult.Bytes), tempResult.Skipped);
                all.Enabled = tempList.Items.Count > 0;
                AddHistory("Поиск файлов · " + scannedRoot + " · " + status.Text);
            }
            catch (Exception error) { status.Text = error.Message; }
            finally { scan.Enabled = area.Enabled = age.Enabled = true; }
        };
        clean.Click += async delegate
        {
            var selected = tempList.CheckedItems.Cast<ListViewItem>().Select(item => (DiskFile)item.Tag).ToArray();
            if (selected.Length == 0) return;
            string message = string.Format("Удалить {0:N0} отмеченных файлов общим размером {1}? Файлы будут удалены без корзины.",
                selected.Length, FormatBytes(selected.Sum(file => file.Bytes)));
            if (MessageBox.Show(this, message, "Подтверждение удаления", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            scan.Enabled = all.Enabled = clean.Enabled = tempList.Enabled = area.Enabled = age.Enabled = false;
            status.Text = "Удаление…";
            try
            {
                var result = await Task.Run(() => Scanner.CleanFiles(scannedRoot, selected, scannedAge));
                status.Text = string.Format("Удалено {0:N0} · {1} · пропущено {2:N0}. Запустите поиск для обновления списка.",
                    result.Count, FormatBytes(result.Bytes), result.Skipped);
                AddHistory("Очистка · " + scannedRoot + " · " + status.Text);
            }
            catch (Exception error) { status.Text = error.Message; }
            finally
            {
                tempResult = null;
                tempList.Items.Clear();
                scan.Enabled = tempList.Enabled = area.Enabled = age.Enabled = true;
            }
        };
    }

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
                var snapshot = await Task.Run(() =>
                {
                    var info = new ComputerInfo();
                    ulong total = info.TotalPhysicalMemory;
                    ulong available = Math.Min(total, info.AvailablePhysicalMemory);
                    var rows = new List<DiskFile>();
                    foreach (var process in Process.GetProcesses())
                    {
                        using (process)
                        {
                            try
                            {
                                rows.Add(new DiskFile { Bytes = process.WorkingSet64, Path = process.ProcessName + " · PID " + process.Id });
                            }
                            catch (InvalidOperationException) { }
                            catch (System.ComponentModel.Win32Exception) { }
                        }
                    }
                    return Tuple.Create(total, available, rows);
                });
                ShowFiles(list, snapshot.Item3.OrderByDescending(file => file.Bytes));
                long used = (long)(snapshot.Item1 - snapshot.Item2);
                status.Text = string.Format("Занято {0} из {1} ({2:P0}) · доступно {3}", FormatBytes(used),
                    FormatBytes((long)snapshot.Item1), snapshot.Item1 == 0 ? 0 : used / (double)snapshot.Item1, FormatBytes((long)snapshot.Item2));
            }
            catch (Exception error) { status.Text = error.Message; }
            finally { refresh.Enabled = true; }
        };
    }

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
                var result = await Task.Run(() => Scanner.ScanFiles(root, false, 0, minimumBytes, source.Token));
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

    private static void ShowFiles(ListView list, IEnumerable<DiskFile> files)
    {
        var rows = files.Select(file => new ListViewItem(new[] { FormatBytes(file.Bytes), file.Path }) { Tag = file }).ToArray();
        list.BeginUpdate();
        try { list.Items.Clear(); list.Items.AddRange(rows); }
        finally { list.EndUpdate(); }
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = { "Б", "КиБ", "МиБ", "ГиБ", "ТиБ" };
        double size = bytes;
        int unit = 0;
        while (size >= 1024 && unit < units.Length - 1) { size /= 1024; unit++; }
        return size.ToString(unit == 0 ? "N0" : "N1", CultureInfo.GetCultureInfo("ru-RU")) + " " + units[unit];
    }

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainWindow());
    }
}





