namespace KlangHub.Core.Casting
{
    public sealed record CastDeviceDescriptor(
        string Id,
        string Name,
        ProviderId Provider,
        bool IsGroup)
    {
        public string? Model { get; init; }

        public int MemberCount { get; init; }

        public System.Collections.Generic.IReadOnlyList<DeviceFact> Details { get; init; }
            = System.Array.Empty<DeviceFact>();

        public override string ToString() => Name;
    }
}
