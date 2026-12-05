using ClapSlate.Core;
using CommunityToolkit.Maui.Storage;

namespace ClapSlate.Services;

/// <summary>Exports the take log as CSV: system share sheet, or a Save-As dialog (download).</summary>
public sealed class ExportService
{
    readonly IFileSaver _saver;

    public ExportService(IFileSaver saver) => _saver = saver;

    /// <summary>Opens the platform share sheet (email, Drive, Slack, Messages...).</summary>
    public async Task ShareCsvAsync(IEnumerable<TakeRecord> takes, bool use24Hour, Rect anchor)
    {
        var name = CsvExport.SuggestedFileName(DateTime.Now);
        var path = Path.Combine(FileSystem.CacheDirectory, name);
        await File.WriteAllBytesAsync(path, CsvExport.BuildBytes(takes, use24Hour));
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Slate log",
            File = new ShareFile(path, "text/csv"),
            PresentationSourceBounds = anchor,
        });
    }

    /// <summary>Shows a Save dialog. Returns the saved path, or null if the user cancelled.</summary>
    public async Task<string?> SaveCsvAsync(IEnumerable<TakeRecord> takes, bool use24Hour, CancellationToken ct = default)
    {
        using var stream = new MemoryStream(CsvExport.BuildBytes(takes, use24Hour));
        var result = await _saver.SaveAsync(CsvExport.SuggestedFileName(DateTime.Now), stream, ct);
        if (result.IsSuccessful) return result.FilePath;
        if (result.Exception is OperationCanceledException || result.Exception?.Message?.Contains("cancel", StringComparison.OrdinalIgnoreCase) == true)
            return null;
        throw result.Exception ?? new IOException("The file could not be saved.");
    }
}
