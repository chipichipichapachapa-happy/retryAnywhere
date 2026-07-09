using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace retryAnywhere.retryAnywhereCode;

public sealed class SnapshotIndex
{
    public long RunStartTime { get; set; }
    public List<SnapshotMetadata> Snapshots { get; set; } = [];
}

public sealed class SnapshotMetadata
{
    public long RunStartTime { get; set; }
    public int ActIndex { get; set; }
    public int MapPointIndex { get; set; }
    public int FloorIndex { get; set; }
    public MapCoord? MapCoord { get; set; }
    public RoomType RoomType { get; set; }
    public ModelId EncounterOrEventId { get; set; } = ModelId.none;
    public long SaveTime { get; set; }
    public string SnapshotFilePath { get; set; } = "";
    public int SchemaVersion { get; set; }
    public ModelId CharacterId { get; set; } = ModelId.none;
    public int Ascension { get; set; }
    public bool IsSnapshotReplaySource { get; set; }
    public string SnapshotPhase { get; set; } = "AfterSaveRun";
}

public sealed class SnapshotReplayState
{
    public bool Active { get; set; }
    public long StartedAt { get; set; }
    public long SourceRunStartTime { get; set; }
    public int SourceActIndex { get; set; }
    public int SourceMapPointIndex { get; set; }
    public string BackupId { get; set; } = "";
}

public sealed class BackupMetadata
{
    public string BackupId { get; set; } = "";
    public long CreatedAt { get; set; }
    public bool HadCurrentRunSave { get; set; }
    public bool HadCurrentRunBackup { get; set; }
    public string SourceSnapshotFilePath { get; set; } = "";
}
