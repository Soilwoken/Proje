using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Nyx;

public partial class SettingsWindow : Window
{
    internal NyxSettings Result { get; private set; }
    internal ImageBrush? BackgroundImage { get; private set; }
    private string? imagePath;

    private readonly string? trackKey;

    internal SettingsWindow(NyxSettings settings, int? detectedRate, string? trackKey)
    {
        this.trackKey = trackKey;
        Result = settings;
        InitializeComponent();
        LayoutChoice.ItemsSource = Enum.GetValues<LyricLayout>();
        LayoutChoice.SelectedItem = settings.Layout;
        ThemeChoice.Items.Add("Auto (follow song)");
        foreach (var theme in SongThemes.All) ThemeChoice.Items.Add(theme.Name);
        ThemeChoice.SelectedIndex = (int)settings.Theme + 1;
        LastFmKey.Password = settings.LastFmKey ?? "";
        SongChoice.Items.Add("Look up genre");
        foreach (var theme in SongThemes.All) SongChoice.Items.Add(theme.Name);
        SongChoice.IsEnabled = trackKey != null;
        SongChoice.SelectedIndex = trackKey != null && settings.SongPicks?.TryGetValue(trackKey, out var pick) == true
            && (int)pick >= 0 && Enum.IsDefined(pick) ? (int)pick + 1 : 0;
        imagePath = settings.ImagePath;
        BackgroundChoice.SelectedIndex = (int)settings.Background;
        AutoRate.Content = detectedRate is int rate
            ? $"Follow this monitor ({rate} Hz)"
            : $"Follow this monitor ({NyxSettings.DefaultRate} Hz fallback)";
        RateValue.Text = (settings.RefreshRate ?? detectedRate ?? NyxSettings.DefaultRate)
            .ToString(CultureInfo.CurrentCulture);
        AutoRate.IsChecked = settings.RefreshRate is null;
        ManualRate.IsChecked = settings.RefreshRate is not null;
        RateValue.IsEnabled = ManualRate.IsChecked == true;
    }

    private void BackgroundChanged(object sender, SelectionChangedEventArgs e)
    {
        ImageOptions.Visibility = BackgroundChoice.SelectedIndex == (int)SkyBackground.Image
            ? Visibility.Visible : Visibility.Collapsed;
        ImageName.Text = imagePath is null ? "Choose an image" : Path.GetFileName(imagePath);
    }

    private void RateChanged(object sender, RoutedEventArgs e) =>
        RateValue.IsEnabled = ManualRate.IsChecked == true;

    private void BrowseClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Choose a sky background",
            Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff"
        };
        if (picker.ShowDialog(this) == true)
        {
            imagePath = picker.FileName;
            ImageName.Text = Path.GetFileName(imagePath);
        }
    }

    private void ApplyClick(object sender, RoutedEventArgs e)
    {
        int? rate = null;
        if (ManualRate.IsChecked == true)
        {
            if (!int.TryParse(RateValue.Text, out int value) || !NyxSettings.IsManualRate(value))
            {
                ShowError($"Enter a whole number from {NyxSettings.MinRate} to {NyxSettings.MaxRate} Hz.");
                RateValue.Focus();
                return;
            }

            rate = value;
        }

        var background = (SkyBackground)BackgroundChoice.SelectedIndex;
        var picks = new Dictionary<string,LyricTheme>(Result.SongPicks ?? new());
        if (trackKey != null)
        {
            if (SongChoice.SelectedIndex > 0) picks[trackKey] = (LyricTheme)(SongChoice.SelectedIndex - 1);
            else picks.Remove(trackKey);
        }
        Result = new NyxSettings(background, imagePath, rate, (LyricTheme)(ThemeChoice.SelectedIndex - 1),
            LastFmKey.Password.Trim(), picks, (LyricLayout)LayoutChoice.SelectedItem);
        BackgroundImage = background == SkyBackground.Image ? SkyBrush.LoadImage(imagePath) : null;
        if (background == SkyBackground.Image && BackgroundImage is null)
        {
            ShowError("Choose an image Nyx can open.");
            return;
        }

        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
