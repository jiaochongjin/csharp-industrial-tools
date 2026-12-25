using EcatTest.Core.Models;

namespace EcatTest.Services;

/// <summary>SOEM 主站服务：打开网口、扫描、状态切换、SDO、PDO 映射与周期收发。</summary>
public interface IEcatMasterService : IDisposable
{
    bool IsNativeLoaded { get; }

    string NativeVersionText { get; }

    bool IsOpen { get; }

    bool IsCyclicRunning { get; }

    EcatPdoInfo? CurrentPdoInfo { get; }

    IReadOnlyList<EcatAdapterInfo> GetAdapters();

    EcatScanResult Scan(EcatAdapterInfo adapter);

    void CloseMaster();

    IReadOnlyList<EcatSlaveInfo> ReadSlaves(bool readStates);

    EcatStateChangeResult SetState(int slaveIndex, int targetState, int timeoutMs);

    SdoResult SdoRead(int slaveIndex, ushort index, byte subIndex, int timeoutMs);

    SdoResult SdoWrite(int slaveIndex, ushort index, byte subIndex, byte[] data, int timeoutMs);

    CyclicStartResult StartCyclic(long cycleUs);

    void StopCyclic();

    void UpdateOutputs(byte[] outputs);

    CycleSnapshot GetCycleSnapshot();
}

public interface IEsiCatalogService
{
    string EsiDirectory { get; }

    IReadOnlyList<EsiDevice> Devices { get; }

    IReadOnlyList<string> LoadErrors { get; }

    event Action? CatalogChanged;

    EsiImportResult Reload();

    EsiImportResult ImportPaths(IEnumerable<string> paths);

    void RemoveFile(string sourceFile);

    void ApplyMatches(IEnumerable<EcatSlaveInfo> slaves);
}

public interface IFrameCaptureService : IDisposable
{
    bool IsMonitoring { get; }

    int MaxRetained { get; set; }

    int RetainedCount { get; }

    long DroppedTotal { get; }

    long ClearVersion { get; }

    void Start();

    void Stop();

    void SetMonitoring(bool enabled);

    void Clear();

    IReadOnlyList<EcatFrameRecord> GetAll();

    FrameCaptureDelta Pull(long afterSequence);

    int ExportPcap(string filePath, out string error);
}

public interface IAppSettingsService
{
    AppSettings Current { get; }

    string? LastError { get; }

    void Save();
}

public interface IThemeService
{
    AppThemeMode CurrentMode { get; }

    void Initialize();

    void Apply(AppThemeMode mode);

    void AttachWindow(System.Windows.Window window);

    void DetachWindow();
}

public interface IFolderPickerService
{
    string? PickFolder(string title, string? initialDirectory = null);
}