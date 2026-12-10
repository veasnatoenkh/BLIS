using System.Globalization;

namespace BLIS.Web.Services;

/// <summary>
/// Simple bilingual (Khmer / English) text service. Keys are the English text;
/// Khmer translations live in <see cref="Translations.Km"/>.
/// </summary>
public class LangService
{
    public string Lang { get; private set; } = "km";
    public bool IsKhmer => Lang == "km";

    public string this[string key] => IsKhmer
        ? (Translations.Km.TryGetValue(key, out var v) ? v : key)
        : (Translations.En.TryGetValue(key, out var e) ? e : key);

    public void Set(string lang) => Lang = lang == "en" ? "en" : "km";

    /// <summary>Enum display text, e.g. AttendanceStatus.Present.</summary>
    public string E(Enum value) => this[value.ToString()];

    public string Money(decimal amount) => "$" + amount.ToString("#,##0.00", CultureInfo.InvariantCulture);
    public string Date(DateTime? d) => d?.ToString("dd/MM/yyyy") ?? "";
    public string DateTimeText(DateTime? d) => d?.ToString("dd/MM/yyyy HH:mm") ?? "";

    public string DayName(DayOfWeek d) => IsKhmer
        ? d switch
        {
            DayOfWeek.Monday => "ច័ន្ទ", DayOfWeek.Tuesday => "អង្គារ", DayOfWeek.Wednesday => "ពុធ",
            DayOfWeek.Thursday => "ព្រហស្បតិ៍", DayOfWeek.Friday => "សុក្រ", DayOfWeek.Saturday => "សៅរ៍", _ => "អាទិត្យ"
        }
        : d.ToString();
}
