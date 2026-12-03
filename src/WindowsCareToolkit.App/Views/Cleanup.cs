using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsCareToolkit.Core.Storage;

namespace WindowsCareToolkit.App
{
    internal sealed partial class MainWindow
    {
        private readonly string tempRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp");
        private ScanResult tempResult;
        private readonly Button clean = MakeButton("Удалить отмеченные", false);
        private readonly ListView tempList = MakeList(true, "Размер", "Путь");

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
                    tempResult = await Task.Run(() => FileScanner.FindCleanupCandidates(scannedRoot, scannedAge));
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
                    var result = await Task.Run(() => FileScanner.CleanFiles(scannedRoot, selected, scannedAge));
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
    }
}
