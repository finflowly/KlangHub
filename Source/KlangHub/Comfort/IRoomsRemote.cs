using System.Collections.Generic;

namespace KlangHub.Comfort
{
    public sealed record RemoteRoom(string Id, string Name, bool Playing, int Volume, int MaxVolume);

    public sealed record RemoteScene(string Id, string Name);

    public sealed record RemoteState(IReadOnlyList<RemoteRoom> Rooms, IReadOnlyList<RemoteScene> Scenes, int? SleepMinutes, string Track);

    public interface IRoomsRemote
    {
        RemoteState State();
        bool StartRoom(string id);
        bool StopRoom(string id);
        bool SetVolume(string id, int percent);
        bool StartScene(string idOrName);
        void StopAll();
        void Sleep(int minutes);
    }
}
