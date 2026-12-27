namespace KlangHub.Core.Casting
{
    public readonly record struct ProviderId(string Value)
    {
        public static readonly ProviderId Chromecast = new("chromecast");
        public static readonly ProviderId AirPlay = new("airplay");
        public static readonly ProviderId Snapcast = new("snapcast");
        public static readonly ProviderId Spotify = new("spotify");
        public static readonly ProviderId AlexaCast = new("alexa-cast");

        public static readonly ProviderId Composite = new("composite");

        public override string ToString() => Value;
    }
}
