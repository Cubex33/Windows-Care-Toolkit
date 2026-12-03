using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace WindowsCareToolkit.App
{
    internal sealed partial class MainWindow : Form
    {
        private static readonly Color Ink = Color.FromArgb(24, 37, 55);
        private static readonly Color Muted = Color.FromArgb(72, 89, 111);
        private static readonly Color Accent = Color.FromArgb(13, 99, 92);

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
            Text = "Windows Care Toolkit";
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
            menu.Controls.Add(new Label { Text = "Windows Care\nToolkit", ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 19),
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
    }
}
