namespace KlangHub.Core.Audio
{
    public sealed record AudioCaptureSettings(
        string DeviceId,
        SupportedStreamFormat StreamFormat,
        bool ConvertMultiChannelToStereo,
        string? OnlyThisApp = null);
}
