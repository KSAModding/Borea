namespace Borea.Core.History;

public enum TaskKind
{
    IndexRefresh,
    ModInstall,
    PackInstall,
    Update,
    UpdateAll,
    LoaderInstall,
    ModRemoval,
    ModListImport,
    ManualReplace,
    ModHandover,
    LibraryFolderChange,
    BackupRestore,
    BackupDelete,
    PackUpdate,

    /// <summary>Borea replaces itself with a newer release.</summary>
    BoreaUpdate,

    /// <summary>The game build of the settings is copied for an instance.</summary>
    GameBuildKeep,

    /// <summary>Every instance gets its own copy of the mods that it shares with others.</summary>
    SharedModCopy,
}
