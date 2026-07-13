using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Tekken8Widget.Services;
using Tekken8Widget.ViewModels;
using MouseWheelEventArgs = System.Windows.Input.MouseWheelEventArgs;

namespace Tekken8Widget;

public partial class MainWindow : Window
{
    // Fallback player ID if none has been chosen yet via the "Change Player..." menu item.
    // Edit this if Tekken 8's process name ever changes.
    private const string DefaultPlayerId = "3E47tRMtEh6y";
    private const string GameProcessName = "Polaris-Win64-Shipping";

    private const double WidthFraction = 0.7;
    private const double BottomMargin = 0;

    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _topmostTimer;
    private bool _positioned;
    private nint _hwnd;

    // Exposed so App.xaml.cs can wire the tray icon's "Always show" item to the same view model -
    // that menu is the only way to reach this setting while the bar itself is hidden.
    public MainViewModel ViewModel => _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        string playerId = PlayerPreferenceService.GetSavedPlayerId() ?? DefaultPlayerId;
        _viewModel = new MainViewModel(playerId, GameProcessName);
        DataContext = _viewModel;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;

        // Keeps re-asserting HWND_TOPMOST while visible - see NativeMethods.ForceTopmost for why
        // Window.Topmost alone isn't enough against other always-on-top overlays.
        _topmostTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _topmostTimer.Tick += (_, _) => NativeMethods.ForceTopmost(_hwnd);
    }

    // Window.Visibility can't be data-bound reliably here: Show()/Hide() are the only way WPF
    // actually maps a window on/off screen, and either one silently detaches a Visibility binding
    // the first time it runs. So visibility is driven imperatively from the view model instead.
    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.ShouldBeVisible))
            return;

        if (_viewModel.ShouldBeVisible)
        {
            Show();
            NativeMethods.ForceTopmost(_hwnd);
            _topmostTimer.Start();
        }
        else
        {
            _topmostTimer.Stop();
            Hide();
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        AnchorToBottom();

        if (_positioned)
            return;
        _positioned = true;

        Width = SystemParameters.PrimaryScreenWidth * WidthFraction;
        Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;

        // Click-through was dropped here: the hamburger menu, minimize tab, and popup are real
        // controls now, and WS_EX_TRANSPARENT would swallow clicks meant for them along with
        // everything else in the bar's rectangle.
        _hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.ForceTopmost(_hwnd);

        UpdateIntervalSelectionVisual(_viewModel.RefreshIntervalMinutes);
        UpdateOpacitySelectionVisual(Opacity);
        UpdateSizeSelectionVisual(MediumSizeScale);
        UpdateDisplayModeSelectionVisual(_viewModel.AlwaysShow);
        StartWithTekkenMenuItem.IsChecked = StartupService.IsEnabled();
    }

    private const int SlideAnimationMs = 180;
    private const double BarSlideDistance = 60;
    private const double TabSlideDistance = 24;

    // Left-click opens the same ContextMenu a right-click would - the logo is the menu's only
    // entry point now, there's no separate hamburger icon.
    private void LogoButton_Click(object sender, RoutedEventArgs e)
    {
        HamburgerContextMenu.PlacementTarget = LogoButton;
        HamburgerContextMenu.IsOpen = true;
    }

    private void MinimizeMenuItem_Click(object sender, RoutedEventArgs e) => AnimateMinimize();

    private void ShowPlayerBarMenuItem_Click(object sender, RoutedEventArgs e)
    {
        bool show = ShowPlayerBarMenuItem.IsChecked;
        SessionBar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

        // With the session bar visible, its right-aligned block already rounds ExpandedBar's
        // top-right corner from above - rounding it here too would show as a notch. Hidden, the
        // whole top edge is exposed again, so both corners round.
        ExpandedBar.CornerRadius = show ? new CornerRadius(8, 0, 0, 0) : new CornerRadius(8, 8, 0, 0);
    }

    private void StartWithTekkenMenuItem_Click(object sender, RoutedEventArgs e) =>
        StartupService.SetEnabled(StartWithTekkenMenuItem.IsChecked);

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e) =>
        System.Windows.Application.Current.Shutdown();

    private void OnlyOverTekkenMenuItem_Click(object sender, RoutedEventArgs e) => SelectDisplayMode(alwaysShow: false);

    private void AlwaysShowMenuItem_Click(object sender, RoutedEventArgs e) => SelectDisplayMode(alwaysShow: true);

    private void SelectDisplayMode(bool alwaysShow)
    {
        _viewModel.AlwaysShow = alwaysShow;
        UpdateDisplayModeSelectionVisual(alwaysShow);
    }

    private void UpdateDisplayModeSelectionVisual(bool alwaysShow)
    {
        OnlyOverTekkenMenuItem.IsChecked = !alwaysShow;
        AlwaysShowMenuItem.IsChecked = alwaysShow;
    }

    private void AboutMenuItem_Click(object sender, RoutedEventArgs e) =>
        new AboutWindow { Owner = this }.ShowDialog();

    private async void ChangePlayerMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ChangePlayerWindow(_viewModel) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.SelectedPlayerId is { } playerId)
        {
            PlayerPreferenceService.SavePlayerId(playerId);
            await _viewModel.SetPlayerAsync(playerId);
        }
    }

    private void ExpandButton_Click(object sender, RoutedEventArgs e) => AnimateExpand();

    // The bar slides down and out while the tab slides up into place from just below it - both
    // via RenderTransform (purely visual, doesn't affect layout), so the actual Visibility swap -
    // which is what shrinks the Window through SizeToContent="Height" - only happens once the bar
    // has finished sliding out of view.
    private void AnimateMinimize()
    {
        MinimizedTabTransform.Y = TabSlideDistance;
        MinimizedTab.Visibility = Visibility.Visible;

        var barDown = new DoubleAnimation(0, BarSlideDistance, TimeSpan.FromMilliseconds(SlideAnimationMs))
        { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
        barDown.Completed += (_, _) =>
        {
            ExpandedGroup.Visibility = Visibility.Collapsed;
            ExpandedBarTransform.Y = 0;
        };
        ExpandedBarTransform.BeginAnimation(TranslateTransform.YProperty, barDown);

        var tabUp = new DoubleAnimation(TabSlideDistance, 0, TimeSpan.FromMilliseconds(SlideAnimationMs))
        { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        MinimizedTabTransform.BeginAnimation(TranslateTransform.YProperty, tabUp);
    }

    private void AnimateExpand()
    {
        ExpandedBarTransform.Y = BarSlideDistance;
        ExpandedGroup.Visibility = Visibility.Visible;

        var barUp = new DoubleAnimation(BarSlideDistance, 0, TimeSpan.FromMilliseconds(SlideAnimationMs))
        { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        ExpandedBarTransform.BeginAnimation(TranslateTransform.YProperty, barUp);

        var tabDown = new DoubleAnimation(0, TabSlideDistance, TimeSpan.FromMilliseconds(SlideAnimationMs))
        { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
        tabDown.Completed += (_, _) => MinimizedTab.Visibility = Visibility.Collapsed;
        MinimizedTabTransform.BeginAnimation(TranslateTransform.YProperty, tabDown);
    }

    private async void RefreshNowMenuItem_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.RefreshNowAsync();

    // WPF's ScrollViewer only scrolls vertically on mouse wheel by default, even with the
    // vertical scrollbar disabled - redirect that delta to the horizontal offset instead so the
    // mouse wheel actually pans through the chips that don't fit in the fixed width.
    private void ChipsScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        ChipsScrollViewer.ScrollToHorizontalOffset(ChipsScrollViewer.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    private void ChipsScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e) => UpdateChipsFadeMask();

    // Each edge only fades when there's actually a chip scrolled out of view on that side -
    // otherwise the very first or very last chip would fade out even though nothing is hidden
    // behind it.
    private const double FadeEpsilon = 0.5;

    private void UpdateChipsFadeMask()
    {
        bool hasHiddenLeft = ChipsScrollViewer.HorizontalOffset > FadeEpsilon;
        bool hasHiddenRight = ChipsScrollViewer.HorizontalOffset < ChipsScrollViewer.ScrollableWidth - FadeEpsilon;

        LeftFadeStart.Color = hasHiddenLeft ? Colors.Transparent : Colors.White;
        RightFadeEnd.Color = hasHiddenRight ? Colors.Transparent : Colors.White;
    }

    private void Interval2Min_Click(object sender, RoutedEventArgs e) => SelectRefreshInterval(2);

    private void Interval5Min_Click(object sender, RoutedEventArgs e) => SelectRefreshInterval(5);

    private void Interval10Min_Click(object sender, RoutedEventArgs e) => SelectRefreshInterval(10);

    private void SelectRefreshInterval(int minutes)
    {
        _viewModel.SetRefreshIntervalMinutes(minutes);
        UpdateIntervalSelectionVisual(minutes);
    }

    private void UpdateIntervalSelectionVisual(int minutes)
    {
        Interval2MinMenuItem.IsChecked = minutes == 2;
        Interval5MinMenuItem.IsChecked = minutes == 5;
        Interval10MinMenuItem.IsChecked = minutes == 10;
    }

    private void Opacity100_Click(object sender, RoutedEventArgs e) => SelectOpacity(1.0);

    private void Opacity75_Click(object sender, RoutedEventArgs e) => SelectOpacity(0.75);

    private void Opacity50_Click(object sender, RoutedEventArgs e) => SelectOpacity(0.5);

    private void Opacity25_Click(object sender, RoutedEventArgs e) => SelectOpacity(0.25);

    // Window.Opacity, not a per-element one - this dims the bar, chips, and icons together as one
    // unit rather than just the background.
    private void SelectOpacity(double opacity)
    {
        Opacity = opacity;
        UpdateOpacitySelectionVisual(opacity);
    }

    private void UpdateOpacitySelectionVisual(double opacity)
    {
        Opacity100MenuItem.IsChecked = opacity == 1.0;
        Opacity75MenuItem.IsChecked = opacity == 0.75;
        Opacity50MenuItem.IsChecked = opacity == 0.5;
        Opacity25MenuItem.IsChecked = opacity == 0.25;
    }

    // Everything on the bar (fonts, padding, icons, corner radii) scales as one unit via
    // LayoutTransform - simpler and more consistent than hand-scaling every measurement, and
    // LayoutTransform (unlike RenderTransform) is accounted for by SizeToContent="Height".
    private const double SmallSizeScale = 0.8;
    private const double MediumSizeScale = 1.0;
    private const double LargeSizeScale = 1.25;

    private void SmallSize_Click(object sender, RoutedEventArgs e) => SelectSize(SmallSizeScale);

    private void MediumSize_Click(object sender, RoutedEventArgs e) => SelectSize(MediumSizeScale);

    private void LargeSize_Click(object sender, RoutedEventArgs e) => SelectSize(LargeSizeScale);

    private void SelectSize(double scale)
    {
        // Scaling ExpandedGroup (not just ExpandedBar) so the session bar resizes along with the
        // chips instead of staying a fixed size while everything below it grows or shrinks.
        ExpandedGroup.LayoutTransform = new ScaleTransform(scale, scale);
        MinimizedTab.LayoutTransform = new ScaleTransform(scale, scale);
        UpdateSizeSelectionVisual(scale);
    }

    private void UpdateSizeSelectionVisual(double scale)
    {
        SmallSizeMenuItem.IsChecked = scale == SmallSizeScale;
        MediumSizeMenuItem.IsChecked = scale == MediumSizeScale;
        LargeSizeMenuItem.IsChecked = scale == LargeSizeScale;
    }

    // SizeToContent="Height" means ActualHeight now depends on the chips' own content (font
    // metrics, icon size, etc.) instead of a fixed number, so it has to be re-anchored to the
    // bottom edge every time that height changes rather than positioned once.
    private void Window_SizeChanged(object sender, SizeChangedEventArgs e) => AnchorToBottom();

    // Flush against the true bottom edge of the screen, not the work area - this deliberately
    // overlaps the taskbar's reserved strip. The periodic ForceTopmost call (in the timer and in
    // Window_Loaded) is what keeps the widget drawn above the taskbar instead of hidden behind it.
    private void AnchorToBottom() =>
        Top = SystemParameters.PrimaryScreenHeight - ActualHeight - BottomMargin;

    protected override void OnClosed(EventArgs e)
    {
        _topmostTimer.Stop();
        _viewModel.Dispose();
        base.OnClosed(e);
    }
}
