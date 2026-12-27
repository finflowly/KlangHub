namespace KlangHub.Core.Audio
{
    public sealed record AudioFrame(
        byte[] Data,
        int SampleRate,
        int BitsPerSample,
        int Channels);
}
