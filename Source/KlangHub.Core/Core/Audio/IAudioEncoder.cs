using System;

namespace KlangHub.Core.Audio
{
    public interface IAudioEncoder : IDisposable
    {
        void Encode(byte[] wav);

        byte[] Read();
    }
}
