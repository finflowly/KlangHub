using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;
using KlangHub.UserControls;

namespace KlangHub
{
    public partial class MainForm
    {
        private const int CardWide = 332;
        private const int CardMin = 300;
        private const int CardMax = 440;
        private const int CardHeight = 216;
        private const int CardGap = 14;

        private NowPlayingStage? stage;
        private NavRail? navRail;
        private SectionList? sectionList;
        private Label? lblSettingsTitle, lblLogTitle, lblComfortTitle;
        private Panel? tabPageComfort;
        private Comfort.ComfortPanel? comfortPanel;
        private System.Windows.Forms.Timer? waveTimer;

        private int RightInset => SystemInformation.VerticalScrollBarWidth + Ui.Px(this, CardGap);

        private Padding PagePadding => new(Ui.Px(this, 16), Ui.Px(this, 20), 0, Ui.Px(this, 16));

        private Padding SectionPadding => new(Ui.Px(this, 24), Ui.Px(this, 52), Ui.Px(this, 24), Ui.Px(this, 12));

        private void SetupStage()
        {
            MinimumSize = new Size(Ui.Px(this, 640), Ui.Px(this, 520));
            tabPageMain.Padding = PagePadding with { Bottom = 0 };
            stage = new NowPlayingStage { Name = "stage", Dock = DockStyle.Top };
            var holder = new Panel
            {
                Dock = DockStyle.Top,
                Padding = new Padding(0, 0, RightInset, Ui.Px(this, 20)),
                BackColor = Theme.Ink,
            };
            holder.Controls.Add(stage);
            void FitHolder()
            {
                int height = stage.Height + holder.Padding.Bottom;
                if (holder.Height != height) holder.Height = height;
            }
            stage.SizeChanged += (s, e) =>
            {
                FitHolder();
                if (IsHandleCreated) BeginInvoke(new Action(FitHolder));
            };
            stage.Host(pnlVolumeAllButtons);
            FitHolder();

            grpVolume.Visible = false;
            grpDevices.Visible = false;
            pnlDevices.Parent?.Controls.Remove(pnlDevices);
            pnlDevices.Dock = DockStyle.Fill;
            tabPageMain.Controls.Add(holder);
            tabPageMain.Controls.Add(pnlDevices);
            pnlDevices.BringToFront();

            RefreshRoomSummary();
            roomSummaryTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            roomSummaryTimer.Tick += (s, e) => { RefreshRoomSummary(); ShowMasterLevel(); };
            roomSummaryTimer.Start();

            waveTimer = new System.Windows.Forms.Timer { Interval = 90 };
            waveTimer.Tick += (s, e) => { AudioWave.Shared.Advance(); stage.StepWave(); };
            waveTimer.Start();
            Disposed += (s, e) => { roomSummaryTimer.Dispose(); waveTimer.Dispose(); };
        }

        private void ShowMasterLevel()
        {
            var volumes = pnlDevices.Controls.OfType<DeviceControl>().Select(d => d.VolumePercent).ToArray();
            if (volumes.Length > 0 && pnlVolumeAllButtons.Controls["masterVolume"] is MasterVolumeControl master)
                master.ShowLevel(RoomVolume.LevelOf(volumes) / 100f);
        }

