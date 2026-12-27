namespace KlangHub.Core.Models
{
    public static class RecommendedDefaults
    {
        public const SupportedStreamFormat StreamFormat = SupportedStreamFormat.Flac;

        public const int ExtraBufferSeconds = 10;

        public static bool IsRecommended(SupportedStreamFormat format) => format == StreamFormat;

        public static bool IsRecommended(int extraBufferSeconds) => extraBufferSeconds == ExtraBufferSeconds;
    }
}
