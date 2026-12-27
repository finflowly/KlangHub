using System;
using System.Collections.Generic;
using KlangHub.Core.NowPlaying;
using KlangHub.Platform.NowPlaying;
using Xunit;

namespace KlangHub.Tests.NowPlaying
{
    public class NowPlayingAnnouncementTests
    {
        private static (NowPlayingService service, List<NowPlayingUpdate> heard) AListeningService()
        {
            var service = new NowPlayingService(_ => { });
            var heard = new List<NowPlayingUpdate>();
            service.Updated += (_, update) => { lock (heard) heard.Add(update); };
            return (service, heard);
        }

        [Fact]
        public void A_new_piece_is_announced_once_and_says_it_is_new()
        {
            var (service, heard) = AListeningService();
            using (service)
            {
                service.Contribute(MetadataSource.NowPlayingFile,
                    new NowPlayingTrack { Title = "Teardrop", Artist = "Massive Attack" });
                heard.Clear();

                service.Contribute(MetadataSource.NowPlayingFile,
                    new NowPlayingTrack { Title = "Xtal", Artist = "Aphex Twin" });
            }

            var only = Assert.Single(heard);
            Assert.True(only.IsNewTrack);
            Assert.Equal("Xtal", only.Track.Title);
        }

        [Fact]
        public void A_correction_is_announced_once_and_says_it_is_not_a_new_piece()
        {
            var (service, heard) = AListeningService();
            using (service)
            {
                service.Contribute(MetadataSource.NowPlayingFile, new NowPlayingTrack { Title = "Teardrop" });
                heard.Clear();

                service.Contribute(MetadataSource.SystemMediaControls,
                    new NowPlayingTrack { Title = "Teardrop", Album = "Mezzanine" });
            }

            var only = Assert.Single(heard);
            Assert.False(only.IsNewTrack);
            Assert.Equal("Mezzanine", only.Track.Album);
        }

        [Fact]
        public void Nothing_worth_saying_is_not_said()
        {
            var (service, heard) = AListeningService();
            using (service)
            {
                service.Contribute(MetadataSource.NowPlayingFile, new NowPlayingTrack { Title = "Teardrop" });
                heard.Clear();

                service.Contribute(MetadataSource.NowPlayingFile, new NowPlayingTrack { Title = "Teardrop" });
            }

            Assert.Empty(heard);
        }
    }
}