        public void ShowNowPlaying(string? title, string? artist, byte[]? cover)
        {
            if (stage == null || IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => ShowNowPlaying(title, artist, cover)));
                return;
            }
            stage.SetTrack(title, artist, cover);
        }

        private void SetupNavRail()
        {
            if (tabControl == null || navRail != null) return;

            tabControl.BackColor = Theme.Ink;
            navRail = new NavRail { Name = "navRail" };
            navRail.AddPage(tabPageMain, Properties.Strings.Tab_Main_Text, Glyph.Rooms);
            navRail.AddPage(SetupComfortPage(), Properties.Strings.Comfort_Scenes_Text, Glyph.Scenes);
            navRail.AddPage(tabPageOptions, Properties.Strings.Tab_Options_Text, Glyph.Settings);
            navRail.AddPage(tabPageLog, Properties.Strings.Tab_Log_Text, Glyph.Log);
            navRail.SelectedPageChanged += (s, e) => FillLazyPages();
            Controls.Add(navRail);
            navRail.SetShown(tabPageLog, chkLogDeviceCommunication?.Checked ?? false);
        }

        private Panel SetupComfortPage()
        {
            tabPageComfort = new Panel { Name = "tabPageComfort", BackColor = Theme.Ink, Padding = PagePadding with { Bottom = 0 }, Visible = false };
            lblComfortTitle = PageTitle(Properties.Strings.Comfort_Title_Text);
            var header = new Panel { Dock = DockStyle.Top, Height = Ui.Px(this, 60), BackColor = Theme.Ink };
            header.Controls.Add(lblComfortTitle);
            tabPageComfort.Controls.Add(header);
            tabControl.Controls.Add(tabPageComfort);
            VisibleChanged += (s, e) => FillLazyPages();
            Resize += (s, e) => WatchOutputs();
            return tabPageComfort;
        }

        private void FillLazyPages()
        {
            FillComfortPage();
            FillSettingsPage();
        }

        private void FillComfortPage()
        {
            var wanted = Visible && navRail?.SelectedPage == tabPageComfort;
            if (wanted == (comfortPanel != null) || tabPageComfort == null)
                return;

            comfortPanel?.Dispose();
            comfortPanel = wanted ? applicationLogic?.CreateComfortPanel(Comfort.ComfortPart.Scenes) : null;
            if (comfortPanel == null)
                return;

            comfortPanel.Dock = DockStyle.Fill;
            tabPageComfort.Controls.Add(comfortPanel);
            comfortPanel.BringToFront();
        }

        public void ShowComfort()
        {
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Activate();
            navRail?.Select(tabPageComfort);
        }

        internal static (int Columns, int Width) GridFor(int available, int gap, int min, int max)
        {
            int columns = Math.Max(1, available / (min + gap));
            return (columns, Math.Clamp(available / columns - gap, Math.Min(min, Math.Max(1, available - gap)), max));
        }

        private bool fittingGrid;

        private void FitDeviceGrid()
        {
            if (fittingGrid || pnlDevices == null) return;
            fittingGrid = true;
            pnlDevices.SuspendLayout();
            try
            {
                int gap = Ui.Px(this, CardGap);
                int available = pnlDevices.Width - SystemInformation.VerticalScrollBarWidth;
                var (_, width) = GridFor(available, gap, Ui.Px(this, CardMin), Ui.Px(this, CardMax));

                foreach (Control c in pnlDevices.Controls)
                {
                    if (c is DeviceControl)
                    {
                        c.Margin = new Padding(0, 0, gap, gap);
                        c.Size = new Size(width, Ui.Px(this, CardHeight));
                    }
                    else if (c is RoomBarControl)
                    {
                        c.Margin = new Padding(0, 0, gap, Ui.Px(this, 8));
                        c.Width = Math.Max(Ui.Px(this, 280), available - gap);
                    }
                }
            }
            finally
            {
                pnlDevices.ResumeLayout(true);
                if (pnlDevices.HorizontalScroll.Visible)
                {
                    pnlDevices.AutoScroll = false;
                    pnlDevices.AutoScroll = true;
                }
                fittingGrid = false;
            }
        }

        private Label PageTitle(string text) => new()
        {
            Text = text,
            AutoSize = true,
            UseMnemonic = false,
            Font = Ui.Font(this, Face.Display, 28f),
            ForeColor = Theme.Ivory,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Tag = "keep-fg",
        };

        private Panel BuildSettingsHeader()
        {
            tabPageOptions.Padding = PagePadding with { Bottom = 0 };
            sectionList = new SectionList(settingsScroll!) { Name = "sectionList" };
            tabPageOptions.Controls.Add(sectionList);
            void FitList() => sectionList.Visible = tabPageOptions.Width >= Ui.Px(this, 860);
            tabPageOptions.Resize += (s, e) => FitList();
            FitList();

            lblSettingsTitle = PageTitle(Properties.Strings.Tab_Options_Text);
            var header = new Panel { Dock = DockStyle.Top, Height = Ui.Px(this, 60), BackColor = Theme.Ink };
            header.Controls.Add(lblSettingsTitle);
            return header;
        }

        private TableLayoutPanel SettingsGrid()
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            var field = new ColumnStyle(SizeType.Absolute, Ui.Px(this, 380));
            grid.ColumnStyles.Add(field);
            grid.Resize += (s, e) => field.Width = Math.Min(Ui.Px(this, 380), grid.Width * 0.6f);
            grid.CellPaint += (s, e) =>
            {
                if (e.Row > 0)
                    e.Graphics.DrawLine(Theme.PenLine, e.CellBounds.Left, e.CellBounds.Top, e.CellBounds.Right, e.CellBounds.Top);
            };
            return grid;
        }

        private Label HintBelow(string text, string name)
        {
            var font = Ui.Font(this, Face.Text, 13f);
            var hint = new Label
            {
                Name = name,
                Text = text,
                UseMnemonic = false,
                Dock = DockStyle.Top,
                AutoSize = false,
                Font = font,
                ForeColor = Theme.Slate,
                BackColor = Color.Transparent,
                Tag = "keep-fg",
            };
            void Fit() => hint.Height = Ui.WrappedHeight(text, font, hint.Width - Ui.Px(this, 12)) + Ui.Px(this, 14);
            hint.Resize += (s, e) => Fit();
            Fit();
            return hint;
        }

        private void SetupLogPage()
        {
            tabPageLog.Padding = PagePadding with { Right = Ui.Px(this, 24), Bottom = Ui.Px(this, 24) };

            lblLogTitle = PageTitle(Properties.Strings.Tab_Log_Text);
            lblPingPong.Parent?.Controls.Remove(lblPingPong);
            lblPingPong.Dock = DockStyle.None;
            lblPingPong.Location = new Point(Ui.Px(this, 2), Ui.Px(this, 42));
            lblPingPong.Font = Ui.Font(this, Face.Text, 13f);
            pnlPingPong.Visible = false;

            var header = new Panel { Dock = DockStyle.Top, Height = Ui.Px(this, 78), BackColor = Theme.Ink };
            pnlLogCopyToClipboard.Parent?.Controls.Remove(pnlLogCopyToClipboard);
            pnlLogCopyToClipboard.Dock = DockStyle.Right;
            pnlLogCopyToClipboard.WrapContents = false;
            btnClipboardCopy.Primary = true;
            foreach (var button in new[] { btnClipboardCopy, btnClearLog })
                button.Margin = new Padding(Ui.Px(this, 10), 0, 0, 0);
            header.Controls.Add(lblLogTitle);
            header.Controls.Add(lblPingPong);
            header.Controls.Add(pnlLogCopyToClipboard);

            var well = new FieldFrame { Dock = DockStyle.Fill, Radius = Theme.RadCard, Padding = new Padding(Ui.Px(this, 20), Ui.Px(this, 16), Ui.Px(this, 8), Ui.Px(this, 16)) };
            pnlLog.Controls.Remove(txtLog);
            txtLog.Dock = DockStyle.Fill;
            well.Controls.Add(txtLog);
            pnlLog.Controls.Add(well);
            tabPageLog.Controls.Add(header);
            DwmChrome.UseDarkScrollbars(txtLog);
        }
    }
}
