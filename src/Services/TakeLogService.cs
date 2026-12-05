using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClapSlate.Core;

namespace ClapSlate.Services;

[JsonSerializable(typeof(List<TakeRecord>))]
[JsonSourceGenerationOptions(WriteIndented = false, IgnoreReadOnlyProperties = true)]
internal partial class TakeJsonContext : JsonSerializerContext;

/// <summary>The take log. Newest first in memory; persisted as JSON in app data.</summary>
public sealed class TakeLogService
{
    readonly string _path = Path.Combine(FileSystem.AppDataDirectory, "takes.json");
    readonly SemaphoreSlim _saveLock = new(1, 1);

    public ObservableCollection<TakeRecord> Takes { get; } = [];

    public TakeLogService()
    {
        try
        {
            if (File.Exists(_path))
            {
                var list = JsonSerializer.Deserialize(File.ReadAllText(_path), TakeJsonContext.Default.ListTakeRecord) ?? [];
                foreach (var t in list.OrderByDescending(t => t.ClappedAt)) Takes.Add(t);
            }
        }
        catch (Exception ex)
        {
            // A corrupt log must never stop the slate from working; keep a copy for recovery.
            System.Diagnostics.Debug.WriteLine($"Take log load failed: {ex}");
            try { File.Copy(_path, _path + ".corrupt", overwrite: true); } catch { }
        }
    }

    public void Add(TakeRecord take)
    {
        Takes.Insert(0, take);
        _ = SaveAsync();
    }

    public void Remove(TakeRecord take)
    {
        Takes.Remove(take);
        _ = SaveAsync();
    }

    public void UpdateNotes(TakeRecord take, string notes)
    {
        int i = Takes.IndexOf(take);
        if (i < 0) return;
        take.Notes = notes;
        Takes[i] = take; // replace to refresh the row
        _ = SaveAsync();
    }

    public void Clear()
    {
        Takes.Clear();
        _ = SaveAsync();
    }

    async Task SaveAsync()
    {
        var snapshot = Takes.ToList();
        await _saveLock.WaitAsync();
        try
        {
            var json = JsonSerializer.Serialize(snapshot, TakeJsonContext.Default.ListTakeRecord);
            var tmp = _path + ".tmp";
            await File.WriteAllTextAsync(tmp, json);
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Take log save failed: {ex}");
        }
        finally
        {
            _saveLock.Release();
        }
    }
}
