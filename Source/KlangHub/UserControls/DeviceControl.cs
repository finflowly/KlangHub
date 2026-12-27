using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using KlangHub.Core.Casting;
using KlangHub.Application;
using KlangHub.Classes;
using KlangHub.Communication;
using KlangHub.Communication.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public partial class DeviceControl : UserControl
    {
        private readonly Func<IPlaybackSession> sessionAccessor;
        private readonly IPlaybackSession? session;
        private readonly CastDeviceDescriptor? descriptor;

        private PlaybackState state = PlaybackState.Idle;
        private string statusText = string.Empty;
        private string deviceName = "";
        private int volume;
        private bool muted;
        private int stepPercent = 5;
        private int maxVolume = 100;
        private DateTime? playingSince;

        private readonly System.Windows.Forms.Timer uiTimer;

        private Rectangle playRect, muteRect, sliderRect, overflowRect, cardRect;
        private Rectangle iconRect, percentRect, statusBand, waveBand, timeBand;
        private int lineY;
        private bool draggingVolume;
        private bool hovering;
        private Point mouseDownAt;
        private bool downOnBody;

        public DeviceControl(Func<IPlaybackSession> sessionAccessorIn)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                     | ControlStyles.Selectable, true);
            InitializeComponent();
            TabStop = true;

            sessionAccessor = sessionAccessorIn;
            try { session = sessionAccessorIn?.Invoke(); }
            catch (InvalidOperationException) { session = null; }
            descriptor = session?.Device;

            maxVolume = SpeakerPrefs.GetMaxVolume(descriptor?.Id);

            if (session != null)
            {
                session.StateChanged += OnSessionStateChanged;
                session.VolumeChanged += OnSessionVolumeChanged;
                Disposed += (s, e) =>
                {
                    session.StateChanged -= OnSessionStateChanged;
                    session.VolumeChanged -= OnSessionVolumeChanged;
                };
                deviceName = descriptor!.Name;
                RenderStatus(session.State, session.StatusText);
            }

            uiTimer = new System.Windows.Forms.Timer { Interval = 90 };
            uiTimer.Tick += (s, e) => OnTick();
            uiTimer.Start();
        }

        public void SetDeviceName(string name)
        {
            if (InvokeRequired) { Invoke(new Action<string>(SetDeviceName), new object[] { name }); return; }
            deviceName = name;
            Invalidate();
        }

        public string GetDeviceName() => deviceName;
        public bool IsGroup => descriptor?.IsGroup ?? false;

        public event EventHandler? RoomChanged;

        public string? Room => SpeakerPrefs.GetRoom(descriptor?.Id);

        public int VolumePercent => volume;

        public int MaxVolumePercent => maxVolume;

        public int StepPercent => stepPercent;

        public bool IsMuted => muted;

        public void SetVolumePercent(int percent)
        {
            int target = Math.Clamp(percent, 0, maxVolume);
            if (target == volume) return;
            volume = target;
            Invalidate();
            TryOnSession(s => s.SetVolume(target / 100f));
        }

        public void NudgeVolume(int delta) => SetVolumePercent(volume + delta);

        public void SetMuted(bool value)
        {
            if (muted == value) return;
            TryOnSession(s => s.SetMuted(value));
        }
        public string? Id => descriptor?.Id;
        public bool IsPlaying => state == PlaybackState.Playing || state == PlaybackState.Buffering;

        private void OnSessionStateChanged(object? sender, PlaybackState s)
            => RenderStatus(s, session?.StatusText ?? string.Empty);

        private void RenderStatus(PlaybackState newState, string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { Invoke(new Action<PlaybackState, string>(RenderStatus), new object[] { newState, text }); return; }

            bool nowPlaying = newState == PlaybackState.Playing || newState == PlaybackState.Buffering;
            bool wasPlaying = playingSince.HasValue;
            if (nowPlaying && !wasPlaying) playingSince = DateTime.Now;
            else if (!nowPlaying && wasPlaying) playingSince = null;

            state = newState;
            statusText = text ?? string.Empty;
            Invalidate();
        }

        private int capPushAttempts;

        private void OnSessionVolumeChanged(object? sender, VolumeStatus v) => RenderVolume(v);

        private void RenderVolume(VolumeStatus v)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { Invoke(new Action<VolumeStatus>(RenderVolume), new object[] { v }); return; }

            int reported = (int)Math.Round(v.Level * 100);
            if (VolumeLevel.ShouldPushDownToCap(reported, maxVolume, v.IsFixed, capPushAttempts))
            {
                capPushAttempts++;
                reported = maxVolume;
                TryOnSession(s => s.SetVolume(maxVolume / 100f));
            }
            else if (reported <= maxVolume)
            {
                capPushAttempts = 0;
            }
            else
            {
                reported = Math.Min(reported, maxVolume);
            }

            volume = reported;
            muted = v.Muted;
            stepPercent = Math.Max(1, (int)Math.Round(v.StepInterval * 100));
            Invalidate();
        }

        private void OnTick()
        {
            if (IsDisposed) return;
            PollForModel();
            if (!IsPlaying || !Visible) return;
            Invalidate(waveBand);
            if (!timeBand.IsEmpty) Invalidate(timeBand);
        }

        private bool IsFault => state is PlaybackState.Error or PlaybackState.ReceiverUnavailable
                                      or PlaybackState.ReceiverNotFound or PlaybackState.ReceiverIdInvalid;

        private bool IsArriving => state is PlaybackState.Connecting or PlaybackState.Loading or PlaybackState.AwaitingApproval;

        private void Arrange()
        {
            int pad = Ui.Px(this, 18), icon = Ui.Px(this, 44), button = Ui.Px(this, 48);
            cardRect = new Rectangle(0, 0, Width, Height);
            iconRect = new Rectangle(pad, pad + (button - icon) / 2, icon, icon);
            playRect = new Rectangle(Width - pad - button, pad, button, button);
            waveBand = new Rectangle(pad, playRect.Bottom + Ui.Px(this, 14), Width - 2 * pad, Ui.Px(this, 30));
            statusBand = new Rectangle(pad, waveBand.Bottom + Ui.Px(this, 10), Width - 2 * pad, Ui.Px(this, 20));

            int row = Ui.Px(this, 32), top = Height - Ui.Px(this, 10) - row;
            lineY = top - Ui.Px(this, 8);
            muteRect = new Rectangle(pad - Ui.Px(this, 4), top, Ui.Px(this, 28), row);
            overflowRect = new Rectangle(Width - pad - Ui.Px(this, 20), top, Ui.Px(this, 28), row);
            percentRect = new Rectangle(overflowRect.Left - Ui.Px(this, 62), top, Ui.Px(this, 56), row);
            int left = muteRect.Right + Ui.Px(this, 14);
            sliderRect = new Rectangle(left, top + row / 2 - Ui.Px(this, 5),
                                       Math.Max(Ui.Px(this, 40), percentRect.Left - Ui.Px(this, 10) - left), Ui.Px(this, 10));
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Arrange();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            bool playing = IsPlaying, fault = IsFault;
            Ui.Smooth(g);
            g.Clear(Theme.Ink);

            var card = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRounded(g, card, Theme.RadCard * s, playing ? Theme.Playing : hovering ? Theme.Raised : Theme.Surface);
            Theme.DrawRounded(g, card, Theme.RadCard * s,
                              playing ? Theme.PlayingEdge : fault ? Theme.FaultEdge : hovering ? Theme.LineHi : Theme.Line);

            Theme.FillRounded(g, iconRect, 14 * s, Theme.Ink2);
            float inset = 10 * s;
            Glyphs.Draw(g, DeviceLook.Of(deviceName, model ?? descriptor?.Model, IsGroup), RectangleF.Inflate(iconRect, -inset, -inset),
                        playing ? Theme.Amber : Theme.Slate);

            DrawTitle(g);
            DrawPlayButton(g, playing, s);
            Ui.Wave(g, waveBand, playing, s);
            DrawStatus(g, playing, fault, s);

            using (var line = new Pen(playing ? Theme.Blend(Theme.PlayingEdge, Theme.Playing, 0.5f) : Theme.Line))
                g.DrawLine(line, waveBand.Left, lineY, waveBand.Right, lineY);

            float mark = 20 * s;
            Glyphs.Draw(g, muted ? Glyph.Muted : Glyph.Volume, Centred(muteRect, mark), muted ? Theme.Amber : Theme.Slate);
            Ui.Slider(g, sliderRect, Math.Min(volume, maxVolume) / 100f, muted ? Theme.Slate2 : Theme.Amber, s, maxVolume / 100f);
            Ui.Text(g, muted ? Properties.Strings.Card_Muted_Text : volume + " %", Ui.Font(this, Face.Text, 13f),
                    muted ? Theme.Amber : Theme.Slate, percentRect, Ui.Right);
            Glyphs.Draw(g, Glyph.More, Centred(overflowRect, mark), hovering ? Theme.Ivory : Theme.Slate);

            if (Focused && ShowFocusCues) Theme.DrawFocusRing(g, card, Theme.RadCard * s);
        }

        private static RectangleF Centred(Rectangle r, float size)
            => new(r.X + (r.Width - size) / 2f, r.Y + (r.Height - size) / 2f, size, size);

        private void DrawTitle(Graphics g)
        {
            int left = iconRect.Right + Ui.Px(this, 14), width = playRect.Left - Ui.Px(this, 12) - left;
            var sub = Subtitle();
            var name = new Rectangle(left, playRect.Top, width, sub.Length > 0 ? Ui.Px(this, 27) : playRect.Height);
            Ui.Text(g, deviceName, Ui.Font(this, Face.Display, 18f), Theme.Ivory, name);
            if (sub.Length > 0)
                Ui.Text(g, sub, Ui.Font(this, Face.Text, 13f), Theme.Slate,
                        new Rectangle(left, name.Bottom, width, Ui.Px(this, 20)));
        }

        private void DrawStatus(Graphics g, bool playing, bool fault, float s)
        {
            var color = playing || IsArriving ? Theme.Amber : fault ? Theme.Ember : Theme.Slate;
            var font = Ui.Font(this, Face.Text, 13f);
            var side = string.Empty;
            timeBand = Rectangle.Empty;
            if (playingSince.HasValue)
            {
                var span = DateTime.Now - playingSince.Value;
                side = span.TotalHours >= 1 ? span.ToString(@"h\:mm\:ss") : span.ToString(@"m\:ss");
                int width = Ui.Px(this, 70);
                timeBand = new Rectangle(statusBand.Right - width, statusBand.Y, width, statusBand.Height);
                Ui.Text(g, side, font, Theme.Slate, timeBand, Ui.Right);
            }
            else if (fault)
            {
                side = state == PlaybackState.Error
                    ? KlangHub.Properties.Strings.Card_Pill_Reconnect_Text
                    : KlangHub.Properties.Strings.Card_Pill_CheckAppId_Text;
            }

            var label = StatusWord(state);
            if (playing) label += ", " + Theme.CurrentFormatLabel;
            else if (side.Length > 0) label += ", " + side;

            float dot = 7 * s;
            using (var b = new SolidBrush(color))
                g.FillEllipse(b, statusBand.X, statusBand.Y + (statusBand.Height - dot) / 2f, dot, dot);
            int left = statusBand.X + Ui.Px(this, 15);
            Ui.Text(g, label, font, color, new Rectangle(left, statusBand.Y, statusBand.Width - Ui.Px(this, 15) - timeBand.Width, statusBand.Height));
        }

        private void DrawPlayButton(Graphics g, bool playing, float s)
        {
            using (var face = new SolidBrush(playing ? Theme.Amber : Theme.Raised))
                g.FillEllipse(face, playRect);
            if (!playing)
                using (var edge = new Pen(Theme.LineHi))
                    g.DrawEllipse(edge, playRect.X + 0.5f, playRect.Y + 0.5f, playRect.Width - 1f, playRect.Height - 1f);
            Glyphs.Draw(g, playing ? Glyph.Pause : Glyph.Play, Centred(playRect, 22 * s), playing ? Theme.OnAmber : Theme.Ivory);
        }

        private string? model;
        private int modelPolls;

        private void PollForModel()
        {
            if (model != null || modelPolls > 4000 || session == null) return;
            if ((modelPolls++ % 22) != 0) return;
            try
            {
                var m = session.Device?.Model;
                if (!string.IsNullOrWhiteSpace(m)) { model = m; Invalidate(); }
            }
            catch {  }
        }

        private string Subtitle()
        {
            if (descriptor?.IsGroup == true)
                return descriptor.MemberCount > 1
                    ? string.Format(KlangHub.Properties.Strings.Card_Subtitle_Group_Text,
                          string.Format(KlangHub.Properties.Strings.Label_RoomSummaryDevicesMany_Text, descriptor.MemberCount))
                    : KlangHub.Properties.Strings.Card_Subtitle_GroupPlain_Text;

            var room = SpeakerPrefs.GetRoom(descriptor?.Id);
            var m = !string.IsNullOrWhiteSpace(model) ? model : descriptor?.Model;
            if (!string.IsNullOrWhiteSpace(m) && SaysTheSame(m!, deviceName)) m = null;
            if (!string.IsNullOrEmpty(room))
                return string.IsNullOrWhiteSpace(m) ? room! : $"{room}, {m}";

            var sc = statusText?.Trim();
            if (!string.IsNullOrEmpty(sc)) return sc!;
            if (!string.IsNullOrWhiteSpace(m)) return m!;
            return descriptor?.Id != null ? KlangHub.Properties.Strings.Card_Subtitle_Device_Text : string.Empty;
        }

        private static bool SaysTheSame(string model, string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            static string Key(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            string a = Key(model), b = Key(name!);
            return a.Length > 0 && a == b;
        }

        internal static string StatusWord(PlaybackState s) => s switch
        {
            PlaybackState.Playing => KlangHub.Properties.Strings.Card_Status_Playing_Text,
            PlaybackState.Buffering => KlangHub.Properties.Strings.Card_Status_Buffering_Text,
            PlaybackState.Connecting or PlaybackState.Loading => KlangHub.Properties.Strings.Card_Status_Connecting_Text,
            PlaybackState.Paused => KlangHub.Properties.Strings.Card_Status_Paused_Text,
            PlaybackState.Error => KlangHub.Properties.Strings.Card_Status_Error_Text,
            PlaybackState.ReceiverUnavailable => KlangHub.Properties.Strings.Card_Status_ReceiverUnavailable_Text,
            PlaybackState.ReceiverNotFound => KlangHub.Properties.Strings.Card_Status_ReceiverNotFound_Text,
            PlaybackState.ReceiverIdInvalid => KlangHub.Properties.Strings.Card_Status_ReceiverIdInvalid_Text,
            PlaybackState.AwaitingApproval => KlangHub.Properties.Strings.Card_Status_AwaitingApproval_Text,
            PlaybackState.Connected or PlaybackState.Idle => KlangHub.Properties.Strings.Card_Status_Connected_Text,
            _ => KlangHub.Properties.Strings.Card_Status_Disconnected_Text,
        };

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (draggingVolume) { ApplyVolumeFromX(e.X); return; }

            if (e.Button == MouseButtons.Left && downOnBody &&
                (Math.Abs(e.X - mouseDownAt.X) > 6 || Math.Abs(e.Y - mouseDownAt.Y) > 6))
            {
                downOnBody = false;
                DoDragDrop(this, DragDropEffects.Move);
                return;
            }

            bool overCtl = playRect.Contains(e.Location) || overflowRect.Contains(e.Location) || muteRect.Contains(e.Location) || sliderRect.Contains(e.Location);
            Cursor = overCtl ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            mouseDownAt = e.Location;
            downOnBody = false;

            if (SliderHit(e.Location)) { draggingVolume = true; ApplyVolumeFromX(e.X); }
            else if (!playRect.Contains(e.Location) && !overflowRect.Contains(e.Location) && !muteRect.Contains(e.Location))
                downOnBody = true;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (draggingVolume) { draggingVolume = false; return; }
            if (e.Button == MouseButtons.Right) { ShowSpeakerDetails(); return; }
            if (e.Button != MouseButtons.Left) return;

            if (playRect.Contains(e.Location)) TryOnSession(s => s.TogglePlayStop());
            else if (muteRect.Contains(e.Location)) TryOnSession(s => s.SetMuted(!s.Volume.Muted));
            else if (overflowRect.Contains(e.Location)) ShowSpeakerOptions();
            else if (downOnBody && Math.Abs(e.X - mouseDownAt.X) < 6 && Math.Abs(e.Y - mouseDownAt.Y) < 6)
                TryOnSession(s => s.TogglePlayStop());
            downOnBody = false;
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Left or Keys.Right or Keys.Space || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Space:
                case Keys.Enter:
                    TryOnSession(s => s.TogglePlayStop()); e.Handled = true; break;
                case Keys.Left:
                    ApplyVolumeAbsolute(Math.Max(0, volume - stepPercent) / 100f); e.Handled = true; break;
                case Keys.Right:
                    ApplyVolumeAbsolute(Math.Min(100, volume + stepPercent) / 100f); e.Handled = true; break;
            }
        }

        protected override void OnEnter(EventArgs e) { base.OnEnter(e); Invalidate(); }
        protected override void OnLeave(EventArgs e) { base.OnLeave(e); Invalidate(); }

        private bool SliderHit(Point p) =>
            p.X >= sliderRect.X - 6 && p.X <= sliderRect.Right + 6 && Math.Abs(p.Y - (sliderRect.Y + sliderRect.Height / 2)) <= Ui.Px(this, 12);

        private void ApplyVolumeFromX(int x)
        {
            float t = (x - sliderRect.X) / (float)sliderRect.Width;
            ApplyVolumeAbsolute(Math.Clamp(t, 0, 1));
        }

        public void ApplyVolumeAbsolute(float t)
        {
            int pct = (int)Math.Round(Math.Clamp(t, 0, 1) * 100);
            pct = Math.Min(pct, maxVolume);
            if (pct == volume) return;
            volume = pct;
            Invalidate();
            TryOnSession(s => s.SetVolume(pct / 100f));
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovering = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovering = false; Cursor = Cursors.Default; Invalidate(); }

        private void ShowSpeakerDetails()
        {
            IReadOnlyList<Core.Casting.DeviceFact>? details = null;
            try { details = (sessionAccessor?.Invoke() ?? session)?.Device?.Details; }
            catch (InvalidOperationException) { details = descriptor?.Details; }

            var rows = new List<Core.Casting.DeviceFact>(details ?? descriptor?.Details
                                                         ?? (IReadOnlyList<Core.Casting.DeviceFact>)Array.Empty<Core.Casting.DeviceFact>());
            if (rows.Count > 0)
                rows.Add(new Core.Casting.DeviceFact(Core.Casting.DeviceFactKind.VolumeStep, stepPercent + " %"));

            if (rows.Count > 0 && (sessionAccessor?.Invoke() ?? session) is Application.IDevice device)
                rows.Add(DropoutFact.For(device.Dropouts()));

            using var card = new SpeakerDetailsPopup(deviceName, rows);
            card.ShowAt(PointToScreen(new Point(0, Ui.Px(this, 24))));
        }

        private void ShowSpeakerOptions()
        {
            using var popup = new SpeakerOptionsPopup(deviceName, maxVolume, SpeakerPrefs.GetRoom(descriptor?.Id),
                SpeakerPrefs.GetFormat(descriptor?.Id), SpeakerPrefs.GetDelayMs(descriptor?.Id));
            var loc = PointToScreen(new Point(overflowRect.Right - Ui.Px(this, SpeakerOptionsPopup.CardWidth), overflowRect.Bottom + Ui.Px(this, 4)));
            var answer = popup.ShowAt(loc);
            if (answer == DialogResult.OK || answer == DialogResult.Retry)
            {
                var roomBefore = SpeakerPrefs.GetRoom(descriptor?.Id);
                maxVolume = popup.MaxVolume;
                SpeakerPrefs.SetMaxVolume(descriptor?.Id, maxVolume);
                SpeakerPrefs.SetRoom(descriptor?.Id, popup.Room);
                SpeakerPrefs.SetFormat(descriptor?.Id, popup.StreamFormat);
                SpeakerPrefs.SetDelayMs(descriptor?.Id, popup.DelayMs);
                if (volume > maxVolume)
                {
                    capPushAttempts = 0;
                    volume = maxVolume;
                    TryOnSession(s => s.SetVolume(maxVolume / 100f));
                }
                Invalidate();
                if (!string.Equals(roomBefore ?? string.Empty, popup.Room, StringComparison.CurrentCultureIgnoreCase))
                    RoomChanged?.Invoke(this, EventArgs.Empty);
            }

            if (answer == DialogResult.Retry)
                ShowSpeakerDetails();
        }

        private void TryOnSession(Func<IPlaybackSession, Task> action)
        {
            if (sessionAccessor == null) return;
            try { _ = action(sessionAccessor()); }
            catch (InvalidOperationException) { }
        }

        private void DeviceControl_DragOver(object sender, DragEventArgs e)
        {
            if (e == null) return;
            e.Effect = DragDropEffects.All;
        }

        private void DeviceControl_DragDrop(object sender, DragEventArgs e)
        {
            if (sender is DeviceControl dc && dc.ParentForm is IMainForm mf)
                mf.DoDragDrop(sender, e);
        }
    }
}
