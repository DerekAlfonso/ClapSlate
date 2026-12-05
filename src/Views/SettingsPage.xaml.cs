using ClapSlate.Services;

namespace ClapSlate.Views;

public partial class SettingsPage : ContentPage
{
    readonly SettingsService _settings;

    public SettingsPage(SettingsService settings)
    {
        InitializeComponent();
        BindingContext = _settings = settings;
    }

    async void OnRestartGtc(object? sender, EventArgs e)
    {
        _settings.RestartGtc();
        if (sender is Button b)
        {
            b.Text = "Done";
            await Task.Delay(1200);
            b.Text = "Restart";
        }
    }

    async void OnResetBoardLayout(object? sender, EventArgs e)
    {
        _settings.ResetBoardSplit();
        if (sender is Button b)
        {
            b.Text = "Done";
            await Task.Delay(1200);
            b.Text = "Reset";
        }
    }
}
