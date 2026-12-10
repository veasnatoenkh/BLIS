using MudBlazor;

namespace BLIS.Web.Components.Layout;

public static class BlisTheme
{
    private static readonly string[] Font = { "Kantumruy Pro", "Segoe UI", "Roboto", "sans-serif" };

    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0B3B5C",
            Secondary = "#C9A227",
            Tertiary = "#0EA5E9",
            Success = "#16A34A",
            Warning = "#F59E0B",
            Error = "#DC2626",
            Info = "#0284C7",
            AppbarBackground = "#FFFFFF",
            AppbarText = "#1F2937",
            DrawerBackground = "#082A42",
            DrawerText = "#CBD5E1",
            DrawerIcon = "#94A3B8",
            Background = "#F1F5F9",
            Surface = "#FFFFFF",
            TextPrimary = "#111827",
            TextSecondary = "#4B5563",
            ActionDefault = "#475569",
            LinesDefault = "#E2E8F0",
            TableLines = "#E2E8F0"
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#7FB3D5",
            Secondary = "#E0BE5A",
            Tertiary = "#38BDF8",
            Success = "#22C55E",
            AppbarBackground = "#111827",
            AppbarText = "#E5E7EB",
            DrawerBackground = "#0B1220",
            DrawerText = "#CBD5E1",
            DrawerIcon = "#94A3B8",
            Background = "#0F172A",
            Surface = "#1E293B",
            TextPrimary = "#F1F5F9",
            TextSecondary = "#94A3B8",
            LinesDefault = "#334155",
            TableLines = "#334155"
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Font, FontSize = "0.95rem", LineHeight = "1.6" },
            H4 = new H4Typography { FontFamily = Font, FontWeight = "700" },
            H5 = new H5Typography { FontFamily = Font, FontWeight = "700" },
            H6 = new H6Typography { FontFamily = Font, FontWeight = "600" },
            Button = new ButtonTypography { FontFamily = Font, FontWeight = "600", TextTransform = "none" },
            Subtitle1 = new Subtitle1Typography { FontFamily = Font },
            Subtitle2 = new Subtitle2Typography { FontFamily = Font },
            Body1 = new Body1Typography { FontFamily = Font },
            Body2 = new Body2Typography { FontFamily = Font },
            Caption = new CaptionTypography { FontFamily = Font },
            Overline = new OverlineTypography { FontFamily = Font }
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "10px", DrawerWidthLeft = "260px" }
    };
}
