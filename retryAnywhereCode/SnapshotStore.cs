using System.IO.Compression;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;

namespace retryAnywhere.retryAnywhereCode;

public static class SnapshotStore
{
    private const string ModSaveDir = "saves/retryAnywhere";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string RootPath => ToGlobalPath(SaveManager.Instance.GetProfileScopedPath(ModSaveDir));

    public static string SnapshotsRoot => Path.Combine(RootPath, "snapshots");

    public static string BackupsRoot => Path.Combine(RootPath, "backups");

    public static string ReplayStatePath => Path.Combine(RootPath, "snapshot_replay_active.json");

    public static string CurrentRunPath => ToGlobalPath(SaveManager.Instance.GetProfileScopedPath("saves/current_run.save"));

    public static string CurrentRunBackupPath => CurrentRunPath + ".backup";

    public static void SaveBeforeEnterMapPointSnapshot(SerializableRun save, MapPointType pointType)
    {
        if (SnapshotReplayManager.IsSnapshotReplayActive)
        {
            return;
        }

        SnapshotMetadata? metadata = CreateBeforeEnterMapPointMetadata(save, pointType);
        if (metadata == null)
        {
            return;
        }

        SaveSnapshot(save, metadata);
    }

    private static void SaveSnapshot(SerializableRun save, SnapshotMetadata metadata)
    {
        string runDir = Path.Combine(SnapshotsRoot, metadata.RunStartTime.ToString());
        Directory.CreateDirectory(runDir);

        string filePath = Path.Combine(runDir, $"{metadata.ActIndex}_{metadata.MapPointIndex}.json.gz");
        string json = JsonSerializationUtility.ToJson(save);
        WriteGzipText(filePath, json);

        metadata.SnapshotFilePath = filePath;
        SnapshotIndex index = LoadIndex(metadata.RunStartTime) ?? new SnapshotIndex { RunStartTime = metadata.RunStartTime };
        index.Snapshots.RemoveAll(s => s.ActIndex == metadata.ActIndex && s.MapPointIndex == metadata.MapPointIndex);
        index.Snapshots.Add(metadata);
        index.Snapshots.Sort((a, b) =>
        {
            int act = a.ActIndex.CompareTo(b.ActIndex);
            return act != 0 ? act : a.MapPointIndex.CompareTo(b.MapPointIndex);
        });
        SaveIndex(index);

        MainFile.Logger.Info($"Saved snapshot run={metadata.RunStartTime} act={metadata.ActIndex} point={metadata.MapPointIndex}");
    }

    public static SnapshotIndex? LoadIndex(long runStartTime)
    {
        string path = MetadataPath(runStartTime);
        if (!File.Exists(path))
        {
            return null;
        }

        return JsonSerializer.Deserialize<SnapshotIndex>(File.ReadAllText(path), JsonOptions);
    }

    public static SnapshotMetadata? FindSnapshot(long runStartTime, int actIndex, int mapPointIndex)
    {
        return LoadIndex(runStartTime)?.Snapshots.FirstOrDefault(s => s.ActIndex == actIndex && s.MapPointIndex == mapPointIndex);
    }

    public static bool HasSnapshot(long runStartTime, int actIndex, int mapPointIndex)
    {
        SnapshotMetadata? snapshot = FindSnapshot(runStartTime, actIndex, mapPointIndex);
        return snapshot != null && File.Exists(snapshot.SnapshotFilePath);
    }

    public static SnapshotReplayState? LoadReplayState()
    {
        if (!File.Exists(ReplayStatePath))
        {
            return null;
        }

        return JsonSerializer.Deserialize<SnapshotReplayState>(File.ReadAllText(ReplayStatePath), JsonOptions);
    }

    public static void SaveReplayState(SnapshotReplayState state)
    {
        Directory.CreateDirectory(RootPath);
        File.WriteAllText(ReplayStatePath, JsonSerializer.Serialize(state, JsonOptions));
    }

    public static void ClearReplayState()
    {
        if (File.Exists(ReplayStatePath))
        {
            File.Delete(ReplayStatePath);
        }
    }

    public static void RestoreSnapshotToCurrentRun(SnapshotMetadata snapshot)
    {
        if (!File.Exists(snapshot.SnapshotFilePath))
        {
            throw new FileNotFoundException("Snapshot file is missing.", snapshot.SnapshotFilePath);
        }

        Directory.CreateDirectory(BackupsRoot);
        Directory.CreateDirectory(Path.GetDirectoryName(CurrentRunPath)!);

        string backupId = DateTimeOffset.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        string backupDir = Path.Combine(BackupsRoot, backupId);
        Directory.CreateDirectory(backupDir);

        BackupMetadata backupMetadata = new()
        {
            BackupId = backupId,
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            HadCurrentRunSave = File.Exists(CurrentRunPath),
            HadCurrentRunBackup = File.Exists(CurrentRunBackupPath),
            SourceSnapshotFilePath = snapshot.SnapshotFilePath
        };

        if (backupMetadata.HadCurrentRunSave)
        {
            File.Copy(CurrentRunPath, Path.Combine(backupDir, "current_run.save"), overwrite: true);
        }

        if (backupMetadata.HadCurrentRunBackup)
        {
            File.Copy(CurrentRunBackupPath, Path.Combine(backupDir, "current_run.save.backup"), overwrite: true);
        }

        File.WriteAllText(Path.Combine(backupDir, "metadata.json"), JsonSerializer.Serialize(backupMetadata, JsonOptions));

        string snapshotJson = ReadGzipText(snapshot.SnapshotFilePath);
        File.WriteAllText(CurrentRunPath, snapshotJson);
        File.WriteAllText(CurrentRunBackupPath, snapshotJson);

        SaveReplayState(new SnapshotReplayState
        {
            Active = true,
            StartedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            SourceRunStartTime = snapshot.RunStartTime,
            SourceActIndex = snapshot.ActIndex,
            SourceMapPointIndex = snapshot.MapPointIndex,
            BackupId = backupId
        });

        MainFile.Logger.Info($"Restored snapshot to current_run.save: {snapshot.SnapshotFilePath}");
    }

