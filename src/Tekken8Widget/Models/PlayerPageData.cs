namespace Tekken8Widget.Models;

public sealed record PlayerPageData(
    string PlayerName,
    string CurrentCharacter,
    int CurrentRating,
    IReadOnlyList<MatchResult> Matches);
