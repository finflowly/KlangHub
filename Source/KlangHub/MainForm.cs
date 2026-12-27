using System;
using System.Windows.Forms;
using KlangHub.Application;
using KlangHub.UserControls;
using KlangHub.Application.Interfaces;
using System.Threading.Tasks;
using KlangHub.Classes;
using System.Net;
using System.Net.NetworkInformation;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Drawing;
using KlangHub.Streaming.Interfaces;
using System.Text;
using KlangHub.Streaming;
using System.Net.Sockets;
using System.Text.Json;
using System.Net.Http;
using System.Collections.Generic;
using System.Drawing.Drawing2D;

namespace KlangHub
{
    public partial class MainForm : Form, IMainForm
    {
        private readonly IApplicationLogic applicationLogic = null!;
        private readonly IDevices devices = null!;
        private readonly ILogger logger = null!;
        private IPAddress? previousIpAddress;
        private readonly IAudioCaptureEngine captureEngine = null!;
        private readonly ICastProvider castProvider = null!;
        private Size windowSize;
        private readonly StringBuilder log = new StringBuilder();
        private string? previousRecordingDeviceID = null;
        private bool isSetRecordingDeviceID = false;
        private bool previousRecordingDeviceExists;
        private bool eventHandlerAdded;
        private bool isRecordingDeviceSelected;
        private AudioCaptureDevice? previousDefaultDevice;
        private readonly WavGenerator wavGenerator = null!;

        public MainForm(IApplicationLogic applicationLogicIn, IDevices devicesIn, IAudioCaptureEngine captureEngineIn, ILogger loggerIn, ICastProvider castProviderIn)
        {
            InitializeComponent();

            ApplyLocalization();
            captureEngine = captureEngineIn;
            castProvider = castProviderIn;
            applicationLogic = applicationLogicIn;
            devices = devicesIn;
            logger = loggerIn;
            logger.SetCallback(Log);
            devices.SetDependencies(this, applicationLogic);
            applicationLogic.SetDependencies(this);
            txtStreamTitle.TextChanged += (s, e) => applicationLogic.SetStreamTitle(txtStreamTitle.Text);
            wavGenerator = new WavGenerator();
            previousRecordingDeviceExists = false;
            SetupPremiumChrome();
        }

        public MainForm()
        {
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            if (applicationLogic == null)
                return;

            Update();
            AddIP4Addresses();
            applicationLogic.Initialize();
            NetworkChange.NetworkAddressChanged += new NetworkAddressChangedEventHandler(AddressChangedCallback);
            cmbIP4AddressUsed.SelectedIndexChanged += CmbIP4AddressUsed_SelectedIndexChanged;
            cmbBufferInSeconds.SelectedIndexChanged += CmbBufferInSeconds_SelectedIndexChanged;

            Assembly assembly = Assembly.GetExecutingAssembly();
            var av = assembly.GetName().Version;
            var appVersion = av == null ? string.Empty
                : av.Build > 0 ? $"{av.Major}.{av.Minor}.{av.Build}"
                : $"{av.Major}.{av.Minor}";
            FillStreamFormats();
            FillBufferSeconds();
            FillFilterDevices();
            lblVersion.Text = $"{Properties.Strings.Version} {appVersion}";
            applicationLogic.StartTask(() =>
            {
                CheckForNewVersion(appVersion);
            });
            captureEngine.DataAvailable += (s, frame) => applicationLogic.OnRecordingDataAvailable(frame);
            captureEngine.LevelSampled += (s, bytes) => ShowWavMeterValue(bytes);
            captureEngine.DevicesChanged += (s, args) => AddRecordingDevices(new List<AudioCaptureDevice>(args.Devices), args.DefaultDevice);
            captureEngine.Start(BuildCaptureSettings());
        }

        public IntPtr GetHandle()
        {
            return this.Handle;
        }

        private void ApplyLocalization()
        {
            Text = Properties.Strings.MainForm_Text;
            grpVolume.Text = string.Empty;
            btnVolumeUp.Text = Properties.Strings.Button_Up_Text;
            btnVolumeDown.Text = Properties.Strings.Button_Down_Text;
            btnVolumeMute.Text = Properties.Strings.Button_Mute_Text;
            grpDevices.Text = string.Empty;
            btnScan.Text = Properties.Strings.Button_ScanAgain_Text;
            grpLag.Text = Properties.Strings.Group_Lag_Text;
            lblLagMin.Text = Properties.Strings.Label_MinimumLag_Text;
            lblLagMax.Text = Properties.Strings.Label_MaximumLag_Text;
            lblLagExperimental.Text = Properties.Strings.Label_LagExperimental_Text;
            tabPageMain.Text = Properties.Strings.Tab_Main_Text;
            tabPageOptions.Text = Properties.Strings.Tab_Options_Text;
            grpOptions.Text = Properties.Strings.Group_Options_Text;
            lblIpAddressUsed.Text = Properties.Strings.Label_IPAddressUsed_Text;
            lblDevice.Text = Properties.Strings.Label_RecordingDevice_Text;
            lblStreamFormat.Text = Properties.Strings.Label_StreamFormat_Text;
            chkHook.Text = Properties.Strings.Check_KeyboardShortcuts_Text;
            chkShowWindowOnStart.Text = Properties.Strings.Check_ShowWindowOnStart_Text;
            chkAutoStart.Text = Properties.Strings.Check_AutomaticallyStart_Text;
            chkAutoStartLastUsed.Text = Properties.Strings.Check_AutonaticallyStartLastUsed_Text;
            chkAutoRestart.Text = Properties.Strings.Check_AutomaticallyRestart_Text;
            chkShowLagControl.Text = Properties.Strings.Check_ShowLagControl_Text;
            chkStartApplicationWhenWindowsStarts.Text = Properties.Strings.Check_StartApplicationWhenWindowsStarts_Text;
            chkMinimizeToTray.Text = Properties.Strings.Check_MinimizeToTray_Text;
            chkConvertMultiChannelToStereo.Text = Properties.Strings.Check_ConvertMultiChannelToStereo_Text;
            btnResetSettings.Text = Properties.Strings.Button_ResetSetting_Text;
            tabPageLog.Text = Properties.Strings.Tab_Log_Text;
            btnClipboardCopy.Text = Properties.Strings.Button_ClipboardCopy_Text;
            lblLanguage.Text = Properties.Strings.Label_Language_Text;
            btnClearLog.Text = Properties.Strings.Button_ClearLog_Text;
            chkLogDeviceCommunication.Text = Properties.Strings.Check_LogDeviceCommunication_Text;
            chkAutoMute.Text = Properties.Strings.Check_AutoMute_Text;
            linkHelp.Text = Properties.Strings.Label_LinkHelp_Text;
            volumeMeterTooltip.SetToolTip(pnlVolumeMeter, Properties.Strings.Tooltip_RecordingLevel_Text);
            volumeMeterTooltip.SetToolTip(lblDb, Properties.Strings.Tooltip_RecordingLevel_Text);
            volumeMeterTooltip.SetToolTip(volumeMeter, Properties.Strings.Tooltip_RecordingLevel_Text);
            lblFilterDevices.Text = Properties.Strings.Label_FilterDevices_Text;
            RefreshTabCaptions();
            lblBufferInSeconds.Text = Properties.Strings.Label_BufferInSeconds_Text;
            lblStreamTitle.Text = Properties.Strings.Label_StreamTitle_Text;
            chkDarkMode.Text = Properties.Strings.Check_DarkMode_Text;

            FillLanguages();
        }

        internal static readonly string[] SupportedCultures =
        {
            "bg", "cs", "da", "de", "el", "en", "es", "et", "fi", "fr", "ga", "hr",
            "hu", "it", "lt", "lv", "mt", "nl", "pl", "pt", "ro", "sk", "sl", "sv",
        };

        private sealed class LanguageItem
        {
            public required string Code { get; init; }
            public required string Display { get; init; }
            public override string ToString() => Display;
        }

        private void FillLanguages()
        {
            if (cmbLanguage == null) return;

            if (cmbLanguage.Items.Count == 0)
            {
                var items = new List<LanguageItem>();
                foreach (var code in SupportedCultures)
                {
                    var ci = CultureInfo.GetCultureInfo(code);
                    items.Add(new LanguageItem { Code = code, Display = LanguageName(ci) });
                }
                items.Sort((a, b) => string.Compare(a.Display, b.Display, StringComparison.CurrentCultureIgnoreCase));
                cmbLanguage.Items.AddRange(items.ToArray());
            }

            var current = Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName;
            int idx = IndexOfCulture(current);
            if (idx >= 0 && cmbLanguage.SelectedIndex != idx)
                cmbLanguage.SelectedIndex = idx;
            else if (cmbLanguage.SelectedIndex < 0)
                cmbLanguage.SelectedIndex = Math.Max(0, IndexOfCulture("en"));
        }

        private int IndexOfCulture(string code)
        {
            for (int i = 0; i < cmbLanguage.Items.Count; i++)
                if (cmbLanguage.Items[i] is LanguageItem li && li.Code == code) return i;
            return -1;
        }

        private static string LanguageName(CultureInfo ci)
        {
            var fromResx = Properties.Strings.ResourceManager.GetString("Language", ci);
            var neutral = Properties.Strings.ResourceManager.GetString("Language", CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(fromResx) && (ci.TwoLetterISOLanguageName == "en" || fromResx != neutral))
                return fromResx!;

            var native = ci.NativeName;
            int paren = native.IndexOf(" (", StringComparison.Ordinal);
            if (paren > 0) native = native[..paren];
            return native.Length > 0 ? char.ToUpper(native[0], ci) + native[1..] : ci.Name;
        }

        private void FillStreamFormats()
        {
            if (cmbStreamFormat == null)
                return;

            if (cmbStreamFormat.Items.Count == 0)
            {
                cmbStreamFormat.Items.Add(new ComboboxItem(SupportedStreamFormat.Flac_16bit));
                cmbStreamFormat.Items.Add(new ComboboxItem(SupportedStreamFormat.Flac));
                cmbStreamFormat.Items.Add(new ComboboxItem(SupportedStreamFormat.Wav_24bit));
                cmbStreamFormat.Items.Add(new ComboboxItem(SupportedStreamFormat.Wav_16bit));
                cmbStreamFormat.Items.Add(new ComboboxItem(SupportedStreamFormat.Wav_32bit));
                cmbStreamFormat.Items.Add(new ComboboxItem(SupportedStreamFormat.Wav));
                cmbStreamFormat.Items.Add(new ComboboxItem(SupportedStreamFormat.Mp3_320));
                cmbStreamFormat.Items.Add(new ComboboxItem(SupportedStreamFormat.Mp3_128));
                cmbStreamFormat.SelectedIndex = 0;
                SetStreamFormat();
            }
        }

        private void FillBufferSeconds()
        {
            if (cmbBufferInSeconds == null || cmbBufferInSeconds.Items.Count > 0)
                return;

            for (int seconds = 0; seconds <= 20; seconds++)
                cmbBufferInSeconds.Items.Add(new ComboboxItem(seconds));
        }

