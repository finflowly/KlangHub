namespace KlangHub.Core.Casting
{
    public enum DeviceFactKind
    {
        Type,
        Model,
        Manufacturer,
        Firmware,
        CastProtocol,
        AudioFormats,
        HiResAudio,
        Multiroom,
        VolumeStep,
        Network,
        Signal,
        Address,
        MacAddress,
        Serial,
        Language,
        Uptime,
        UpdatePending,
        ReleaseTrack,
        Activity,
        Dropouts,
    }

    public readonly record struct DeviceFact(DeviceFactKind Kind, string Value)
    {
        public const string Yes = "yes";
        public const string No = "no";
        public const string Ethernet = "ethernet";
        public const string TypeTelevision = "tv";
        public const string TypeSpeaker = "speaker";
        public const string TypeGroup = "group";
    }
}
