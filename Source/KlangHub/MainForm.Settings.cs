using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KlangHub.Comfort;
using KlangHub.Look;
using KlangHub.UserControls;

namespace KlangHub
{
    public partial class MainForm
    {
        private readonly List<(Control Control, Func<string> Text)> settingsTexts = new();
        private readonly List<(Panel Holder, ComfortPart Part)> comfortHolders = new();

        private CardPanel[] BuildSettingsCards()
        {
            sourceList = new SourceList { Name = "sourceList" };
            sourceList.Picked += PickSource;

            txtReceiverAppId = new DarkTextBox { MaxLength = 32 };
            txtReceiverAppId.TextChanged += (s, e) => Communication.CastReceiver.AppId = txtReceiverAppId.Text;
            chkReadFileTags = NowPlayingToggle("chkReadFileTags", Properties.Strings.Check_ReadFileTags_Text);
            chkReadWindowsNowPlaying = NowPlayingToggle("chkReadWindowsNowPlaying", Properties.Strings.Check_ReadWindowsNowPlaying_Text);

            return new[]
            {
                Card("cardSource", Glyph.Note, () => Properties.Strings.Label_RecordingDevice_Text,
                    sourceList, Holder(ComfortPart.Source)),
                Card("cardSound", Glyph.Volume, () => Properties.Strings.Section_Sound_Text,
                    Fields((lblStreamFormat, WrapField(cmbStreamFormat)), (lblBufferInSeconds, WrapField(cmbBufferInSeconds))), Line(),
                    Row(chkConvertMultiChannelToStereo), Line(), Row(chkAutoMute)),
                Card("cardRooms", Glyph.Rooms, () => Properties.Strings.Tab_Main_Text,
                    Row(chkAutoStartLastUsed), Line(), Row(chkAutoStart), Line(), Row(chkAutoRestart), Line(),
                    Fields((lblFilterDevices, WrapField(cmbFilterDevices)), (lblIpAddressUsed, WrapField(cmbIP4AddressUsed))),
                    Line(), Holder(ComfortPart.Rooms)),
                Card("cardTelevision", Glyph.Television, () => Properties.Strings.Section_Tv_Text,
                    Row(chkReadFileTags), Line(), Row(chkReadWindowsNowPlaying), Line(),
                    Fields((TextLabel(() => Properties.Strings.Label_NowPlayingFile_Text), NowPlayingFileField())),
                    Hint("lblNowPlayingHint", () => Properties.Strings.Label_NowPlayingHint_Text),
                    Fields((lblStreamTitle, WrapField(txtStreamTitle)),
                           (TextLabel(() => Properties.Strings.Label_ReceiverAppId_Text), WrapField(txtReceiverAppId))),
                    Hint("lblReceiverHint", () => Properties.Strings.Label_ReceiverAppIdHint_Text)),
                Card("cardControl", Glyph.Settings, () => Properties.Strings.Section_Control_Text,
                    Fields((lblLanguage, WrapField(cmbLanguage))), Line(),
                    Row(chkStartApplicationWhenWindowsStarts), Line(), Row(chkShowWindowOnStart), Line(), Row(chkMinimizeToTray), Line(),
                    Row(chkHook), Line(), Row(chkLogDeviceCommunication), Row(chkShowLagControl), Row(chkDarkMode), Line(),
                    Holder(ComfortPart.Phone)),
            };
        }

        private CardPanel Card(string name, Glyph glyph, Func<string> caption, params Control[] content)
        {
            var card = new CardPanel
            {
                Name = name,
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = SectionPadding,
                Caption = caption(),
                Glyph = glyph,
            };
            foreach (var part in content.Reverse())
                card.Controls.Add(part);
            settingsTexts.Add((card, caption));
            return card;
        }

        private static Control Line() => new HairLine();

        private ToggleSwitch Row(ToggleSwitch toggle)
        {
            toggle.Parent?.Controls.Remove(toggle);
            toggle.Dock = DockStyle.Top;
            toggle.AutoSize = false;
            toggle.Height = Ui.Px(this, toggle.Hint.Length > 0 ? 66 : 54);
            toggle.Margin = Padding.Empty;
            return toggle;
        }

        private TableLayoutPanel Fields(params (Label Label, Control Field)[] rows)
        {
            var grid = SettingsGrid();
            foreach (var (label, field) in rows)
                AddField(grid, label, field);
            return grid;
        }

        private Label TextLabel(Func<string> text)
        {
            var label = new Label { Text = text(), UseMnemonic = false };
            settingsTexts.Add((label, text));
            return label;
        }

        private Control Hint(string name, Func<string> text)
        {
            var hint = HintBelow(text(), name);
            settingsTexts.Add((hint, text));
            return hint;
        }

        private Panel NowPlayingFileField()
        {
            txtNowPlayingFile = new DarkTextBox { MaxLength = 260 };
            txtNowPlayingFile.TextChanged += (s, e) => applicationLogic?.ApplyNowPlayingOptions();

            var browse = new PillButton { Text = Properties.Strings.Button_BrowseNowPlaying_Text, Dock = DockStyle.Right, Width = Ui.Px(this, 126) };
            browse.Click += (s, e) => BrowseForNowPlayingFile();
            settingsTexts.Add((browse, () => Properties.Strings.Button_BrowseNowPlaying_Text));

            var row = new Panel { BackColor = Color.Transparent, Margin = Padding.Empty, Tag = "backdrop" };
            var well = WrapField(txtNowPlayingFile);
            well.Dock = DockStyle.Fill;
            well.Margin = Padding.Empty;
            row.Controls.Add(well);
            row.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Ui.Px(this, 10), BackColor = Color.Transparent, Tag = "backdrop" });
            row.Controls.Add(browse);
            return row;
        }

        private Panel Holder(ComfortPart part)
        {
            var holder = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Margin = Padding.Empty,
                Tag = "backdrop",
            };
            comfortHolders.Add((holder, part));
            return holder;
        }

        private bool SettingsAreShown => Visible && navRail?.SelectedPage == tabPageOptions;

        private void WatchOutputs()
        {
            if (captureEngine != null)
                captureEngine.WatchOutputsClosely = SettingsAreShown && WindowState != FormWindowState.Minimized;
        }

        private void FillSettingsPage(bool afresh = false)
        {
            WatchOutputs();
            foreach (var (holder, part) in comfortHolders)
            {
                if (holder.Controls.Count > 0 && (afresh || !SettingsAreShown))
                    holder.Controls[0].Dispose();
                if (!SettingsAreShown || holder.Controls.Count > 0 || applicationLogic?.CreateComfortPanel(part) is not { } panel)
                    continue;

                panel.Dock = DockStyle.Top;
                holder.Controls.Add(panel);
            }
        }

        private void RefreshSettingsTexts()
        {
            foreach (var (control, text) in settingsTexts)
            {
                if (control is CardPanel card)
                {
                    card.Caption = text();
                    card.Invalidate();
                }
                else
                {
                    control.Text = text();
                }
            }
            if (chkReadFileTags != null) chkReadFileTags.Text = Properties.Strings.Check_ReadFileTags_Text;
            if (chkReadWindowsNowPlaying != null) chkReadWindowsNowPlaying.Text = Properties.Strings.Check_ReadWindowsNowPlaying_Text;
            sourceList?.Invalidate();
            FillSettingsPage(afresh: true);
        }
    }
}
