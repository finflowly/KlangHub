using KlangHub.Application;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace KlangHub.Classes
{
    public class ApplicationBuffer
    {
        private readonly KlangHub.Core.Streaming.AudioRingBuffer applicationBuffer =
            new KlangHub.Core.Streaming.AudioRingBuffer((long)BufferSizeInBytesDefault);
        private AudioFormat waveFormat = new AudioFormat(44100, 16, 2);
        private int reduceLagThreshold;
        private SupportedStreamFormat streamFormatSelected;
        private bool startBufferSend;

        private const double BaseBufferSeconds = 2.0;

        private const double MaxStartupWaitSeconds = 4.0;

        private const double MaxStartupBytes = KlangHub.Streaming.StreamingConnection.StreamBufferBytes * 0.8;

        private const double BufferSizeInBytesDefault = 350000;
        private double BufferSizeInBytes = BufferSizeInBytesDefault;
        private int ExtraBufferInSeconds = KlangHub.Core.Models.RecommendedDefaults.ExtraBufferSeconds;

        public void SendStartupBuffer(IDevice device, SupportedStreamFormat streamFormatIn)
        {
            if (device == null)
                return;

            streamFormatSelected = streamFormatIn;
            SetBufferSize();

            var deadline = DateTime.UtcNow.AddSeconds(MaxStartupWaitSeconds);
            byte[] bufferAlreadySent = GetBufferAlreadySent();
            while (bufferAlreadySent.Length < BufferSizeInBytes && DateTime.UtcNow < deadline)
            {
                Task.Delay(100).Wait();
                bufferAlreadySent = GetBufferAlreadySent();
            }

            device.OnRecordingDataAvailable(bufferAlreadySent, waveFormat, reduceLagThreshold, streamFormatSelected);
            startBufferSend = true;
        }

        public bool IsStartBufferSend()
        {
            return startBufferSend;
        }

        public void SetExtraBufferInSeconds(int extraBufferInSecondsIn)
        {
            ExtraBufferInSeconds = extraBufferInSecondsIn;
        }

        public void AddToBuffer(byte[] dataToSend, AudioFormat formatIn, int reduceLagThresholdIn, SupportedStreamFormat streamFormatIn)
        {
            waveFormat = formatIn;
            reduceLagThreshold = reduceLagThresholdIn;
            streamFormatSelected = streamFormatIn;
            KeepABuffer(dataToSend);
            SetBufferSize();
        }

        private void SetBufferSize()
            => BufferSizeInBytes = StartupBufferBytes(waveFormat, streamFormatSelected, ExtraBufferInSeconds);

        internal static double StartupBufferBytes(AudioFormat format, SupportedStreamFormat streamFormat, int extraSeconds)
        {
            double wanted = StreamRate.BytesForSeconds(format, streamFormat, extraSeconds + BaseBufferSeconds);
            return Math.Clamp(
                wanted,
                BufferSizeInBytesDefault / 4,
                MaxStartupBytes);
        }

        public void ClearBuffer()
        {
            if (applicationBuffer == null)
                return;

            applicationBuffer.Clear();
            startBufferSend = false;
        }

        private void KeepABuffer(byte[] dataToSend)
        {
            if (applicationBuffer == null)
                return;

            applicationBuffer.CapacityBytes = (long)BufferSizeInBytes;
            applicationBuffer.Add(dataToSend);
        }

        private byte[] GetBufferAlreadySent()
        {
            if (applicationBuffer == null)
                return new byte[0];

            return applicationBuffer.ToArray();
        }
    }
}
