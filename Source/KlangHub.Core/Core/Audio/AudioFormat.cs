namespace KlangHub.Core.Audio
{
    public sealed record AudioFormat(int SampleRate, int BitsPerSample, int Channels)
    {
        public int BlockAlign => Channels * (BitsPerSample / 8);

        public int AverageBytesPerSecond => SampleRate * BlockAlign;
    }
}
