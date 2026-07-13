using System.Windows;
using Tekken8Widget.Models;
using Tekken8Widget.ViewModels;
using Key = System.Windows.Input.Key;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseButtonEventArgs = System.Windows.Input.MouseButtonEventArgs;

namespace Tekken8Widget;

public partial class ChangePlayerWindow : Window
{
    private readonly MainViewModel _viewModel;

    public string? SelectedPlayerId { get; private set; }

    public ChangePlayerWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
    }

    private async void SearchButton_Click(object sender, RoutedEventArgs e) => await RunSearchAsync();

    private async void QueryTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            await RunSearchAsync();
    }

    private async Task RunSearchAsync()
    {
        string query = QueryTextBox.Text.Trim();
        if (query.Length == 0)
            return;

        StatusTextBlock.Text = "Searching...";
        SelectButton.IsEnabled = false;
        try
        {
            IReadOnlyList<PlayerSearchResult> results = await _viewModel.SearchPlayersAsync(query);
            ResultsListBox.ItemsSource = results;
            StatusTextBlock.Text = results.Count == 0 ? "No players found." : string.Empty;
        }
        catch
        {
            StatusTextBlock.Text = "Search failed - check your connection.";
        }
    }

    private void ResultsListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) =>
        SelectButton.IsEnabled = ResultsListBox.SelectedItem is not null;

    private void ResultsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsListBox.SelectedItem is PlayerSearchResult)
            Confirm();
    }

    private void SelectButton_Click(object sender, RoutedEventArgs e) => Confirm();

    private void Confirm()
    {
        if (ResultsListBox.SelectedItem is not PlayerSearchResult selected)
            return;

        SelectedPlayerId = selected.PlayerId;
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
