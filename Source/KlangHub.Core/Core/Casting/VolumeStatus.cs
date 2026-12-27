namespace KlangHub.Core.Casting
{
    public readonly record struct VolumeStatus(float Level, bool Muted, float StepInterval, bool IsFixed = false);
}
