using System;

namespace KlangHub.Application
{
    [Flags]
    public enum CastCapability
    {
        None = 0,
        VideoOut = 1 << 0,
        VideoIn = 1 << 1,
        AudioOut = 1 << 2,
        AudioIn = 1 << 3,
        DeveloperMode = 1 << 4,
        MultizoneGroup = 1 << 5,
    }

    public static class CastCapabilities
    {
        private const int NamedMask = 0b11_1111;

        public static CastCapability Of(string? ca)
            => (CastCapability)(Raw(ca) & NamedMask);

        public static int Raw(string? ca)
            => int.TryParse(ca, out var value) && value > 0 ? value : 0;

        public static int UndocumentedBits(string? ca)
            => Raw(ca) & ~NamedMask;

        public static bool Has(string? ca, CastCapability capability)
            => (Of(ca) & capability) == capability && capability != CastCapability.None;
    }
}
