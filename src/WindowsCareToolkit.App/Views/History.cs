using System;
using System.Windows.Forms;

namespace WindowsCareToolkit.App
{
    internal sealed partial class MainWindow
    {
        private readonly ListView history = MakeList(false, "Время", "Операция");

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
    }
}
