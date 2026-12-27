using KlangHub.Core.Models;

namespace KlangHub.Classes
{
    public class ComboboxItem
    {
        public object Value { get; set; }

        public ComboboxItem(object value)
        {
            Value = value;
        }

        public override string ToString()
        {
            var text = Value is SupportedStreamFormat || Value is FilterDevicesEnum
                ? Resource.Get(Value.ToString()!)
                : Value.ToString()!;

            return IsRecommended() ? text + " " + Resource.Get("Option_Recommended_Text") : text;
        }

        private bool IsRecommended() => Value switch
        {
            SupportedStreamFormat format => RecommendedDefaults.IsRecommended(format),
            int seconds => RecommendedDefaults.IsRecommended(seconds),
            _ => false,
        };
    }
}