    public static bool RestoreOriginalFromActiveReplay()
    {
        SnapshotReplayState? state = LoadReplayState();
        if (state == null || !state.Active || string.IsNullOrWhiteSpace(state.BackupId))
        {
            return false;
        }

        string backupDir = Path.Combine(BackupsRoot, state.BackupId);
        string metadataPath = Path.Combine(backupDir, "metadata.json");
        BackupMetadata? backup = File.Exists(metadataPath)
            ? JsonSerializer.Deserialize<BackupMetadata>(File.ReadAllText(metadataPath), JsonOptions)
            : null;

        if (File.Exists(CurrentRunPath))
        {
            File.Delete(CurrentRunPath);
        }

        if (File.Exists(CurrentRunBackupPath))
        {
            File.Delete(CurrentRunBackupPath);
        }

        string savedRun = Path.Combine(backupDir, "current_run.save");
        string savedBackup = Path.Combine(backupDir, "current_run.save.backup");

        if (backup?.HadCurrentRunSave == true && File.Exists(savedRun))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CurrentRunPath)!);
            File.Copy(savedRun, CurrentRunPath, overwrite: true);
        }

        if (backup?.HadCurrentRunBackup == true && File.Exists(savedBackup))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CurrentRunBackupPath)!);
            File.Copy(savedBackup, CurrentRunBackupPath, overwrite: true);
        }

        ClearReplayState();
        MainFile.Logger.Info("Snapshot replay ended and original current_run save was restored.");
        return true;
    }

    public static (int actIndex, int mapPointIndex)? GetActAndIndexForFloor(RunHistory history, int floorNum)
    {
        if (floorNum <= 0)
        {
            return null;
        }

        int seen = 0;
        for (int act = 0; act < history.MapPointHistory.Count; act++)
        {
            int count = history.MapPointHistory[act].Count;
            if (floorNum <= seen + count)
            {
                return (act, floorNum - seen - 1);
            }
            seen += count;
        }

        return null;
    }

    private static SnapshotMetadata? CreateBeforeEnterMapPointMetadata(SerializableRun save, MapPointType pointType)
    {
        int actIndex = save.CurrentActIndex;
        if (actIndex < 0)
        {
            return null;
        }

        int mapPointIndex = actIndex < save.MapPointHistory.Count ? save.MapPointHistory[actIndex].Count : 0;

        int floor = 0;
        for (int i = 0; i < actIndex && i < save.MapPointHistory.Count; i++)
        {
            floor += save.MapPointHistory[i].Count;
        }
        floor += mapPointIndex + 1;

        MapCoord? coord = save.VisitedMapCoords.Count > 0 ? save.VisitedMapCoords.Last() : null;

        return new SnapshotMetadata
        {
            RunStartTime = save.StartTime,
            ActIndex = actIndex,
            MapPointIndex = mapPointIndex,
            FloorIndex = floor,
            MapCoord = coord,
            RoomType = ApproximateRoomType(pointType),
            EncounterOrEventId = ModelId.none,
            SaveTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            SchemaVersion = save.SchemaVersion,
            CharacterId = save.Players.FirstOrDefault()?.CharacterId ?? ModelId.none,
            Ascension = save.Ascension,
            IsSnapshotReplaySource = false,
            SnapshotPhase = "BeforeEnterMapPoint"
        };
    }

    private static RoomType ApproximateRoomType(MapPointType pointType)
    {
        return pointType switch
        {
            MapPointType.Shop => RoomType.Shop,
            MapPointType.Treasure => RoomType.Treasure,
            MapPointType.RestSite => RoomType.RestSite,
            MapPointType.Monster => RoomType.Monster,
            MapPointType.Elite => RoomType.Elite,
            MapPointType.Boss => RoomType.Boss,
            MapPointType.Ancient => RoomType.Event,
            _ => RoomType.Unassigned
        };
    }

    private static void SaveIndex(SnapshotIndex index)
    {
        string path = MetadataPath(index.RunStartTime);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(index, JsonOptions));
    }

    private static string MetadataPath(long runStartTime)
    {
        return Path.Combine(SnapshotsRoot, runStartTime.ToString(), "metadata.json");
    }

    private static void WriteGzipText(string path, string text)
    {
        using FileStream fs = File.Create(path);
        using GZipStream gzip = new(fs, CompressionLevel.SmallestSize);
        using StreamWriter writer = new(gzip);
        writer.Write(text);
    }

    private static string ReadGzipText(string path)
    {
        using FileStream fs = File.OpenRead(path);
        using GZipStream gzip = new(fs, CompressionMode.Decompress);
        using StreamReader reader = new(gzip);
        return reader.ReadToEnd();
    }

    private static string ToGlobalPath(string path)
    {
        return ProjectSettings.GlobalizePath(path);
    }
}
