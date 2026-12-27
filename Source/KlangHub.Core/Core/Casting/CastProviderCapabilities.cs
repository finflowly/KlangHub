namespace KlangHub.Core.Casting
{
    public sealed record CastProviderCapabilities(
        bool ConsumesLocalCapture,
        bool SupportsGrouping,
        bool SupportsVolumeControl,
        DeliveryModel DeliveryModel = DeliveryModel.PullHttp,
        bool RequiresPairing = false);
}
