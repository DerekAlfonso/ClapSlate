using System.Collections.Specialized;
using ClapSlate.Core;
using ClapSlate.Services;

namespace ClapSlate.Views;

public partial class LogPage : ContentPage
{
    readonly TakeLogService _log;
    readonly ExportService _export;
    readonly SettingsService _settings;
    bool _shownWith24Hour;

    public LogPage(TakeLogService log, ExportService export, SettingsService settings)
    {
        InitializeComponent();
        _log = log;
        _export = export;
        _settings = settings;
        _shownWith24Hour = settings.Use24Hour;
        TakesView.ItemsSource = _log.Takes;
        _log.Takes.CollectionChanged += (_, _) => UpdateCount();
        UpdateCount();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_shownWith24Hour != _settings.Use24Hour)
        {
            // Time format changed in Settings: rebuild the rows so times re-render.
            _shownWith24Hour = _settings.Use24Hour;
            TakesView.ItemsSource = null;
            TakesView.ItemsSource = _log.Takes;
        }
    }

    void UpdateCount()
    {
        int n = _log.Takes.Count;
        CountLabel.Text = n == 1 ? "1 take" : $"{n} takes";
    }

    async void OnShareClicked(object? sender, EventArgs e)
    {
        if (!await EnsureNotEmpty()) return;
        try
        {
            var b = ShareButton.Bounds;
            await _export.ShareCsvAsync(_log.Takes, _settings.Use24Hour, new Rect(b.X, b.Y, b.Width, b.Height));
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Share failed", ex.Message, "OK");
        }
    }

    async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (!await EnsureNotEmpty()) return;
        try
        {
            var path = await _export.SaveCsvAsync(_log.Takes, _settings.Use24Hour);
            if (path is not null) await DisplayAlertAsync("Saved", path, "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Save failed", ex.Message, "OK");
        }
    }

    async void OnClearClicked(object? sender, EventArgs e)
    {
        if (_log.Takes.Count == 0) return;
        bool ok = await DisplayAlertAsync("Clear take log?",
            $"This permanently deletes all {_log.Takes.Count} takes. Export first if you need them.",
            "Delete all", "Cancel");
        if (ok) _log.Clear();
    }

    async void OnTakeSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not TakeRecord take) return;
        TakesView.SelectedItem = null;

        var title = $"{(string.IsNullOrWhiteSpace(take.Show) ? "" : take.Show + " · ")}Scene {take.Scene} · Shot {take.Shot} · Take {take.Take}   {take.DateText} {take.TimeText}";
        var choice = await DisplayActionSheetAsync(title, "Cancel", "Delete take", "Edit notes");
        if (choice == "Edit notes")
        {
            var notes = await DisplayPromptAsync("Notes", title, "Save", "Cancel",
                initialValue: take.Notes, maxLength: 500, keyboard: Keyboard.Text);
            if (notes is not null) _log.UpdateNotes(take, notes.Trim());
        }
        else if (choice == "Delete take")
        {
            if (await DisplayAlertAsync("Delete take?", title, "Delete", "Cancel")) _log.Remove(take);
        }
    }

    async Task<bool> EnsureNotEmpty()
    {
        if (_log.Takes.Count > 0) return true;
        await DisplayAlertAsync("Nothing to export", "Clap at least one take first.", "OK");
        return false;
    }
}
