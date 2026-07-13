using System.Net.Http;
using System.Text.RegularExpressions;
using Tekken8Widget.Models;
using HtmlDocument = HtmlAgilityPack.HtmlDocument;
using HtmlNode = HtmlAgilityPack.HtmlNode;
using HtmlNodeCollection = HtmlAgilityPack.HtmlNodeCollection;

namespace Tekken8Widget.Services;

// wank.wavu.wiki renders the player's match history as plain server-side HTML (htmx handles
// pagination) - there's no JSON API, so we fetch the page and parse the <div class="game-list">
// table directly. Each <tr> holds one match: the tracked player is always on the "left" side and
// the opponent on the "right" side, since the page is scoped to /player/{id}.
public sealed class WavuWankService : IDisposable
{
    private readonly HttpClient _http;

    public WavuWankService()
    {
        _http = new HttpClient();
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Tekken8Widget/1.0");
    }

    public async Task<PlayerPageData> GetPlayerPageDataAsync(
        string playerId, int maxResults, CancellationToken ct = default)
    {
        string url = $"https://wank.wavu.wiki/player/{playerId}";
        string html = await _http.GetStringAsync(url, ct);

        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        string playerName = doc.DocumentNode
            .SelectSingleNode("//section[contains(@class,'player-header')]//div[contains(@class,'name')]")
            ?.InnerText.Trim() ?? "?";

        // First rating group's first entry - the player's primary/most-relevant current rating,
        // whichever character that happens to be for (Leaderboard if they qualify, else the top
        // "Unqualified" one - either way, whatever the site itself lists first).
        HtmlNode? primaryRating = doc.DocumentNode.SelectSingleNode(
            "//div[contains(@class,'player-ratings')]//div[contains(@class,'rating-group')][1]//div[contains(@class,'rating')][1]");
        string currentCharacter = primaryRating?.SelectSingleNode(".//div[contains(@class,'char')]")
            ?.InnerText.Trim() ?? "?";
        string muText = primaryRating?.SelectSingleNode(".//div[contains(@class,'mu')]")
            ?.InnerText.Trim() ?? "";
        int.TryParse(Regex.Match(muText, @"\d+").Value, out int currentRating);

        HtmlNodeCollection? rows = doc.DocumentNode.SelectNodes(
            "//div[contains(@class,'game-list')]/table/tr");

        var results = new List<MatchResult>();
        if (rows is not null)
        {
            foreach (HtmlNode row in rows)
            {
                if (results.Count >= maxResults)
                    break;

                HtmlNode? leftRating = row.SelectSingleNode(
                    ".//td[contains(@class,'left')]//span[contains(@class,'rating')]");
                HtmlNode? deltaNode = leftRating?.SelectSingleNode(
                    ".//span[contains(@class,'win') or contains(@class,'lose') or contains(@class,'draw')]");
                if (deltaNode is null)
                    continue;

                string deltaClass = deltaNode.GetAttributeValue("class", "");
                MatchOutcome outcome = deltaClass.Contains("win") ? MatchOutcome.Win
                    : deltaClass.Contains("lose") ? MatchOutcome.Loss
                    : MatchOutcome.Draw;

                if (!int.TryParse(deltaNode.InnerText.Trim(), out int delta))
                    delta = 0;

                string opponentName = row.SelectSingleNode(
                        ".//td[contains(@class,'right')]//span[contains(@class,'player')]/a")
                    ?.InnerText.Trim() ?? "?";
                string opponentCharacter = row.SelectSingleNode(
                        ".//td[contains(@class,'right')]//span[contains(@class,'char')]")
                    ?.InnerText.Trim() ?? "?";
                string setScore = row.SelectSingleNode(".//td[contains(@class,'result')]")
                    ?.InnerText.Trim() ?? "";

                // The timestamp only exists inside the inline "printDateTime(1783905773)" script -
                // there's no data attribute carrying it, so it has to be pulled out with regex.
                string battleAtHtml = row.SelectSingleNode(".//td[contains(@class,'battle-at')]")
                    ?.InnerHtml ?? "";
                Match tsMatch = Regex.Match(battleAtHtml, @"printDateTime\((\d+)\)");
                DateTimeOffset playedAt = tsMatch.Success
                    ? DateTimeOffset.FromUnixTimeSeconds(long.Parse(tsMatch.Groups[1].Value))
                    : DateTimeOffset.MinValue;

                results.Add(new MatchResult(opponentName, opponentCharacter, delta, outcome, setScore, playedAt));
            }
        }

        return new PlayerPageData(playerName, currentCharacter, currentRating, results);
    }

    // Backs the site's own "Search for players" box (GET /player/search?q=). Each result row has
    // two links to the same /player/{id} - the first one carries the display name, which is all
    // we need to let someone pick the right match for a common name.
    public async Task<IReadOnlyList<PlayerSearchResult>> SearchPlayersAsync(
        string query, CancellationToken ct = default)
    {
        string url = $"https://wank.wavu.wiki/player/search?q={Uri.EscapeDataString(query)}";
        string html = await _http.GetStringAsync(url, ct);

        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        HtmlNodeCollection? rows = doc.DocumentNode.SelectNodes(
            "//div[@id='search-results']//table/tbody/tr");

        var results = new List<PlayerSearchResult>();
        if (rows is null)
            return results;

        foreach (HtmlNode row in rows)
        {
            HtmlNode? link = row.SelectSingleNode(".//a[contains(@href,'/player/')]");
            if (link is null)
                continue;

            string href = link.GetAttributeValue("href", "");
            string playerId = href.Replace("/player/", "").Trim();
            string displayName = link.InnerText.Trim();

            if (playerId.Length > 0 && displayName.Length > 0)
                results.Add(new PlayerSearchResult(playerId, displayName));
        }

        return results;
    }

    public void Dispose() => _http.Dispose();
}
