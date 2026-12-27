using System;
using KlangHub.Core.Audio;

namespace KlangHub.Core.Streaming
{
    public sealed class RateNudge
    {
        public const double PartsPerMillion = 2000;

        private const int Half = 16;
        private const int Phases = 512;
        private static readonly double[] Kernel = BuildKernel();

        private readonly AudioFormat format;
        private byte[] held = Array.Empty<byte>();
        private byte[] past;
        private int queued;

        private bool active;
        private long outputs;
        private long outputsWanted;
        private long inputsWanted;
        private long heldFrom;

        public RateNudge(AudioFormat formatIn)
        {
            format = formatIn;
            past = new byte[Half * format.BlockAlign];
        }

        public int Pending { get; private set; }

        public void Request(int frames)
        {
            queued += frames;
            Pending += frames;
        }

        public byte[] Process(byte[] pcm)
        {
            if (!active && queued == 0)
            {
                Remember(pcm);
                return pcm;
            }

            var output = new System.IO.MemoryStream(pcm.Length + 4096);
            held = held.Length == 0 ? pcm : Join(held, pcm);

            while (true)
            {
                if (!active)
                {
                    if (queued == 0)
                    {
                        output.Write(held);
                        Remember(held);
                        held = Array.Empty<byte>();
                        return output.ToArray();
                    }

                    Begin();
                }

                if (!Advance(output))
                    return output.ToArray();
            }
        }

        private void Begin()
        {
            var frames = queued;
            queued = 0;
            outputsWanted = Math.Max((long)Math.Ceiling(Math.Abs(frames) * 1_000_000.0 / PartsPerMillion), Math.Abs(frames) + 1L);
            inputsWanted = outputsWanted - frames;
            outputs = 0;
            heldFrom = 0;
            active = true;
            held = Join(past, held);
            heldFrom = -Half;
        }

        private bool Advance(System.IO.MemoryStream output)
        {
            var align = format.BlockAlign;
            var width = format.BitsPerSample / 8;
            var available = heldFrom + held.Length / align;
            var frameOut = new byte[align];

            while (outputs < outputsWanted)
            {
                var position = outputs * (double)inputsWanted / outputsWanted;
                var whole = (long)Math.Floor(position);
                if (whole + Half >= available)
                {
                    DropBefore(whole - Half);
                    return false;
                }

                var fraction = (position - whole) * Phases;
                var row = (int)fraction;
                var blend = fraction - row;
                var first = (int)(whole - Half + 1 - heldFrom) * align;
                for (var channel = 0; channel < format.Channels; channel++)
                {
                    double sum = 0;
                    for (var tap = 0; tap < Half * 2; tap++)
                    {
                        var weight = Kernel[row * Half * 2 + tap] * (1 - blend) + Kernel[(row + 1) * Half * 2 + tap] * blend;
                        sum += weight * PcmSamples.Read(held.AsSpan(first + tap * align + channel * width), format.BitsPerSample);
                    }

                    PcmSamples.Write(frameOut.AsSpan(channel * width), format.BitsPerSample, sum);
                }

                output.Write(frameOut);
                outputs++;
            }

            active = false;
            Pending = queued;
            past = held.AsSpan((int)(inputsWanted - Half - heldFrom) * align, Half * align).ToArray();
            held = held.AsSpan((int)(inputsWanted - heldFrom) * align).ToArray();
            return true;
        }

        private void DropBefore(long frame)
        {
            if (frame <= heldFrom)
                return;

            held = held.AsSpan((int)(frame - heldFrom) * format.BlockAlign).ToArray();
            heldFrom = frame;
        }

        private void Remember(byte[] pcm)
        {
            if (pcm.Length >= past.Length)
                past = pcm.AsSpan(pcm.Length - past.Length).ToArray();
            else
                past = Join(past, pcm).AsSpan(pcm.Length).ToArray();
        }

        private static byte[] Join(byte[] first, byte[] second)
        {
            var result = new byte[first.Length + second.Length];
            first.CopyTo(result, 0);
            second.CopyTo(result, first.Length);
            return result;
        }

        private static double[] BuildKernel()
        {
            var kernel = new double[(Phases + 1) * Half * 2];
            for (var phase = 0; phase <= Phases; phase++)
            {
                double sum = 0;
                for (var tap = 0; tap < Half * 2; tap++)
                {
                    var x = tap - (Half - 1) - phase / (double)Phases;
                    var sinc = Math.Abs(x) < 1e-12 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);
                    var window = Math.Abs(x) >= Half ? 0 : 0.42 + 0.5 * Math.Cos(Math.PI * x / Half) + 0.08 * Math.Cos(2 * Math.PI * x / Half);
                    kernel[phase * Half * 2 + tap] = sinc * window;
                    sum += sinc * window;
                }

                for (var tap = 0; tap < Half * 2; tap++)
                    kernel[phase * Half * 2 + tap] /= sum;
            }

            return kernel;
        }
    }
}