        private void AddressChangedCallback(object? sender, EventArgs e)
        {
            AddIP4Addresses();
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (applicationLogic == null)
                return;

            if (GetMinimizeToTray() && e.CloseReason == CloseReason.UserClosing)
            {
                applicationLogic.SaveSettings();
                Hide();
                e.Cancel = true;

                BeginInvoke(new Action(applicationLogic.NotifyMinimizedToTray));
            }
            else
            {
                applicationLogic.CloseApplication();
            }
        }

        private Func<IPlaybackSession> BuildSessionAccessor(IDevice device)
        {
            if (castProvider == null || !(device is IPlaybackSession playbackSession))
                return null!;
            var descriptor = playbackSession.Device;
            return () => castProvider.CreateSession(descriptor);
        }

        public void RemoveDevice(string id)
        {
            if (InvokeRequired) { Invoke(new Action<string>(RemoveDevice), new object[] { id }); return; }
            if (IsDisposed || pnlDevices == null)
                return;

            var dc = pnlDevices.Controls.OfType<DeviceControl>().FirstOrDefault(c => c.Id == id);
            if (dc != null)
            {
                dc.Hide();
                dc.Dispose();
            }
        }

        public void AddDevice(IDevice device)
        {
            if (device == null || pnlDevices == null)
                return;

            if (InvokeRequired)
            {
                Invoke(new Action<Device>(AddDevice), new object[] { device });
                return;
            }
            if (IsDisposed) return;

            var deviceControl = new DeviceControl(BuildSessionAccessor(device));
            deviceControl.RoomChanged += (s, e) => RebuildDeviceLayout();
            pnlDevices.Controls.Add(deviceControl);
            var filter = GetFilterDevices();
            if (filter != null)
                deviceControl.Visible = FilterDevices.ShowFilterDevices(deviceControl.IsGroup, filter.Value);

            var deviceName = device.GetFriendlyName();
            for (int i = 0; i < pnlDevices.Controls.Count - 1; i++)
            {
                if (pnlDevices.Controls[i] is DeviceControl recordingDevice)
                {
                    var name = recordingDevice.GetDeviceName();
                    if (string.CompareOrdinal(deviceName, name) < 0)
                    {
                        pnlDevices.Controls.SetChildIndex(deviceControl, i);
                        break;
                    }
                }
            }
            AutoSizeToDeviceCount();
        }

        public void ShowLagControl(bool showLag)
        {
            if (pnlDevices == null)
                return;

            if (InvokeRequired)
            {
                Invoke(new Action<bool>(ShowLagControl), new object[] { showLag });
                return;
            }
            if (IsDisposed) return;

            if (!showLag)
            {
                grpDevices.Height = tabPageMain.Height - grpVolume.Height - 30;
            }
            else
            {
                grpDevices.Height = tabPageMain.Height - grpVolume.Height - grpLag.Height - 30;
            }
            pnlDevices.Height = grpDevices.Height - 30;
            grpLag.Visible = showLag;
            chkShowLagControl.Checked = showLag;
        }

        public void SetLagValue(int lagValue)
        {
            if (trbLag == null)
                return;

            if (InvokeRequired)
            {
                Invoke(new Action<int>(SetLagValue), new object[] { lagValue });
                return;
            }
            if (IsDisposed) return;

            trbLag.Value = lagValue;
        }

        public void SetKeyboardHooks(bool useShortCuts)
        {
            if (chkHook == null)
                return;

            if (InvokeRequired)
            {
                Invoke(new Action<bool>(SetKeyboardHooks), new object[] { useShortCuts });
                return;
            }
            if (IsDisposed) return;

            chkHook.Checked = useShortCuts;
        }

        public void ToggleFormVisibility(object? sender, EventArgs e)
        {
            if (e.GetType().Equals(typeof(MouseEventArgs)))
            {
                if (((MouseEventArgs)e).Button != MouseButtons.Left) return;
            }

            if (Visible)
            {
                Hide();
            }
            else
            {
                Show();
                Activate();
                WindowState = FormWindowState.Normal;
            }
        }

        private volatile bool logDeviceCommunicationEnabled;

        private Platform.Diagnostics.DeviceLogFile? deviceLogFile;

        private int pendingLogPosts;

        private const int MaxPendingLogPosts = 400;

        public void Log(string message)
        {
            if (txtLog == null || log == null || message == null)
                return;

            var isKeepAlive = message.Contains("\"type\":\"PONG\"") || message.Contains("\"type\":\"PING\"");
            if (!isKeepAlive && !logDeviceCommunicationEnabled)
                return;

            WriteToLogFile(message);

            try
            {
                if (InvokeRequired)
                {
                    if (Volatile.Read(ref pendingLogPosts) >= MaxPendingLogPosts)
                        return;

                    Interlocked.Increment(ref pendingLogPosts);
                    BeginInvoke(new Action<string>(LogOnUiThread), new object[] { message });
                    return;
                }

                LogCore(message);
            }
            catch (Exception)
            {
            }
        }

        private void WriteToLogFile(string message)
        {
            if (!logDeviceCommunicationEnabled)
                return;

            try
            {
                deviceLogFile ??= new Platform.Diagnostics.DeviceLogFile(DeviceLogFolder);
                deviceLogFile.Write(message);
            }
            catch (Exception)
            {
            }
        }

        public static string DeviceLogFolder => System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KlangHub", "logs");

        private void LogOnUiThread(string message)
        {
            try
            {
                LogCore(message);
            }
            catch (Exception)
            {
            }
            finally
            {
                Interlocked.Decrement(ref pendingLogPosts);
            }
        }

