using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using Tekken8Widget.Services;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Colors = System.Windows.Media.Colors;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace Tekken8Widget.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private const int MaxMatchesShown = 20;
    private const int DefaultRefreshIntervalMinutes = 5;

    private string _playerId;
    private readonly GameDetectionService _gameDetection;
    private readonly WavuWankService _wavuWank;
    private readonly DispatcherTimer _gameCheckTimer;
    private readonly DispatcherTimer _refreshTimer;

    private bool _isGameRunning;
    private bool _alwaysShow;
    private bool _shouldBeVisible;
    private int _refreshIntervalMinutes = DefaultRefreshIntervalMinutes;
    private string _playerName = "";
    private string _currentRatingText = "";
    private bool _hasGameSession;
    private string _sessionDurationText = "";
    private bool _hasSessionResult;
    private string _sessionSummaryText = "";
    private Brush _sessionBrush = System.Windows.Media.Brushes.White;
    private Brush _sessionChipBackground = System.Windows.Media.Brushes.Transparent;

    // The moment the game process itself launched, straight from Windows - more direct and
    // reliable than anything derived from match history or a Steam API call/auth flow.
    private DateTimeOffset? _gameStartTime;

    public ObservableCollection<MatchChipViewModel> Matches { get; } = new();

    public string PlayerName
    {
        get => _playerName;
        private set { if (_playerName == value) return; _playerName = value; OnPropertyChanged(); }
    }

    public string CurrentRatingText
    {
        get => _currentRatingText;
        private set { if (_currentRatingText == value) return; _currentRatingText = value; OnPropertyChanged(); }
    }

    // Drives Visibility on the duration+points block in the XAML - collapsed entirely (not just
    // shown with blank text) whenever we don't know the game's start time, so there's no empty
    // gap sitting between the rating chip and the edge of the bar.
    public bool HasGameSession
    {
        get => _hasGameSession;
        private set { if (_hasGameSession == value) return; _hasGameSession = value; OnPropertyChanged(); }
    }

    public string SessionDurationText
    {
        get => _sessionDurationText;
        private set { if (_sessionDurationText == value) return; _sessionDurationText = value; OnPropertyChanged(); }
    }

    // Same idea as HasGameSession, but specifically for the points chip - true only once a match
    // has actually concluded since the game launched, not just because the game is running.
    public bool HasSessionResult
    {
        get => _hasSessionResult;
        private set { if (_hasSessionResult == value) return; _hasSessionResult = value; OnPropertyChanged(); }
    }

    public string SessionSummaryText
    {
        get => _sessionSummaryText;
        private set { if (_sessionSummaryText == value) return; _sessionSummaryText = value; OnPropertyChanged(); }
    }

    public Brush SessionBrush
    {
        get => _sessionBrush;
        private set { _sessionBrush = value; OnPropertyChanged(); }
    }

    public Brush SessionChipBackground
    {
        get => _sessionChipBackground;
        private set { _sessionChipBackground = value; OnPropertyChanged(); }
    }

    public bool IsGameRunning
    {
        get => _isGameRunning;
        private set
        {
            if (_isGameRunning == value)
                return;
            _isGameRunning = value;
            OnPropertyChanged();
            UpdateShouldBeVisible();

            // Auto-refresh is tied to the game actually running, not to ShouldBeVisible - with
            // "Always show" on, the bar can be visible while Tekken 8 is closed, and it shouldn't
            // keep hitting wank.wavu.wiki in the background for that. A manual refresh (the menu's
            // "Refresh Now") is still available regardless of this.
            if (_isGameRunning)
            {
                _gameStartTime = _gameDetection.GetStartTime();
                _refreshTimer.Start();
                _ = RefreshMatchesAsync();
            }
            else
            {
                _gameStartTime = null;
                _refreshTimer.Stop();
                ClearSessionSummary();
            }
        }
    }

    // "Always show" mode overrides the game-detection gate entirely - the bar (and its refresh
    // polling) stays up regardless of whether Tekken 8 is actually running.
    public bool AlwaysShow
    {
        get => _alwaysShow;
        set
        {
            if (_alwaysShow == value)
                return;
            _alwaysShow = value;
            OnPropertyChanged();
            UpdateShouldBeVisible();
        }
    }

    // What MainWindow actually shows/hides itself against - true when the game is running, or
    // when AlwaysShow is on regardless of that.
    public bool ShouldBeVisible
    {
        get => _shouldBeVisible;
        private set
        {
            if (_shouldBeVisible == value)
                return;
            _shouldBeVisible = value;
            OnPropertyChanged();

            // A one-off fetch whenever the bar becomes visible for any reason - without this,
            // turning "Always show" on while Tekken 8 isn't running (so IsGameRunning never
            // flips true) leaves Matches/PlayerName empty forever, since the recurring timer is
            // deliberately tied to the game actually running, not to visibility.
            if (_shouldBeVisible)
                _ = RefreshMatchesAsync();
        }
    }

    public int RefreshIntervalMinutes
    {
        get => _refreshIntervalMinutes;
        private set
        {
            if (_refreshIntervalMinutes == value)
                return;
            _refreshIntervalMinutes = value;
            OnPropertyChanged();
        }
    }

    public MainViewModel(string playerId, string gameProcessName)
    {
        _playerId = playerId;
        _gameDetection = new GameDetectionService(gameProcessName);
        _wavuWank = new WavuWankService();

        _gameCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _gameCheckTimer.Tick += (_, _) => CheckGameState();
        _gameCheckTimer.Start();

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(DefaultRefreshIntervalMinutes) };
        _refreshTimer.Tick += async (_, _) => await RefreshMatchesAsync();
    }

    public void SetRefreshIntervalMinutes(int minutes)
    {
        RefreshIntervalMinutes = minutes;
        _refreshTimer.Interval = TimeSpan.FromMinutes(minutes);
    }

    // The menu's "Refresh Now" - works regardless of whether Tekken 8 is actually running, since
    // "Always show" can leave the bar up (showing stale or no data) with auto-refresh paused.
    public Task RefreshNowAsync() => RefreshMatchesAsync();

    public Task<IReadOnlyList<Models.PlayerSearchResult>> SearchPlayersAsync(string query, CancellationToken ct = default) =>
        _wavuWank.SearchPlayersAsync(query, ct);

    // Switches the tracked player immediately - Matches is cleared up front so the old player's
    // chips don't linger on screen while the new player's page is still loading.
    public async Task SetPlayerAsync(string playerId)
    {
        _playerId = playerId;
        Matches.Clear();
        await RefreshMatchesAsync();
    }

    private void CheckGameState() => IsGameRunning = _gameDetection.IsRunning();

    private void UpdateShouldBeVisible() => ShouldBeVisible = AlwaysShow || IsGameRunning;

    private async Task RefreshMatchesAsync()
    {
        try
        {
            var pageData = await _wavuWank.GetPlayerPageDataAsync(_playerId, MaxMatchesShown);

            Matches.Clear();
            foreach (var match in pageData.Matches)
                Matches.Add(new MatchChipViewModel(match));

            PlayerName = pageData.PlayerName;
            CurrentRatingText = pageData.CurrentRating.ToString();
            UpdateSessionSummary(pageData.Matches);
        }
        catch
        {
            // Network hiccup - keep showing the last known matches rather than clearing the widget.
        }
    }

    private void ClearSessionSummary()
    {
        HasGameSession = false;
        SessionDurationText = "";
        HasSessionResult = false;
        SessionSummaryText = "";
    }

    // Duration comes straight from the game process's own start time (see IsGameRunning) - no
    // Steam API/auth needed, and it's exact rather than inferred from gaps between matches.
    // The points chip is separate: it only shows once a match has actually concluded since the
    // game launched, not just because the game happens to be running.
    private void UpdateSessionSummary(IReadOnlyList<Models.MatchResult> matches)
    {
        if (_gameStartTime is not { } gameStart)
        {
            ClearSessionSummary();
            return;
        }

        HasGameSession = true;
        TimeSpan elapsed = DateTimeOffset.Now - gameStart;
        if (elapsed < TimeSpan.Zero)
            elapsed = TimeSpan.Zero;
        SessionDurationText = elapsed.TotalHours >= 1
            ? $"{(int)elapsed.TotalHours}h {elapsed.Minutes}m session"
            : $"{Math.Max(elapsed.Minutes, 1)}m session";

        int sessionDelta = matches.Where(m => m.PlayedAt >= gameStart).Sum(m => m.RatingDelta);
        bool hasPlayedThisSession = matches.Any(m => m.PlayedAt >= gameStart);
        HasSessionResult = hasPlayedThisSession;
        if (!hasPlayedThisSession)
        {
            SessionSummaryText = "";
            return;
        }

        Color color = sessionDelta switch
        {
            > 0 => Color.FromRgb(0x2E, 0x7D, 0x32),
            < 0 => Colors.OrangeRed,
            _ => Colors.Gray,
        };
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        SessionBrush = brush;

        var chipBrush = new SolidColorBrush(Color.FromArgb(38, color.R, color.G, color.B));
        chipBrush.Freeze();
        SessionChipBackground = chipBrush;

        SessionSummaryText = sessionDelta switch
        {
            > 0 => $"+{sessionDelta}",
            < 0 => sessionDelta.ToString(),
            _ => "±0",
        };
    }

    public void Dispose()
    {
        _gameCheckTimer.Stop();
        _refreshTimer.Stop();
        _wavuWank.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
