using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using WindowsCareToolkit.Core.Storage;

namespace WindowsCareToolkit.App
{
    internal sealed partial class MainWindow
    {
        private static void ShowFiles(ListView list, IEnumerable<DiskFile> files)
        {
            ReplaceRows(list, files.Select(file => new ListViewItem(new[] { FormatBytes(file.Bytes), file.Path }) { Tag = file }));
        }

        private static void ReplaceRows(ListView list, IEnumerable<ListViewItem> items)
        {
            var rows = items.ToArray();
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
                using (var dialog = new SaveFileDialog { Filter = "Таблица CSV (*.csv)|*.csv", FileName = "WindowsCareToolkit.csv", OverwritePrompt = true })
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
}
