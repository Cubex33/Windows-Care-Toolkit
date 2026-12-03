using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsCareToolkit.Core.SystemInfo;

namespace WindowsCareToolkit.App
{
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
            manage.Click += async delegate
            {
                manage.Enabled = false;
                try { await LaunchWindowsToolAsync("Taskmgr.exe", "", status); }
                finally { if (!manage.IsDisposed) manage.Enabled = true; }
            };
            refresh.Click += async delegate
            {
                refresh.Enabled = false;
                status.Text = "Чтение записей автозапуска…";
                try
                {
                    var snapshot = await Task.Run(() => StartupInventory.Read());
                    list.BeginUpdate();
                    try
                    {
                        list.Items.Clear();
                        foreach (var entry in snapshot.Entries)
                            list.Items.Add(new ListViewItem(new[] { entry.Source, entry.Name + "  ·  " + entry.Command }) { Tag = entry, ToolTipText = entry.Command });
                    }
                    finally { list.EndUpdate(); }
                    status.Text = string.Format("Найдено записей: {0:N0} · недоступных источников: {1:N0}", snapshot.Entries.Count, snapshot.UnavailableSources);
                }
                catch (Exception error) { status.Text = error.Message; }
                finally { refresh.Enabled = true; }
            };
            list.ShowItemToolTips = true;
        }
    }
}