        private void LogCore(string message)
        {
            try
            {
                if (IsDisposed) return;

                if (message.Contains("\"type\":\"PONG\"") || message.Contains("\"type\":\"PING\""))
                {
                    lblPingPong.Text = $"{Properties.Strings.Label_KeepAlive_Text} {DateTime.Now.ToLongTimeString()}";
                    lblPingPong.Update();
                }
                else
                {
                    if (chkLogDeviceCommunication.Checked || KlangHub.Core.Diagnostics.LogLine.IsFailure(message))
                    {
                        message = KlangHub.Core.Diagnostics.LogLine.Format(message, DateTime.Now) + "\r\n";
                        txtLog.AppendText(message);
                        log.Append(message);

                        if (txtLog.Text.Length > 2000000)
                            txtLog.Clear();

                        if (log.Length > 100000000)
                            log.Clear();
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private void TrbLag_Scroll(object sender, EventArgs e)
        {
            if (applicationLogic == null)
                return;

            applicationLogic.SetLagThreshold(trbLag.Value);
        }

        private void ChkHook_CheckedChanged(object sender, EventArgs e)
        {
            if (chkHook == null)
                return;

            if (chkHook.Checked)
                NativeMethods.StartSetWindowsHooks(devices.VolumeUp, devices.VolumeDown, devices.VolumeMute);
            else
                NativeMethods.StopSetWindowsHooks();
        }

        private void BtnVolumeUp_Click(object sender, EventArgs e)
        {
            if (devices == null)
                return;

            devices.VolumeUp();
        }

        private void BtnVolumeDown_Click(object sender, EventArgs e)
        {
            if (devices == null)
                return;

            devices.VolumeDown();
        }

        private void BtnVolumeMute_Click(object sender, EventArgs e)
        {
            if (devices == null)
                return;

            devices.VolumeMute();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Classes.SingleInstance.ShowWindowMessage && Classes.SingleInstance.ShowWindowMessage != 0)
            {
                Show();
                if (WindowState == FormWindowState.Minimized)
                    WindowState = FormWindowState.Normal;
                Activate();
                return;
            }

            base.WndProc(ref m);
        }

        public async void SetWindowVisibility(bool visible)
        {
            if (chkShowWindowOnStart == null)
                return;

            chkShowWindowOnStart.Checked = visible;
            if (visible)
                Show();
            else
            {
                await HideWindow();
            }
        }

        private async Task HideWindow()
        {
            await Task.Delay(1000);
            Hide();
        }

        public void AddRecordingDevices(List<AudioCaptureDevice> devices, AudioCaptureDevice defaultdevice)
        {
            if (devices == null || cmbRecordingDevice == null)
                return;

            if (InvokeRequired)
            {
                Invoke(new Action<List<AudioCaptureDevice>, AudioCaptureDevice>(AddRecordingDevices), new object[] { devices, defaultdevice });
                return;
            }
            if (IsDisposed) return;

            for (int i = cmbRecordingDevice.Items.Count - 1; i >= 0; i--)
            {
                var remove = true;
                foreach (var device in devices)
                {
                    if (((AudioCaptureDevice)cmbRecordingDevice.Items[i]!).Id == device.Id)
                    {
                        remove = false;
                    }
                }
                if (remove)
                {
                    cmbRecordingDevice.Items.RemoveAt(i);
                }
            }

            foreach (var device in devices)
            {
                var exists = false;
                for (int i = 0; i < cmbRecordingDevice.Items.Count; i++)
                {
                    if (((AudioCaptureDevice)cmbRecordingDevice.Items[i]!).Id == device.Id)
                    {
                        exists = true;
                    }
                }
                if (!exists)
                {
                    var index = cmbRecordingDevice.Items.Add(device);
                }
            }

            if (previousDefaultDevice != null)
            {
                var selectedDevice = (AudioCaptureDevice?)cmbRecordingDevice.SelectedItem;
                var nrSameDataflowItems = 0;
                for (int i = 0; i < cmbRecordingDevice.Items.Count; i++)
                {
                    var device = (AudioCaptureDevice)cmbRecordingDevice.Items[i]!;
                    if (device.Flow == selectedDevice?.Flow) nrSameDataflowItems++;
                }
                if (defaultdevice.Id != previousDefaultDevice.Id
                    && (selectedDevice?.Flow == defaultdevice.Flow || nrSameDataflowItems <= 1))
                {
                    for (int i = 0; i < cmbRecordingDevice.Items.Count; i++)
                    {
                        var device = (AudioCaptureDevice)cmbRecordingDevice.Items[i]!;
                        if (device.Id == defaultdevice.Id)
                        {
                            if (cmbRecordingDevice.SelectedIndex != i)
                            {
                                cmbRecordingDevice.SelectedIndex = i;
                            }
                        }
                    }
                }
            }

            if (!isRecordingDeviceSelected || !previousRecordingDeviceExists)
            {
                for (int i = 0; i < cmbRecordingDevice.Items.Count; i++)
                {
                    var device = (AudioCaptureDevice)cmbRecordingDevice.Items[i]!;
                    if (!isSetRecordingDeviceID && device.Id == defaultdevice.Id)
                    {
                        if (cmbRecordingDevice.SelectedIndex != i)
                        {
                            cmbRecordingDevice.SelectedIndex = i;
                            PlaySilence();
                            isRecordingDeviceSelected = true;
                        }
                        previousRecordingDeviceExists = true;
                    }
                }
                for (int i = 0; i < cmbRecordingDevice.Items.Count; i++)
                {
                    var device = (AudioCaptureDevice)cmbRecordingDevice.Items[i]!;
                    if (!isSetRecordingDeviceID && device.Id == previousRecordingDeviceID)
                    {
                        cmbRecordingDevice.SelectedIndex = i;
                        PlaySilence();
                        previousRecordingDeviceID = string.Empty;
                        previousRecordingDeviceExists = true;
                        isRecordingDeviceSelected = true;
                    }
                }
            }
            previousDefaultDevice = defaultdevice;
            isSetRecordingDeviceID = true;

            var selected = (AudioCaptureDevice?)cmbRecordingDevice.SelectedItem;
            if (selected?.Id != defaultdevice.Id)
            {
                Text = $"{Properties.Strings.MainForm_Text} - {selected!.Name}";
                applicationLogic.SetRecordingDevice(selected);
            }
            else
            {
                Text = $"{Properties.Strings.MainForm_Text}";
                applicationLogic.SetRecordingDevice(null);
            }

            if (!eventHandlerAdded)
            {
                cmbRecordingDevice.SelectedIndexChanged += CmbRecordingDevice_SelectedIndexChanged;
                eventHandlerAdded = true;
                captureEngine.Apply(BuildCaptureSettings());
            }
        }

        private void CmbRecordingDevice_SelectedIndexChanged(object? sender, EventArgs e)
        {
            isRecordingDeviceSelected = true;
            captureEngine.Apply(BuildCaptureSettings());
            PlaySilence();
        }

        private AudioCaptureSettings BuildCaptureSettings()
        {
            var selected = cmbRecordingDevice?.SelectedItem as AudioCaptureDevice;
            return new AudioCaptureSettings((selected?.Id)!, GetSelectedStreamFormat(), GetConvertMultiChannelToStereo(), applicationLogic.OnlyThisApp);
        }

        private void PlaySilence()
        {
            if (cmbRecordingDevice.SelectedItem != null)
            {
                wavGenerator.Stop();
                var device = (AudioCaptureDevice)cmbRecordingDevice.SelectedItem;
                wavGenerator.PlaySilenceLoop(device.Name, device.SampleRate, device.Channels);
            }
        }

        private void ChkAutoRestart_CheckedChanged(object sender, EventArgs e)
        {
            if (applicationLogic == null)
                return;

            applicationLogic.OnSetAutoRestart(chkAutoRestart.Checked);
        }

        public void SetAutoRestart(bool autoRestart)
        {
            if (chkAutoRestart == null)
                return;

            chkAutoRestart.Checked = autoRestart;
        }

        public void AddIP4Addresses()
        {
            if (cmbIP4AddressUsed == null)
                return;

            if (!InvokeRequired)
            {
                var oldAddressUsed = (IPAddress?)cmbIP4AddressUsed.SelectedItem;
                var ip4Adresses = Network.GetIp4ddresses();

                cmbIP4AddressUsed.Items.Clear();
                if (ip4Adresses.Count > 0)
                {
                    foreach (var adapter in ip4Adresses)
                    {
                        cmbIP4AddressUsed.Items.Add(adapter.IPAddress!);
                    }

                    if (ip4Adresses.Any(x => x.IPAddress?.ToString() == oldAddressUsed?.ToString()))
                    {
                        cmbIP4AddressUsed.SelectedItem = oldAddressUsed;
                        previousIpAddress = oldAddressUsed;
                    }
                    else
                    {
                        var addressUsed = Network.GetIp4Address();
                        if (addressUsed != null)
                        {
                            cmbIP4AddressUsed.SelectedItem = addressUsed;
                            previousIpAddress = addressUsed;
                        }
                    }
                }
            }
        }

        private void LogNetworkInformation()
        {
            Log($"Network information:");
            Log($"");
            NetworkInterface[] networkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
            foreach (var networkInterface in networkInterfaces)
            {
                Log($"Name networkInterface: {networkInterface.Name}");
                var properties = networkInterface.GetIPProperties();
                if (properties != null)
                {
                    foreach (var ip in properties.UnicastAddresses)
                    {
                        if (ip != null && ip.Address != null)
                        {
                            var address = ip.Address;
                            if (address.ToString().Length >= 5)
                                Log($"Address: {address.ToString().Substring(0, 5)}**************");
                            else
                                Log($"Address: {address.ToString()}");
                            Log($"Address family: {address.AddressFamily.ToString()}");
                            Log($"Operational status: {networkInterface.OperationalStatus.ToString()}");
                            Log($"NetworkInterface type: {networkInterface.NetworkInterfaceType.ToString()}");
                            Log($"GatewayAddresses count: {properties.GatewayAddresses.Count.ToString()}");
                            if (address.AddressFamily == AddressFamily.InterNetwork
                                && Network.IsInLocalIpRange(address)
                                && networkInterface.OperationalStatus != OperationalStatus.Down
                                && networkInterface.NetworkInterfaceType != NetworkInterfaceType.Loopback
                                && properties.GatewayAddresses.Count > 0)
                            {
                                var IsEthernet = networkInterface.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                                                networkInterface.NetworkInterfaceType == NetworkInterfaceType.Ethernet3Megabit ||
                                                networkInterface.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet ||
                                                networkInterface.NetworkInterfaceType == NetworkInterfaceType.FastEthernetFx ||
                                                networkInterface.NetworkInterfaceType == NetworkInterfaceType.FastEthernetT;
                                Log($"Is ethernet: {IsEthernet}");
                            }
                        }
                        Log($"");
                    }
                    Log($"_______________________________________________________________________");
                    Log($"");
                }
            }
        }

        private void CmbIP4AddressUsed_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (cmbIP4AddressUsed == null)
                return;

            var ipAddress = (IPAddress?)cmbIP4AddressUsed.SelectedItem;
            if (ipAddress?.ToString() != previousIpAddress?.ToString())
                applicationLogic.ChangeIPAddressUsed(ipAddress!);
            previousIpAddress = ipAddress;
        }

        private string BuildDiagnosticsHeader()
        {
            try
            {
                var version = Assembly.GetExecutingAssembly().GetName().Version;
                string? address = null;
                try { address = cmbIP4AddressUsed?.SelectedItem?.ToString(); } catch (InvalidOperationException) { }
                string? buffer = null;
                try { buffer = SecondsOf(cmbBufferInSeconds?.SelectedItem).ToString(); } catch (InvalidOperationException) { }

                var fields = new List<KeyValuePair<string, string?>>
                {
                    new("KlangHub", version?.ToString()),
                    new("Windows", System.Runtime.InteropServices.RuntimeInformation.OSDescription),
                    new("Architecture", System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString()),
                    new(".NET", System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription),
                    new("Language", System.Globalization.CultureInfo.CurrentUICulture.Name),
                    new("Audio format", SafeFormatName()),
                    new("Extra buffer", buffer == null ? null : buffer + " s"),
                    new("Lag control", LagDescription()),
                    new("Stream address", address),
                    new("Receiver app id", KlangHub.Core.Diagnostics.LogLine.DescribeAppId(GetReceiverAppId())),
                };

                return KlangHub.Core.Diagnostics.DiagnosticsHeader.Build(fields, DateTime.Now);
            }
            catch (Exception ex)
            {
                return $"=== KlangHub diagnostics unavailable: {ex.Message} ==={Environment.NewLine}";
            }
        }

        private int? LagValue()
        {
            try { return trbLag?.Value; }
            catch (InvalidOperationException) { return null; }
        }

        private string LagDescription()
        {
            if (LagValue() is not int lag || lag >= 1000)
                return "off";

            bool uncompressed = StreamCodec.IsWav(SafeFormat());
            return uncompressed
                ? lag + " (dropping blocks)"
                : lag + " (set, but ignored - only applies to WAV)";
        }

        private SupportedStreamFormat SafeFormat()
        {
            try { return GetSelectedStreamFormat(); }
            catch (InvalidOperationException) { return SupportedStreamFormat.Wav_16bit; }
        }

        private string? SafeFormatName()
        {
            try { return GetSelectedStreamFormat().ToString(); }
            catch (InvalidOperationException) { return null; }
        }

        private void BtnClipboardCopy_Click(object sender, EventArgs e)
        {
            if (log == null)
                return;

            if (!string.IsNullOrEmpty(log.ToString()))
            {
                try
                {
                    Clipboard.SetText(BuildDiagnosticsHeader() + log);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"{ex.Message}\r\n\r\nPlease try again.");
                }
            }
        }

        private void BtnScan_Click(object sender, EventArgs e)
        {
            if (applicationLogic == null)
                return;

            applicationLogic.ScanForDevices();
        }

        public void SetAutoStart(bool autoStart)
        {
            if (chkAutoStart == null)
                return;

            chkAutoStart.Checked = autoStart;
        }

        public bool GetUseKeyboardShortCuts()
        {
            if (chkHook == null)
                return false;

            return chkHook.Checked;
        }

        public bool GetAutoStartDevices()
        {
            if (chkAutoStart == null)
                return false;

            return chkAutoStart.Checked;
        }

        public bool GetShowWindowOnStart()
        {
            if (chkShowWindowOnStart == null)
                return false;

            return chkShowWindowOnStart.Checked;
        }

        public bool GetAutoRestart()
        {
            if (chkAutoRestart == null)
                return false;

            return chkAutoRestart.Checked;
        }

        private void BtnResetSettings_Click(object sender, EventArgs e)
        {
            if (applicationLogic == null)
                return;

            applicationLogic.ResetSettings();
            pnlDevices.Controls.Clear();
        }

        public void DoDragDrop(object sender, DragEventArgs e)
        {
            if (e == null || pnlDevices == null)
                return;

            if (e.Data!.GetFormats().Length >= 1 &&
                e.Data.GetData(format: e.Data.GetFormats()[0]) is DeviceControl &&
                sender is DeviceControl deviceControl)
            {
                var draggingControl = (DeviceControl)e.Data.GetData(e.Data.GetFormats()[0])!;
                var droppingOnControl = deviceControl;
                var indexDrop = pnlDevices.Controls.GetChildIndex(droppingOnControl);

                pnlDevices.Controls.SetChildIndex(draggingControl, indexDrop);
            }
        }

        private void ChkShowLagControl_CheckedChanged(object sender, EventArgs e)
        {
            if (chkShowLagControl == null)
                return;

            ShowLagControl(chkShowLagControl.Checked);
        }

        public bool? GetShowLagControl()
        {
            if (chkShowLagControl == null)
                return false;

            return chkShowLagControl.Checked;
        }

        public int? GetLagValue()
        {
            if (trbLag == null)
                return 1000;

            return trbLag.Value;
        }

        public void SetStreamFormat(SupportedStreamFormat format)
        {
            if (cmbStreamFormat == null)
                return;

            if (InvokeRequired)
            {
                Invoke(new Action<SupportedStreamFormat>(SetStreamFormat), new object[] { format });
                return;
            }
            if (IsDisposed) return;

            FillStreamFormats();
            for (int i = 0; i < cmbStreamFormat.Items.Count; i++)
            {
                if ((SupportedStreamFormat)((ComboboxItem)cmbStreamFormat.Items[i]!).Value == format)
                    cmbStreamFormat.SelectedIndex = i;
            }
            SetStreamFormat();
        }

        public void GetStreamFormat()
        {
            if (InvokeRequired)
            {
                Invoke(new Action(GetStreamFormat));
                return;
            }
            if (IsDisposed) return;

            SetStreamFormat();
        }

        public SupportedStreamFormat GetSelectedStreamFormat()
        {
            if (InvokeRequired)
            {
                return Invoke(GetSelectedStreamFormat);
            }
            if (IsDisposed) return SupportedStreamFormat.Mp3_320;

            try
            {
                return (SupportedStreamFormat)((ComboboxItem)cmbStreamFormat.SelectedItem!).Value;
            }
            catch (Exception)
            {
                return SupportedStreamFormat.Mp3_320;
            }
        }

        private void CmbStreamFormat_SelectedIndexChanged(object sender, EventArgs e)
        {
            SetStreamFormat();
        }

        private void SetStreamFormat()
        {
            if (cmbStreamFormat == null || applicationLogic == null)
                return;

            if (cmbStreamFormat.SelectedItem != null)
            {
                var format = (SupportedStreamFormat)((ComboboxItem)cmbStreamFormat.SelectedItem).Value;
                applicationLogic.SetStreamFormat(format);
                captureEngine.Apply(BuildCaptureSettings());
                Classes.Theme.CurrentFormatLabel = Classes.Theme.FormatPillText(format);
                RefreshDeviceCards();
            }
        }

        private void RefreshDeviceCards()
        {
            if (pnlDevices == null) return;
            foreach (Control c in pnlDevices.Controls)
                if (c is UserControls.DeviceControl dc) dc.Invalidate();
        }

        private void CmbLanguage_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbLanguage == null)
                return;

