namespace KlangHub.Core.Audio
{
    public interface IAudioSink
    {
        void Write(AudioFrame frame);
    }
}
