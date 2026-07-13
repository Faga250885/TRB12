namespace Tekken8Widget.Models;

public enum MatchOutcome
{
    Win,
    Loss,
    Draw,
}

public sealed record MatchResult(
    string OpponentName,
    string OpponentCharacter,
    int RatingDelta,
    MatchOutcome Outcome,
    string SetScore,
    DateTimeOffset PlayedAt);
