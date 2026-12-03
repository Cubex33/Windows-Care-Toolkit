using System;
using System.Windows.Forms;

namespace WindowsCareToolkit.App
{
    internal sealed class DetailsListView : ListView
    {
        public DetailsListView(string firstHeading, string secondHeading, int firstWidth)
        {
            DoubleBuffered = true;
            View = View.Details;
            Columns.Add(firstHeading, firstWidth);
            Columns.Add(secondHeading, 430);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateSecondColumn();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateSecondColumn();
        }

        private void UpdateSecondColumn()
        {
            if (!IsHandleCreated || Columns.Count < 2) return;

            // The outer width stays constant when the native list toggles a scrollbar.
            int reserved = SystemInformation.VerticalScrollBarWidth + 2 * SystemInformation.BorderSize.Width + 4;
            int width = Math.Max(40, Width - Columns[0].Width - reserved);
            if (Columns[1].Width != width) Columns[1].Width = width;
        }
    }
}
