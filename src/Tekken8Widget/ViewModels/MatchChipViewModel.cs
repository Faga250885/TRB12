using Tekken8Widget.Models;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Colors = System.Windows.Media.Colors;
using Geometry = System.Windows.Media.Geometry;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace Tekken8Widget.ViewModels;

public sealed class MatchChipViewModel
{
    // Below this |delta|, a single chevron shows; at or above it, a double chevron (bigger swing).
    private const int BigDeltaThreshold = 15;

    // Lucide "chevron-up"/"chevron-down"/"chevrons-up"/"chevrons-down", in their native 24x24 box.
    private const string ChevronUpData = "M18 15 12 9 6 15";
    private const string ChevronDownData = "M6 9 12 15 18 9";
    private const string ChevronsUpData = "M17 11 12 6 7 11 M17 18 12 13 7 18";
    private const string ChevronsDownData = "M7 6 12 11 17 6 M7 13 12 18 17 13";

    public string OpponentName { get; }
    public string OpponentCharacter { get; }
    public string DeltaMagnitudeText { get; }
    public Geometry DeltaIcon { get; }
    public string SetScore { get; }
    public Brush ResultBrush { get; }
    public Brush DeltaChipBackground { get; }

    public MatchChipViewModel(MatchResult match)
    {
        OpponentName = match.OpponentName;
        OpponentCharacter = match.OpponentCharacter;
        DeltaMagnitudeText = Math.Abs(match.RatingDelta).ToString();
        SetScore = match.SetScore;

        // A darker green than Colors.LimeGreen - the stock shade washes out against a white chip.
        Color color = match.Outcome switch
        {
            MatchOutcome.Win => Color.FromRgb(0x2E, 0x7D, 0x32),
            MatchOutcome.Loss => Colors.OrangeRed,
            _ => Colors.Gray,
        };
        ResultBrush = new SolidColorBrush(color);
        ResultBrush.Freeze();

        // Same hue as the icon, at ~15% opacity, tinting the chip it sits in.
        DeltaChipBackground = new SolidColorBrush(Color.FromArgb(38, color.R, color.G, color.B));
        DeltaChipBackground.Freeze();

        bool isBigSwing = Math.Abs(match.RatingDelta) >= BigDeltaThreshold;
        string iconData = match.Outcome == MatchOutcome.Loss
            ? (isBigSwing ? ChevronsDownData : ChevronDownData)
            : (isBigSwing ? ChevronsUpData : ChevronUpData);
        DeltaIcon = Geometry.Parse(iconData);
        DeltaIcon.Freeze();
    }
}
