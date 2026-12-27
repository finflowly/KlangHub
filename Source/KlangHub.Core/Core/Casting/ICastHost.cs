using System;
using System.Threading;

namespace KlangHub.Core.Casting
{
    public interface ICastHost
    {
        string GetStreamingUrl();
        string GetStreamTitle();
        CastMediaMetadata GetStreamMediaInfo(string deviceId);

        KlangHub.Core.NowPlaying.StageUpdate? GetStageUpdate();
        bool GetAutoRestart();
        void StartTask(Action action, CancellationTokenSource? cancellationTokenSource = null);
    }
}