            if (cmbLanguage.SelectedItem is LanguageItem item
                && !string.Equals(item.Code, Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase))
                SetCulture(item.Code);
        }

        public void SetCulture(string culture)
        {
            if (applicationLogic == null)
                return;

            CultureInfo ci = new CultureInfo(culture);
            Thread.CurrentThread.CurrentCulture = ci;
            Thread.CurrentThread.CurrentUICulture = ci;
            CultureInfo.DefaultThreadCurrentCulture = ci;
            CultureInfo.DefaultThreadCurrentUICulture = ci;
            Classes.ArtworkRenderer.Invalidate();
            Classes.RoomPresets.Invalidate();
            ApplyLocalization();
            applicationLogic.SetCulture(culture);
        }

        private void BtnClearLog_Click(object sender, EventArgs e)
        {
            if (txtLog == null || log == null)
                return;

            txtLog.Clear();
            log.Clear();
        }

        public void SetLogDeviceCommunication(bool logDeviceCommunication)
        {
            if (chkLogDeviceCommunication == null || tabControl == null)
                return;

            chkLogDeviceCommunication.Checked = logDeviceCommunication;
            logDeviceCommunicationEnabled = logDeviceCommunication;
            tabStrip?.SetTabShown(tabPageLog, logDeviceCommunication);
            ApplyTheme(null, GetDarkMode());
        }

        public bool GetLogDeviceCommunication()
        {
            if (chkLogDeviceCommunication == null)
                return false;

            return chkLogDeviceCommunication.Checked;
        }

        public void SetStartApplicationWhenWindowsStarts(bool value)
        {
            chkStartApplicationWhenWindowsStarts.Checked = value;
        }

        public bool GetStartApplicationWhenWindowsStarts()
        {
            return chkStartApplicationWhenWindowsStarts.Checked;
        }

        private void ChkLogDeviceCommunication_CheckedChanged(object sender, EventArgs e)
        {
            if (chkLogDeviceCommunication == null)
                return;

            SetLogDeviceCommunication(chkLogDeviceCommunication.Checked);
        }

