using System;
using System.IO;
using KlangHub.Core.Audio;

namespace KlangHub.Core.Streaming
{
    public sealed class FrameJump
    {
        private enum Step { None, FadeOut, Gap, FadeIn }

        private readonly AudioFormat format;
        private readonly int fade;
        private Step step;
        private int done;
        private int gap;
        private int queued;

        public FrameJump(AudioFormat formatIn)
        {
            format = formatIn;
            fade = Math.Max(1, formatIn.SampleRate / 100);
        }

        public int Pending => queued + (step is Step.FadeOut or Step.Gap ? gap : 0);

        public void Request(int frames) => queued += frames;

        public byte[] Process(byte[] pcm)
        {
            if (step == Step.None && queued == 0)
                return pcm;

            var align = format.BlockAlign;
            var output = new MemoryStream(pcm.Length);
            var at = 0;
            var frames = pcm.Length / align;

            while (at < frames)
            {
                switch (step)
                {
                    case Step.None when queued == 0:
                        output.Write(pcm, at * align, (frames - at) * align);
                        at = frames;
                        break;

                    case Step.None:
                        gap = queued;
                        queued = 0;
                        step = Step.FadeOut;
                        done = 0;
                        break;

                    case Step.FadeOut:
                        WriteFaded(output, pcm, at++, 1 - (done + 1) / (double)fade);
                        if (++done == fade)
                            step = Step.Gap;
                        break;

                    case Step.Gap when gap > 0:
                        output.Write(new byte[gap * align]);
                        gap = 0;
                        BeginFadeIn();
                        break;

                    case Step.Gap:
                        var skipped = Math.Min(frames - at, -gap);
                        at += skipped;
                        gap += skipped;
                        if (gap == 0)
                            BeginFadeIn();
                        break;

                    case Step.FadeIn:
                        WriteFaded(output, pcm, at++, (done + 1) / (double)fade);
                        if (++done == fade)
                            step = Step.None;
                        break;
                }
            }

            return output.ToArray();
        }

        private void BeginFadeIn()
        {
            step = Step.FadeIn;
            done = 0;
        }

        private void WriteFaded(MemoryStream output, byte[] pcm, int frame, double gain)
        {
            var copy = pcm.AsSpan(frame * format.BlockAlign, format.BlockAlign).ToArray();
            PcmSamples.Scale(copy, format.BitsPerSample, gain);
            output.Write(copy);
        }
    }
}
