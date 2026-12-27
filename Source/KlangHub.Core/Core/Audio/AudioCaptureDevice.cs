namespace KlangHub.Core.Audio
{
    public sealed record AudioCaptureDevice(
        string Id,
        string Name,
        AudioFlow Flow,
        int SampleRate,
        int Channels)
    {
        public override string ToString() => Name;
    }
}