        private void CheckForNewVersion(string currentVersion)
        {
            try
            {
                applicationLogic.StartTask(async () => {
                    try
                    {
                        var url = "https://api.github.com/repos/finflowly/KlangHub/releases/latest";
                        using (var handler = new HttpClientHandler())
                        {
                            handler.UseProxy = false;

                            using (var client = new HttpClient(handler))
                            {
                                client.DefaultRequestHeaders.Add("KeepAlive", "false");
                                client.DefaultRequestHeaders.Add("User-Agent", "finflowly/KlangHub");

                                var response = await client.GetAsync(new Uri(url));
                                response.EnsureSuccessStatusCode();

                                var responseBody = await response.Content.ReadAsStringAsync();

                                var doc = JsonDocument.Parse(responseBody);
                                var tag = doc.RootElement.GetProperty("tag_name").GetString();
                                var latestRelease = (tag ?? string.Empty).TrimStart('v', 'V');
                                if (KlangHub.Core.Diagnostics.ReleaseVersion.IsNewer(tag, currentVersion))
                                {
                                    var latestReleaseUrl = doc.RootElement.GetProperty("html_url").GetString()!;
                                    ShowLatestRelease(latestRelease, latestReleaseUrl);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.Log($"CheckForNewVersion: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                logger.Log($"CheckForNewVersion: {ex.Message}");
            }
        }

        private void ShowLatestRelease(string latestRelease, string latestReleaseUrl)
        {
            if (lblNewReleaseAvailable == null)
                return;

            if (IsDisposed) return;
            if (InvokeRequired)
            {
                Invoke(new Action<string, string>(ShowLatestRelease), new object[] { latestRelease, latestReleaseUrl });
                return;
            }

            lblNewReleaseAvailable.Text = $"{Properties.Strings.Label_NewVersionAvailable} ({latestRelease})";
            var link = new LinkLabel.Link
            {
                LinkData = latestReleaseUrl
            };
            lblNewReleaseAvailable.Links.Add(link);
            lblNewReleaseAvailable.Visible = true;
        }

        private void LblNewReleaseAvailable_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (e == null)
                return;

            OpenUrl((e.Link!.LinkData as string)!);
        }

        private void ChkStartApplicationWhenWindowsStarts_CheckedChanged(object sender, EventArgs e)
        {
            try
            {
                WindowsStartup.StartApplicationWhenWindowsStarts(
                    chkStartApplicationWhenWindowsStarts.Checked, "KlangHub", System.Windows.Forms.Application.ExecutablePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void FillFilterDevices()
        {
            if (cmbFilterDevices == null)
                return;

            if (cmbFilterDevices.Items.Count == 0)
            {
                cmbFilterDevices.Items.Add(new ComboboxItem(FilterDevicesEnum.ShowAll));
                cmbFilterDevices.Items.Add(new ComboboxItem(FilterDevicesEnum.DevicesOnly));
                cmbFilterDevices.Items.Add(new ComboboxItem(FilterDevicesEnum.GroupsOnly));
                cmbFilterDevices.SelectedIndex = 0;
            }
        }

        public void SetFilterDevices(FilterDevicesEnum value)
        {
            if (cmbFilterDevices == null)
                return;

            FillFilterDevices();
            for (int i = 0; i < cmbFilterDevices.Items.Count; i++)
            {
                if ((FilterDevicesEnum)((ComboboxItem)cmbFilterDevices.Items[i]!).Value == value)
                    cmbFilterDevices.SelectedIndex = i;
            }
            ApplyFilter(value);
        }

        public FilterDevicesEnum? GetFilterDevices()
        {
            if (cmbFilterDevices == null)
                return null;

            return (FilterDevicesEnum)((ComboboxItem)cmbFilterDevices.SelectedItem!).Value;
        }

        private void CmbFilterDevices_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbFilterDevices?.SelectedItem == null)
                return;

            ApplyFilter((FilterDevicesEnum)((ComboboxItem)cmbFilterDevices.SelectedItem).Value);
        }

        private void ApplyFilter(FilterDevicesEnum value)
        {
            if (pnlDevices == null)
                return;

            if (InvokeRequired)
            {
                Invoke(new Action<FilterDevicesEnum>(ApplyFilter), new object[] { value });
                return;
            }

            foreach (var dc in pnlDevices.Controls.OfType<DeviceControl>())
                dc.Visible = FilterDevices.ShowFilterDevices(dc.IsGroup, value);
        }

        public void SetStartLastUsedDevices(bool value)
        {
            if (chkAutoStartLastUsed == null)
                return;

            chkAutoStartLastUsed.Checked = value;
        }

        public bool? GetStartLastUsedDevices()
        {
            if (chkAutoStartLastUsed == null)
                return false;

            return chkAutoStartLastUsed.Checked;
        }

        public void SetSize(Size size)
        {
            logger.Log($"Set size, height: {size.Height} width: {size.Width}");
            Height = size.Height;
            Width = size.Width;
        }

        public Size GetSize()
        {
            return windowSize;
        }

        public void SetPosition(int? left, int? top)
        {
            if (left.HasValue && top.HasValue)
            {
                Left = left.Value;
                Top = top.Value;
            }
            else
            {
                StartPosition = FormStartPosition.CenterScreen;
            }
        }

        public int GetLeft()
        {
            if (WindowState == FormWindowState.Normal)
                return Left;
            else
                return RestoreBounds.Left;
        }

        public int GetTop()
        {
            if (WindowState == FormWindowState.Normal)
                return Top;
            else
                return RestoreBounds.Top;
        }

        public const string HelpUrl =
            "https://github.com/finflowly/KlangHub/blob/master/docs/GETTING-STARTED.md";

        private void LinkHelp_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (e == null)
                return;

            OpenUrl(HelpUrl);
        }

        private void OpenUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed)
                || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
            {
                logger.Log($"OpenUrl: refused a link that is not http or https.");
                return;
            }

            ProcessStartInfo psInfo = new ProcessStartInfo
            {
                FileName = parsed.AbsoluteUri,
                UseShellExecute = true
            };
            try
            {
                Process.Start(psInfo);
            }
            catch (Exception)
            {
                MessageBox.Show($"There was an error opening the url {psInfo.FileName}");
            }
        }

        private void MainForm_Resize(object sender, EventArgs e)
        {
            if (Size.Width >= 50 && Size.Height >= 50)
                windowSize = Size;
        }

        public void ShowWavMeterValue(byte[] data)
        {
            try
            {
                var maximum = 0f;
                for (int index = 0; index < data.Length; index += 2)
                {
                    var sample = (short)((data[index + 1] << 8) | data[index + 0]);
                    var sample32 = sample / 32768f;
                    if (sample32 > maximum)
                        maximum = sample32;
                }
                volumeMeter.Amplitude = maximum;
            }
            catch (Exception ex)
            {
                logger.Log(ex, "MainFrom.ViewWav");
            }
        }

        public void SetExtraBufferInSeconds(int extraBufferInSecondsIn)
        {
            if (cmbBufferInSeconds == null)
                return;

            FillBufferSeconds();
            for (int i = 0; i < cmbBufferInSeconds.Items.Count; i++)
            {
                if (SecondsOf(cmbBufferInSeconds.Items[i]) == extraBufferInSecondsIn)
                    cmbBufferInSeconds.SelectedIndex = i;
            }
        }

        public int? GetExtraBufferInSeconds()
        {
            if (cmbBufferInSeconds == null)
                return KlangHub.Core.Models.RecommendedDefaults.ExtraBufferSeconds;

            return SecondsOf(cmbBufferInSeconds.SelectedItem);
        }

        private static int SecondsOf(object? item) => item switch
        {
            ComboboxItem { Value: int seconds } => seconds,
            _ => KlangHub.Core.Models.RecommendedDefaults.ExtraBufferSeconds,
        };

        private void CmbBufferInSeconds_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (cmbBufferInSeconds == null || devices == null)
                return;

            devices.SetExtraBufferInSeconds(SecondsOf(cmbBufferInSeconds.SelectedItem));
        }

        public void SetRecordingDeviceID(string? recordingDeviceIDIn)
        {
            previousRecordingDeviceID = recordingDeviceIDIn;
            isRecordingDeviceSelected = false;
        }

        public string GetRecordingDeviceID()
        {
            try
            {
                if (cmbRecordingDevice.Items.Count == 0 || cmbRecordingDevice.SelectedItem == null)
                    return null!;

                return ((AudioCaptureDevice)cmbRecordingDevice.SelectedItem).Id;
            }
            catch (Exception)
            {
            }

            return null!;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (components != null)
                {
                    components.Dispose();
                }
            }
            base.Dispose(disposing);
            captureEngine?.Dispose();
            wavGenerator?.Dispose();
            deviceLogFile?.Dispose();
        }

        private void ChkAutoMute_CheckedChanged(object sender, EventArgs e)
        {
            SetAutoMute(chkAutoMute.Checked);
        }

        public void SetAutoMute(bool autoMute)
        {
            if (chkLogDeviceCommunication == null || tabControl == null)
                return;

            chkAutoMute.Checked = autoMute;
        }

        public bool GetAutoMute()
        {
            if (chkAutoMute == null)
                return false;

            return chkAutoMute.Checked;
        }

        public void RestartRecording()
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RestartRecording));
                return;
            }
            if (IsDisposed) return;

            captureEngine.Apply(BuildCaptureSettings());
        }

        public void SetMinimizeToTray(bool minimizeToTray)
        {
            if (chkMinimizeToTray == null)
                return;

            chkMinimizeToTray.Checked = minimizeToTray;
        }

        public bool GetMinimizeToTray()
        {
            if (chkMinimizeToTray == null)
                return false;

            return chkMinimizeToTray.Checked;
        }

        public void SetConvertMultiChannelToStereo(bool convertMultiChannelToStereo)
        {
            if (chkConvertMultiChannelToStereo == null)
                return;

            chkConvertMultiChannelToStereo.Checked = convertMultiChannelToStereo;
        }

        public bool GetConvertMultiChannelToStereo()
        {
            if (chkConvertMultiChannelToStereo == null)
                return false;

            return chkConvertMultiChannelToStereo.Checked;
        }

        public void SetDarkMode(bool darkmode)
        {
            if (chkDarkMode != null)
                chkDarkMode.Checked = true;
            ApplyTheme(null, true);
        }

        public bool GetDarkMode()
        {
            return true;
        }

        public void SetIP4AddressUsed(string ip4Address)
        {
            if (cmbIP4AddressUsed == null || string.IsNullOrEmpty(ip4Address))
                return;

            for (int i = 0; i < cmbIP4AddressUsed.Items.Count; i++)
            {
                var ipAddress = cmbIP4AddressUsed.Items[i]!.ToString();
                if (ip4Address == ipAddress)
                {
                    if (cmbIP4AddressUsed.SelectedIndex != i)
                    {
                        cmbIP4AddressUsed.SelectedIndex = i;
                    }
                }
            }
        }

        public string GetIP4AddressUsed()
        {
            if (cmbIP4AddressUsed.Items.Count == 0 || cmbIP4AddressUsed.SelectedItem == null)
                return string.Empty;

            return cmbIP4AddressUsed.SelectedItem.ToString()!;
        }

        public void ApplyTheme(Control? item, bool darkmode)
        {
            if (item == null)
            {
                item = this;
                BackColor = darkmode ? Classes.Theme.Ink : SystemColors.Control;
                ForeColor = darkmode ? Classes.Theme.Ivory : Color.Black;
                if (IsHandleCreated) Classes.DwmChrome.Apply(this, darkmode);
                else HandleCreated += (s, e) => Classes.DwmChrome.Apply(this, darkmode);
            }

            foreach (var control in item.Controls)
            {
                DoApplyTheme(control, darkmode);
                ApplyTheme((Control)control, darkmode);
            }
        }

        private void DoApplyTheme(object item, bool darkmode)
        {
            var ink = darkmode ? Classes.Theme.Ink : Color.White;
            var surface = darkmode ? Classes.Theme.Surface : SystemColors.Control;
            var recessed = darkmode ? Classes.Theme.Ink2 : SystemColors.Window;
            var text = darkmode ? Classes.Theme.Ivory : Color.Black;
            var subtle = darkmode ? Classes.Theme.Slate : SystemColors.GrayText;

            switch (item)
            {
                case DeviceControl:
                    return;
                case UserControls.CardPanel:
                case UserControls.HairLine:
                case UserControls.FieldFrame:
                case UserControls.PillButton:
                case UserControls.ConsoleTabStrip:
                    return;
                case GroupBox gb:
                    gb.BackColor = ink; gb.ForeColor = subtle;
                    break;
                case UserControls.DarkTextBox dtb:
                    dtb.BackColor = Classes.Theme.Ink2; dtb.ForeColor = text;
                    break;
                case TextBox tb:
                    tb.BackColor = recessed; tb.ForeColor = text;
                    tb.BorderStyle = darkmode ? BorderStyle.FixedSingle : BorderStyle.Fixed3D;
                    break;
                case LinkLabel ll:
                    ll.BackColor = ink; ll.LinkColor = Classes.Theme.Amber;
                    ll.ActiveLinkColor = Classes.Theme.Ivory; ll.VisitedLinkColor = Classes.Theme.AmberDim;
                    break;
                case CheckBox chk:
                    chk.BackColor = Color.Transparent; chk.ForeColor = text; chk.FlatStyle = FlatStyle.Flat;
                    chk.FlatAppearance.BorderColor = Classes.Theme.Line;
                    break;
                case UserControls.DarkComboBox dcb:
                    dcb.BackColor = Classes.Theme.Ink2; dcb.ForeColor = text;
                    break;
                case ComboBox cb:
                    cb.BackColor = surface; cb.ForeColor = text; cb.FlatStyle = FlatStyle.Flat;
                    break;
                case FlowLayoutPanel flp when flp.Parent is not DeviceControl:
                    flp.BackColor = ink; flp.ForeColor = text;
                    break;
                case Panel pnl when pnl.Tag as string == "backdrop":
                case FlowLayoutPanel flp2 when flp2.Tag as string == "backdrop":
                    return;
                case Panel pnl2 when pnl2.Parent is not DeviceControl && pnl2.Parent is not UserControls.CardPanel:
                    pnl2.BackColor = ink; pnl2.ForeColor = text;
                    break;
                case Button btn when btn.Parent is not DeviceControl:
                    btn.BackColor = surface; btn.ForeColor = text;
                    btn.FlatStyle = FlatStyle.Flat;
                    btn.FlatAppearance.BorderColor = Classes.Theme.Line;
                    btn.FlatAppearance.MouseOverBackColor = darkmode ? Classes.Theme.Raised : SystemColors.ControlLight;
                    btn.UseVisualStyleBackColor = false;
                    break;
                case Label lbl when lbl.Parent is not DeviceControl && lbl.Name != "lblSectionSound" && lbl.Name != "lblSectionBehavior":
                    lbl.BackColor = Color.Transparent;
                    if (lbl.Tag as string != "keep-fg") lbl.ForeColor = subtle;
                    break;
            }
        }

        private bool premiumChromeApplied;

        private void SetupPremiumChrome()
        {
            if (tabPageMain == null || premiumChromeApplied)
                return;
            premiumChromeApplied = true;

            Resize += (s, e) => RepaintBackdrop();
            ResizeEnd += (s, e) => RepaintBackdrop();
            grpVolume.Height = 64;
            ThemeGroupBoxBorder(grpVolume);
            ThemeGroupBoxBorder(grpDevices);
            ThemeGroupBoxBorder(grpLag);
            ThemeGroupBoxBorder(grpOptions);
            pnlDevices.BackColor = Classes.Theme.Ink;
            Classes.DwmChrome.UseDarkScrollbars(pnlDevices);
            pnlDevices.Resize += (s, e) => ResizeRoomBars();
            pnlDevices.ControlAdded += (s, e) => { if (groupByRoom && e.Control is DeviceControl) BeginInvoke(new Action(RebuildDeviceLayout)); };
            pnlDevices.ControlRemoved += (s, e) => { if (groupByRoom && e.Control is DeviceControl) BeginInvoke(new Action(RebuildDeviceLayout)); };
            EnableBackdrop(tabPageMain);
            EnableBackdrop(tabPageOptions);
            EnableBackdrop(tabPageLog);
            EnableBackdrop(pnlDevices);
            pnlVolumeAllButtons.BackColor = Color.Transparent;
            pnlVolumeAllButtons.Tag = "backdrop";
            SetupComboBoxDarkDraw(this);

            var icon = Classes.Theme.LoadAppIcon();
            if (icon != null) Icon = icon;

            if (volumeMeter != null) { volumeMeter.BackColor = Classes.Theme.Ink2; volumeMeter.ForeColor = Classes.Theme.Amber; }
            if (pnlVolumeMeter != null) pnlVolumeMeter.Visible = false;

            SetupMasterVolumeFader();
            SetupRoomSummary();
            SetupTabStrip();
            SetupSettingsPage();
        }

        private System.Windows.Forms.Timer? roomSummaryTimer;
        private Label? lblRoomSummaryTitle, lblRoomSummarySubtitle;

        private void SetupRoomSummary()
        {
            if (grpVolume == null || grpVolume.Controls.ContainsKey("pnlRoomSummary"))
                return;

            grpVolume.Text = string.Empty;

            lblRoomSummaryTitle = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Height = 22,
                Font = new Font(Classes.Theme.Name.FontFamily, 11.5f, Classes.Theme.Name.Style),
                ForeColor = Classes.Theme.Ivory,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Tag = "keep-fg",
            };
            lblRoomSummarySubtitle = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Height = 18,
                Font = Classes.Theme.Small,
                ForeColor = Classes.Theme.Slate,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Tag = "keep-fg",
            };
            var stack = new FlowLayoutPanel
            {
                Name = "pnlRoomSummary",
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(6, 6, 24, 4),
                BackColor = Color.Transparent,
            };
            stack.Controls.Add(lblRoomSummaryTitle);
            stack.Controls.Add(lblRoomSummarySubtitle);
            stack.Margin = new Padding(2, 8, 24, 4);
            stack.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            grpVolume.Controls.Add(stack);
            stack.Location = new Point(4, 10);
            stack.BringToFront();

            RefreshRoomSummary();
            roomSummaryTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            roomSummaryTimer.Tick += (s, e) => RefreshRoomSummary();
            roomSummaryTimer.Start();
        }

        private void RefreshRoomSummary()
        {
            if (lblRoomSummaryTitle == null || lblRoomSummarySubtitle == null) return;
            var (total, playing, groups, roomCount) = CountDevices();

            string scope = Properties.Strings.Label_RoomSummaryTitle_Text;
            string? nowPlaying = playing == 0 ? null
                : playing == 1 ? Properties.Strings.Label_RoomSummaryPlayingOne_Text
                : string.Format(Properties.Strings.Label_RoomSummaryPlayingMany_Text, playing);

            lblRoomSummaryTitle.Text = nowPlaying == null
                ? scope
                : FirstThatFits(lblRoomSummaryTitle, new[] { $"{scope} · {nowPlaying}", nowPlaying });

            if (total == 0)
            {
                lblRoomSummarySubtitle.Text = Properties.Strings.Label_RoomSummaryEmpty_Text;
                return;
            }

            string devices = total == 1
                ? Properties.Strings.Label_RoomSummaryDevicesOne_Text
                : string.Format(Properties.Strings.Label_RoomSummaryDevicesMany_Text, total);
            string? rooms = roomCount == 0 ? null
                : roomCount == 1 ? Properties.Strings.Label_RoomSummaryRoomsOne_Text
                : string.Format(Properties.Strings.Label_RoomSummaryRoomsMany_Text, roomCount);
            string? groupsText = groups == 0 ? null
                : groups == 1 ? Properties.Strings.Label_RoomSummaryGroupsOne_Text
                : string.Format(Properties.Strings.Label_RoomSummaryGroupsMany_Text, groups);
            string quality = IsLosslessFormat()
                ? Properties.Strings.Label_RoomSummaryLossless_Text
                : Properties.Strings.Label_RoomSummaryCompressed_Text;

            static string Join(params string?[] parts)
                => string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));

            lblRoomSummarySubtitle.Text = FirstThatFits(lblRoomSummarySubtitle, new[]
            {
                Join(devices, rooms, groupsText, Classes.Theme.CurrentFormatLabel, quality),
                Join(devices, rooms, groupsText, Classes.Theme.CurrentFormatLabel),
                Join(devices, rooms, Classes.Theme.CurrentFormatLabel),
                Join(devices, rooms),
                devices,
            });
        }

        private static string FirstThatFits(Label label, string[] candidates)
        {
            int available = label.Width - 4;
            if (available <= 0)
                return candidates[^1];

            using var g = label.CreateGraphics();
            foreach (var candidate in candidates)
            {
                var size = TextRenderer.MeasureText(g, candidate, label.Font, new Size(int.MaxValue, int.MaxValue),
                                                    TextFormatFlags.NoPadding);
                if (size.Width <= available)
                    return candidate;
            }
            return candidates[^1];
        }

        private static bool IsLosslessFormat() =>
            !Classes.Theme.CurrentFormatLabel.StartsWith("MP3", StringComparison.OrdinalIgnoreCase);

        private readonly List<UserControls.RoomBarControl> roomBars = new();
        private bool groupByRoom;

        public bool GetGroupByRoom() => groupByRoom;

        public void SetGroupByRoom(bool value)
        {
            if (groupByRoom == value) return;
            groupByRoom = value;
            if (btnGroupRooms != null) btnGroupRooms.Primary = value;
            RebuildDeviceLayout();
        }

        private IReadOnlyList<DeviceControl> DevicesInRoom(string room) =>
            pnlDevices.Controls.OfType<DeviceControl>()
                .Where(d => d.Visible && string.Equals(RoomOf(d), room, StringComparison.CurrentCultureIgnoreCase))
                .ToList();

        private static string RoomOf(DeviceControl d) =>
            string.IsNullOrWhiteSpace(d.Room) ? Properties.Strings.Room_Unassigned_Text : d.Room!.Trim();

        private void RebuildDeviceLayout()
        {
            if (pnlDevices == null || IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(RebuildDeviceLayout)); return; }

            pnlDevices.SuspendLayout();
            try
            {
                foreach (var bar in roomBars)
                {
                    pnlDevices.Controls.Remove(bar);
                    bar.Dispose();
                }
                roomBars.Clear();

                var cards = pnlDevices.Controls.OfType<DeviceControl>().ToList();
                foreach (var c in cards) pnlDevices.SetFlowBreak(c, false);

                if (!groupByRoom)
                    return;

                string unassigned = Properties.Strings.Room_Unassigned_Text;
                var rooms = cards.Where(c => c.Visible).Select(RoomOf).Distinct(StringComparer.CurrentCultureIgnoreCase)
                    .OrderBy(r => string.Equals(r, unassigned, StringComparison.CurrentCultureIgnoreCase) ? 1 : 0)
                    .ThenBy(r => r, StringComparer.CurrentCulture)
                    .ToList();

                int index = 0;
                foreach (var room in rooms)
                {
                    string captured = room;
                    var bar = new UserControls.RoomBarControl(captured, () => DevicesInRoom(captured));
                    bar.RoomChanged += (s, e) => RefreshRoomSummary();
                    roomBars.Add(bar);

                    pnlDevices.Controls.Add(bar);
                    pnlDevices.Controls.SetChildIndex(bar, index++);
                    pnlDevices.SetFlowBreak(bar, true);
                    SizeRoomBar(bar);

                    var inRoom = cards.Where(c => c.Visible && string.Equals(RoomOf(c), captured, StringComparison.CurrentCultureIgnoreCase)).ToList();
                    foreach (var card in inRoom)
                        pnlDevices.Controls.SetChildIndex(card, index++);
                    if (inRoom.Count > 0)
                        pnlDevices.SetFlowBreak(inRoom[^1], true);
                }
            }
            finally
            {
                pnlDevices.ResumeLayout(true);
                pnlDevices.Invalidate(true);
            }
        }

        private void SizeRoomBar(UserControls.RoomBarControl bar)
        {
            int available = pnlDevices.ClientSize.Width - bar.Margin.Horizontal - 4;
            bar.Width = Math.Max(280, available);
        }

        private void ResizeRoomBars()
        {
            foreach (var bar in roomBars) SizeRoomBar(bar);
        }

        private UserControls.CardPanel? cardSound, cardBehavior, cardReceiver, cardNowPlaying;
        private UserControls.DarkTextBox? txtReceiverAppId;
        private UserControls.DarkTextBox? txtNowPlayingFile;
        private UserControls.ToggleSwitch? chkReadFileTags, chkReadWindowsNowPlaying;
        private Panel? settingsScroll;

        private void SetupSettingsPage()
        {
            if (tabPageOptions == null || settingsScroll != null)
                return;

            grpOptions.Visible = false;
            tabPageOptions.Controls.Remove(grpOptions);

            settingsScroll = new Panel
            {
                Name = "pnlSettingsScroll",
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Classes.Theme.Ink,
            };
            tabPageOptions.Controls.Add(settingsScroll);
            Classes.DwmChrome.UseDarkScrollbars(settingsScroll);
            EnableBackdrop(settingsScroll);

            cardSound = BuildSoundCard();
            cardBehavior = BuildBehaviorCard();
            cardNowPlaying = BuildNowPlayingCard();
            cardReceiver = BuildReceiverCard();
            var footer = BuildSettingsFooter();

            settingsScroll.Controls.Add(footer);
            settingsScroll.Controls.Add(Spacer(16));
            settingsScroll.Controls.Add(cardReceiver);
            settingsScroll.Controls.Add(Spacer(16));
            settingsScroll.Controls.Add(cardNowPlaying);
            settingsScroll.Controls.Add(Spacer(16));
            settingsScroll.Controls.Add(cardBehavior);
            settingsScroll.Controls.Add(Spacer(16));
            settingsScroll.Controls.Add(cardSound);
            settingsScroll.Controls.Add(Spacer(4));

            settingsScroll.Resize += (s, e) => ClampSettingsWidth();
            ClampSettingsWidth();
        }

        private void ClampSettingsWidth()
        {
            if (settingsScroll == null) return;
            int slack = Math.Max(0, settingsScroll.ClientSize.Width - 920);
            var want = new Padding(0, 0, slack, 8);
            if (settingsScroll.Padding != want) settingsScroll.Padding = want;
        }

        private static Panel Spacer(int h) =>
            new Panel { Dock = DockStyle.Top, Height = h, BackColor = Color.Transparent, Tag = "backdrop" };

        private UserControls.CardPanel BuildSoundCard()
        {
            var card = new UserControls.CardPanel
            {
                Name = "cardSound",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(22, 46, 22, 20),
                Caption = Properties.Strings.Label_Section_Sound_Text,
            };

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 226));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            AddField(grid, lblIpAddressUsed, WrapField(cmbIP4AddressUsed));
            AddField(grid, lblDevice, WrapField(cmbRecordingDevice));
            AddField(grid, lblStreamFormat, WrapField(cmbStreamFormat));
            AddField(grid, lblLanguage, WrapField(cmbLanguage));
            AddField(grid, lblFilterDevices, WrapField(cmbFilterDevices));
            AddField(grid, lblBufferInSeconds, WrapField(cmbBufferInSeconds));
            AddField(grid, lblStreamTitle, WrapField(txtStreamTitle));

            card.Controls.Add(grid);
            return card;
        }

        private UserControls.FieldFrame WrapField(Control input)
        {
            var well = new UserControls.FieldFrame { Margin = new Padding(0, 5, 0, 5), Padding = new Padding(0) };
            input.Parent?.Controls.Remove(input);
            if (input is TextBox tb) { tb.BorderStyle = BorderStyle.None; tb.Multiline = false; }
            input.BackColor = Classes.Theme.Ink2;
            input.ForeColor = Classes.Theme.Ivory;
            input.Font = Classes.Theme.Body;
            input.Dock = DockStyle.None;
            well.Controls.Add(input);

            void Fit()
            {
                if (input is UserControls.DarkComboBox combo)
                {
                    combo.Width = well.ClientSize.Width;
                    combo.Top = Math.Max(0, (well.ClientSize.Height - combo.Height) / 2);
                    combo.Left = 0;
                    combo.ClipToWell();
                }
                else
                {
                    input.SetBounds(12, Math.Max(0, (well.ClientSize.Height - input.Height) / 2),
                                    Math.Max(10, well.ClientSize.Width - 24), input.Height);
                }
            }
            well.Resize += (s, e) => Fit();
            well.HandleCreated += (s, e) => Fit();
            Fit();

            input.GotFocus += (s, e) => { well.Focused2 = true; well.Invalidate(); };
            input.LostFocus += (s, e) => { well.Focused2 = false; well.Invalidate(); };
            return well;
        }

        private void AddField(TableLayoutPanel grid, Label label, Control field)
        {
            int row = grid.RowCount++;
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            label.Parent?.Controls.Remove(label);
            label.AutoSize = false;
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(0, 5, 16, 5);
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Font = Classes.Theme.Body;
            label.ForeColor = Classes.Theme.Slate;
            label.BackColor = Color.Transparent;
            label.Tag = "keep-fg";

            field.Parent?.Controls.Remove(field);
            field.Dock = DockStyle.Fill;
            field.Margin = new Padding(0, 5, 0, 5);

            grid.Controls.Add(label, 0, row);
            grid.Controls.Add(field, 1, row);
        }

        private UserControls.CardPanel BuildNowPlayingCard()
        {
            var card = new UserControls.CardPanel
            {
                Name = "cardNowPlaying",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(22, 46, 22, 20),
                Caption = Properties.Strings.Label_Section_NowPlaying_Text,
            };

            chkReadFileTags = NowPlayingToggle("chkReadFileTags", Properties.Strings.Check_ReadFileTags_Text);
            chkReadWindowsNowPlaying = NowPlayingToggle("chkReadWindowsNowPlaying", Properties.Strings.Check_ReadWindowsNowPlaying_Text);

            var stack = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
            };
            stack.Controls.Add(chkReadWindowsNowPlaying);
            stack.Controls.Add(new UserControls.HairLine());
            stack.Controls.Add(chkReadFileTags);

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 6, 0, 0),
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 226));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            txtNowPlayingFile = new UserControls.DarkTextBox { MaxLength = 260 };
            txtNowPlayingFile.TextChanged += (s, e) => applicationLogic?.ApplyNowPlayingOptions();

            var browse = new UserControls.PillButton
            {
                Text = Properties.Strings.Button_BrowseNowPlaying_Text,
                Dock = DockStyle.Right,
                Width = 132,
                Margin = new Padding(8, 5, 0, 5),
            };
            browse.Click += (s, e) => BrowseForNowPlayingFile();

            var row = new Panel { BackColor = Color.Transparent, Margin = new Padding(0) };
            var well = WrapField(txtNowPlayingFile);
            well.Dock = DockStyle.Fill;
            well.Margin = new Padding(0);
            row.Controls.Add(well);
            row.Controls.Add(browse);

            AddField(grid, new Label { Text = Properties.Strings.Label_NowPlayingFile_Text, UseMnemonic = false }, row);

            var hint = new Label
            {
                Name = "lblNowPlayingHint",
                Text = Properties.Strings.Label_NowPlayingHint_Text,
                UseMnemonic = false,
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 52,
                Padding = new Padding(0, 8, 0, 0),
                Font = Classes.Theme.Small,
                ForeColor = Classes.Theme.Slate2,
                BackColor = Color.Transparent,
                Tag = "keep-fg",
            };

            card.Controls.Add(hint);
            card.Controls.Add(grid);
            card.Controls.Add(stack);
            return card;
        }

        private UserControls.ToggleSwitch NowPlayingToggle(string name, string text)
        {
            var toggle = new UserControls.ToggleSwitch
            {
                Name = name,
                Text = text,
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 38,
                Margin = new Padding(0),
                Checked = true,
                UseMnemonic = false,
            };
            toggle.CheckedChanged += (s, e) => applicationLogic?.ApplyNowPlayingOptions();
            return toggle;
        }

        private void BrowseForNowPlayingFile()
        {
            using var dialog = new OpenFileDialog
            {
                CheckFileExists = false,
                Title = Properties.Strings.Label_NowPlayingFile_Text,
            };

            if (!string.IsNullOrWhiteSpace(txtNowPlayingFile?.Text))
            {
                try { dialog.InitialDirectory = System.IO.Path.GetDirectoryName(txtNowPlayingFile.Text) ?? string.Empty; }
                catch (Exception) {  }
            }

            if (dialog.ShowDialog(this) == DialogResult.OK && txtNowPlayingFile != null)
                txtNowPlayingFile.Text = dialog.FileName;
        }

        public bool GetReadFileTags() => chkReadFileTags?.Checked ?? true;

        public bool GetReadWindowsNowPlaying() => chkReadWindowsNowPlaying?.Checked ?? true;

        public string GetNowPlayingFilePath() => txtNowPlayingFile?.Text?.Trim() ?? string.Empty;

        public void SetNowPlayingSettings(bool readFileTags, bool readWindowsNowPlaying, string filePath)
        {
            if (chkReadFileTags != null) chkReadFileTags.Checked = readFileTags;
            if (chkReadWindowsNowPlaying != null) chkReadWindowsNowPlaying.Checked = readWindowsNowPlaying;
            if (txtNowPlayingFile != null) txtNowPlayingFile.Text = filePath ?? string.Empty;
        }

        private UserControls.CardPanel BuildReceiverCard()
        {
            var card = new UserControls.CardPanel
            {
                Name = "cardReceiver",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(22, 46, 22, 20),
                Caption = Properties.Strings.Label_Section_Receiver_Text,
            };

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 226));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            txtReceiverAppId = new UserControls.DarkTextBox { MaxLength = 32 };
            txtReceiverAppId.TextChanged += (s, e) =>
                Communication.CastReceiver.AppId = txtReceiverAppId.Text;
            var label = new Label { Text = Properties.Strings.Label_ReceiverAppId_Text, UseMnemonic = false };
            AddField(grid, label, WrapField(txtReceiverAppId));

            var hint = new Label
            {
                Text = Properties.Strings.Label_ReceiverAppIdHint_Text,
                UseMnemonic = false,
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 62,
                Padding = new Padding(0, 8, 0, 0),
                Font = Classes.Theme.Small,
                ForeColor = Classes.Theme.Slate2,
                BackColor = Color.Transparent,
                Tag = "keep-fg",
            };

            card.Controls.Add(hint);
            card.Controls.Add(grid);
            return card;
        }

        public string GetReceiverAppId() => txtReceiverAppId?.Text?.Trim() ?? string.Empty;

        public void SetReceiverAppId(string appId)
        {
            appId = (appId ?? string.Empty).Trim();
            if (txtReceiverAppId != null && txtReceiverAppId.Text != appId)
                txtReceiverAppId.Text = appId;

            Communication.CastReceiver.AppId = appId;
        }

        private UserControls.CardPanel BuildBehaviorCard()
        {
            var card = new UserControls.CardPanel
            {
                Name = "cardBehavior",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(22, 46, 22, 14),
                Caption = Properties.Strings.Label_Section_Behavior_Text,
            };

            var stack = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
            };

            var toggles = new UserControls.ToggleSwitch[]
            {
                chkHook, chkShowWindowOnStart, chkStartApplicationWhenWindowsStarts, chkAutoStart,
                chkAutoStartLastUsed, chkAutoRestart, chkLogDeviceCommunication, chkAutoMute,
                chkMinimizeToTray, chkConvertMultiChannelToStereo, chkShowLagControl, chkDarkMode,
            };
            bool seenVisible = false;
            for (int i = toggles.Length - 1; i >= 0; i--)
            {
                var t = toggles[i];
                t.Parent?.Controls.Remove(t);
                t.Dock = DockStyle.Top;
                t.AutoSize = false;
                t.Height = 38;
                t.Margin = new Padding(0);
                if (t.Visible && seenVisible) stack.Controls.Add(new UserControls.HairLine());
                stack.Controls.Add(t);
                if (t.Visible) seenVisible = true;
            }

            card.Controls.Add(stack);
            return card;
        }

        private Panel BuildSettingsFooter()
        {
            var footer = new Panel
            {
                Name = "pnlSettingsFooter",
                Dock = DockStyle.Top,
                Height = 112,
                BackColor = Color.Transparent,
                Tag = "backdrop",
            };

            btnResetSettings.Parent?.Controls.Remove(btnResetSettings);
            btnResetSettings.AutoSize = false;
            btnResetSettings.Size = new Size(214, 36);
            btnResetSettings.Location = new Point(0, 8);
            footer.Controls.Add(btnResetSettings);

            linkHelp.Parent?.Controls.Remove(linkHelp);
            linkHelp.AutoSize = true;
            linkHelp.Location = new Point(230, 17);
            linkHelp.Font = Classes.Theme.Body;
            linkHelp.LinkBehavior = LinkBehavior.HoverUnderline;
            linkHelp.TextAlign = ContentAlignment.MiddleLeft;
            footer.Controls.Add(linkHelp);

            lblNewReleaseAvailable.Parent?.Controls.Remove(lblNewReleaseAvailable);
            lblNewReleaseAvailable.AutoSize = true;
            lblNewReleaseAvailable.Dock = DockStyle.None;
            lblNewReleaseAvailable.Location = new Point(0, 58);
            lblNewReleaseAvailable.Padding = new Padding(0);
            lblNewReleaseAvailable.Font = Classes.Theme.Small;
            footer.Controls.Add(lblNewReleaseAvailable);

            lblVersion.Parent?.Controls.Remove(lblVersion);
            lblVersion.AutoSize = true;
            lblVersion.Dock = DockStyle.None;
            lblVersion.Location = new Point(0, 78);
            lblVersion.Padding = new Padding(0);
            lblVersion.Font = Classes.Theme.Small;
            lblVersion.ForeColor = Classes.Theme.Slate2;
            lblVersion.Tag = "keep-fg";
            footer.Controls.Add(lblVersion);

            var credit = new Label
            {
                Name = "lblCredit",
                Text = Properties.Strings.Label_Credit_Text,
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(0, 96),
                Font = new Font(Classes.Theme.Small.FontFamily, 8f, FontStyle.Italic),
                ForeColor = Classes.Theme.Slate2,
                BackColor = Color.Transparent,
                Tag = "keep-fg",
            };
            footer.Controls.Add(credit);
            return footer;
        }

        private UserControls.ConsoleTabStrip? tabStrip;
        private UserControls.PillButton? btnGroupRooms;

        private void SetupTabStrip()
        {
            if (tabControl == null || tabStrip != null)
                return;

            tabControl.BackColor = Classes.Theme.Ink;
            tabStrip = new UserControls.ConsoleTabStrip();
            tabStrip.AddTab(tabPageMain, Properties.Strings.Tab_Main_Text);
            tabStrip.AddTab(tabPageOptions, Properties.Strings.Tab_Options_Text);
            tabStrip.AddTab(tabPageLog, Properties.Strings.Tab_Log_Text);
            Controls.Add(tabStrip);
            tabStrip.SetTabShown(tabPageLog, chkLogDeviceCommunication?.Checked ?? false);

            if (txtLog != null) Classes.DwmChrome.UseDarkScrollbars(txtLog);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (tabStrip != null && (keyData & Keys.Control) == Keys.Control && (keyData & Keys.KeyCode) == Keys.Tab)
                if (tabStrip.StepSelection((keyData & Keys.Shift) == Keys.Shift ? -1 : 1))
                    return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void RefreshTabCaptions()
        {
            if (cardSound != null) { cardSound.Caption = Properties.Strings.Label_Section_Sound_Text; cardSound.Invalidate(); }
            if (cardBehavior != null) { cardBehavior.Caption = Properties.Strings.Label_Section_Behavior_Text; cardBehavior.Invalidate(); }
            if (cardReceiver != null) { cardReceiver.Caption = Properties.Strings.Label_Section_Receiver_Text; cardReceiver.Invalidate(); }
            if (cardNowPlaying != null) { cardNowPlaying.Caption = Properties.Strings.Label_Section_NowPlaying_Text; cardNowPlaying.Invalidate(); }
            if (chkReadFileTags != null) chkReadFileTags.Text = Properties.Strings.Check_ReadFileTags_Text;
            if (chkReadWindowsNowPlaying != null) chkReadWindowsNowPlaying.Text = Properties.Strings.Check_ReadWindowsNowPlaying_Text;
            RefreshRoomSummary();
            if (tabStrip == null) return;
            tabStrip.SetTabText(tabPageMain, Properties.Strings.Tab_Main_Text);
            tabStrip.SetTabText(tabPageOptions, Properties.Strings.Tab_Options_Text);
            tabStrip.SetTabText(tabPageLog, Properties.Strings.Tab_Log_Text);
        }

        private void SetupMasterVolumeFader()
        {
            if (pnlVolumeAllButtons == null || pnlVolumeAllButtons.Controls.ContainsKey("masterVolume"))
                return;

            btnVolumeUp.Visible = false;
            btnVolumeDown.Visible = false;
            btnVolumeMute.Visible = false;

            pnlVolumeAllButtons.Dock = DockStyle.Right;
            pnlVolumeAllButtons.FlowDirection = FlowDirection.RightToLeft;
            pnlVolumeAllButtons.WrapContents = false;
            btnScan.Margin = new Padding(10, 9, 4, 4);
            btnScan.AutoSize = false;
            btnScan.Size = new Size(168, 36);
            btnGroupRooms = new UserControls.PillButton
            {
                Name = "btnGroupRooms",
                Text = Properties.Strings.Button_GroupRooms_Text,
                AutoSize = false,
                Size = new Size(126, 36),
                Margin = new Padding(8, 9, 2, 4),
                Primary = groupByRoom,
            };
            btnGroupRooms.Click += (s, e) => SetGroupByRoom(!groupByRoom);
            pnlVolumeAllButtons.Controls.Add(btnGroupRooms);

            var master = new UserControls.MasterVolumeControl { Name = "masterVolume", Margin = new Padding(3, 9, 2, 4) };
            master.Size = new Size(152, 36);
            master.VolumeDragged += t => { foreach (Control c in pnlDevices.Controls) if (c is UserControls.DeviceControl dc) dc.ApplyVolumeAbsolute(t); };
            master.MuteClicked += () => devices?.VolumeMute();
            pnlVolumeAllButtons.Controls.Add(master);
            pnlVolumeAllButtons.Controls.SetChildIndex(btnScan, 0);
            pnlVolumeAllButtons.Controls.SetChildIndex(btnGroupRooms, 1);
            pnlVolumeAllButtons.Controls.SetChildIndex(master, 2);

            void FitToolbar()
            {
                bool room = grpVolume.ClientSize.Width > 560;
                if (btnGroupRooms != null && btnGroupRooms.Visible != room) btnGroupRooms.Visible = room;

                int taken = pnlVolumeAllButtons.PreferredSize.Width;
                int free = Math.Max(140, grpVolume.ClientSize.Width - taken - 30);
                if (lblRoomSummaryTitle != null) lblRoomSummaryTitle.Width = free;
                if (lblRoomSummarySubtitle != null) lblRoomSummarySubtitle.Width = free;
                RefreshRoomSummary();
            }
            grpVolume.Resize += (s, e) => FitToolbar();
            FitToolbar();
        }

        private readonly List<Control> backdropSurfaces = new();

        private void EnableBackdrop(Control c)
        {
            if (c == null || backdropSurfaces.Contains(c)) return;
            SetDoubleBuffered(c);
            c.Paint += (s, e) => Classes.Theme.PaintBackdrop(e.Graphics, c);
            if (c is ScrollableControl sc && sc.AutoScroll)
                sc.Scroll += (s, e) => sc.Invalidate();
            backdropSurfaces.Add(c);
            c.Invalidate();
        }

        private void RepaintBackdrop()
        {
            foreach (var c in backdropSurfaces)
                if (!c.IsDisposed) c.Invalidate();

            InvalidateBackdropSurfaces(this);
        }

        private static void InvalidateBackdropSurfaces(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is DeviceControl or UserControls.CardPanel or UserControls.RoomBarControl
                    or UserControls.FieldFrame or UserControls.ConsoleTabStrip)
                    c.Invalidate();

                if (c.HasChildren)
                    InvalidateBackdropSurfaces(c);
            }
        }

        private static void SetDoubleBuffered(Control c)
        {
            try
            {
                typeof(Control).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.SetValue(c, true, null);
            }
            catch {  }
        }

        private void SetupComboBoxDarkDraw(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is UserControls.DarkComboBox)
                {
                }
                else if (c is ComboBox cb)
                {
                    cb.FlatStyle = FlatStyle.Flat;
                    cb.DrawMode = DrawMode.OwnerDrawFixed;
                    cb.DrawItem -= ComboBox_DrawItem;
                    cb.DrawItem += ComboBox_DrawItem;
                }
                if (c.HasChildren) SetupComboBoxDarkDraw(c);
            }
        }

        private void ComboBox_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (sender is not ComboBox cb) return;
            bool dark = GetDarkMode();
            bool selected = (e.State & DrawItemState.Selected) != 0;

            bool isField = (e.State & DrawItemState.ComboBoxEdit) != 0;
            var bounds = isField ? cb.ClientRectangle : e.Bounds;
            var bg = !dark ? (selected && !isField ? SystemColors.Highlight : SystemColors.Window)
                   : isField ? Classes.Theme.Ink2
                   : selected ? Classes.Theme.Raised
                   : Classes.Theme.Surface;
            var fg = dark ? Classes.Theme.Ivory : (selected && !isField ? SystemColors.HighlightText : SystemColors.ControlText);

            using (var b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, bounds);
            if (selected && !isField && dark)
                using (var accent = new SolidBrush(Classes.Theme.Amber))
                    e.Graphics.FillRectangle(accent, bounds.X, bounds.Y, 3, bounds.Height);

            string text = isField
                ? cb.Text ?? string.Empty
                : e.Index >= 0 && e.Index < cb.Items.Count ? cb.GetItemText(cb.Items[e.Index]) ?? string.Empty : string.Empty;

            if (text.Length > 0)
            {
                var r = new Rectangle(bounds.X + 11, bounds.Y, bounds.Width - (isField ? 40 : 20), bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, cb.Font, r, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                    | TextFormatFlags.NoPrefix);
            }
        }

        private (int total, int playing, int groups, int rooms) CountDevices()
        {
            int total = 0, playing = 0, groups = 0;
            var rooms = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            if (pnlDevices != null)
                foreach (var c in pnlDevices.Controls)
                    if (c is UserControls.DeviceControl dc)
                    {
                        total++;
                        if (dc.IsPlaying) playing++;
                        if (dc.IsGroup) groups++;
                        var room = dc.Room;
                        if (!string.IsNullOrWhiteSpace(room)) rooms.Add(room!.Trim());
                    }
            return (total, playing, groups, rooms.Count);
        }

        private void ThemeGroupBoxBorder(GroupBox gb)
        {
            if (gb == null) return;
            SetDoubleBuffered(gb);
            gb.Paint += (s, e) =>
            {
                if (!GetDarkMode()) return;
                var g = e.Graphics;
                Classes.Theme.PaintBackdrop(g, gb);
                if (!string.IsNullOrEmpty(gb.Text))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    using var tb = new SolidBrush(Classes.Theme.Slate);
                    g.DrawString(gb.Text.ToUpperInvariant(), Classes.Theme.Label, tb, 6, 1);
                }
            };
            gb.Invalidate();
        }

        public void AutoSizeToDeviceCount()
        {
            if (InvokeRequired) { Invoke(new Action(AutoSizeToDeviceCount)); return; }
            if (pnlDevices == null || WindowState != FormWindowState.Normal) return;
            if (pnlDevices.Width <= 0 || pnlDevices.Height <= 0) return;

            int count = 0;
            UserControls.DeviceControl? sample = null;
            int roomBarHeight = 0;
            foreach (var c in pnlDevices.Controls)
            {
                if (c is UserControls.DeviceControl dc && dc.Visible)
                {
                    count++;
                    sample ??= dc;
                }
                else if (c is UserControls.RoomBarControl bar && bar.Visible)
                    roomBarHeight += bar.Height + bar.Margin.Vertical;
            }
            if (count == 0 || sample == null) return;

            int cols = count <= 1 ? 1 : count > 6 ? 3 : 2;
            int rows = (count + cols - 1) / cols;
            int cellW = sample.Width + sample.Margin.Horizontal;
            int cellH = sample.Height + sample.Margin.Vertical;
            int needPnlW = cols * cellW + 20;
            int needPnlH = rows * cellH + roomBarHeight + 10;

            int chromeW = ClientSize.Width - pnlDevices.Width;
            int chromeH = ClientSize.Height - pnlDevices.Height;

            var wa = Screen.FromControl(this).WorkingArea;
            int wantW = Math.Min(chromeW + needPnlW, wa.Width - 40);
            int wantH = Math.Min(chromeH + needPnlH, wa.Height - 40);
            wantW = Math.Max(wantW, 520);
            wantH = Math.Max(wantH, 420);

            if (Math.Abs(wantW - ClientSize.Width) < 8 && Math.Abs(wantH - ClientSize.Height) < 8)
                return;

            ClientSize = new Size(wantW, wantH);

            int nx = Math.Max(wa.Left, Math.Min(Left, wa.Right - Width));
            int ny = Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height));
            if (nx != Left || ny != Top) Location = new Point(nx, ny);
        }

        private void chkDarkMode_CheckedChanged(object sender, EventArgs e)
        {
            if (chkDarkMode == null)
                return;

            ApplyTheme(null, chkDarkMode.Checked);
        }

        public void SetStreamTitle(string streamTitle)
        {
            if (txtStreamTitle == null)
                return;

            txtStreamTitle.Text = streamTitle;
        }

        public string GetStreamTitle()
        {
            if (txtStreamTitle == null)
                return string.Empty;

            return txtStreamTitle.Text;
        }
    }
}
