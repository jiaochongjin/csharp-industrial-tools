using NetPortDebug.Core.Codecs;
using NetPortDebug.Services.Protocols.Ads;
using NetPortDebug.Services.Protocols.Bacnet;
using NetPortDebug.Services.Protocols.EtherNetIp;
using NetPortDebug.Services.Protocols.Fins;
using NetPortDebug.Services.Protocols.Http;
using NetPortDebug.Services.Protocols.Mc;
using NetPortDebug.Services.Protocols.Modbus;
using NetPortDebug.Services.Protocols.Mqtt;
using NetPortDebug.Services.Protocols.OpcUa;
using NetPortDebug.Services.Protocols.Siemens;
using NetPortDebug.Services.Protocols.Snmp;

namespace NetPortDebug.Services;

// 协议服务接口：ViewModel 只依赖本文件中的 Service 接口，不直接引用 Infrastructure.Protocols.* 下的适配器实现。
// 实现类位于 Infrastructure/Protocols/<协议>/，由 ProtocolServiceFactory 创建并经 DI 注入到会话宿主。

public interface IAdsService : IDisposable
{
    bool IsConnected { get; }
    string RemoteEndpoint { get; }
    Task ConnectAsync(AdsConnectionParams parameters, CancellationToken ct);
    Task DisconnectAsync(CancellationToken ct);
    Task<AdsDeviceStateInfo> ReadDeviceStateAsync(CancellationToken ct);
    Task<AdsReadResult> ReadSymbolAsync(string symbolName, CancellationToken ct);
    Task WriteSymbolAsync(string symbolName, string text, CancellationToken ct);
    Task<AdsReadResult> ReadByAddressAsync(uint group, uint offset, int size, PlcDataType codecType, CancellationToken ct);
    Task WriteByAddressAsync(uint group, uint offset, byte[] data, CancellationToken ct);
}

public interface IBacnetService : IDisposable
{
    bool IsConnected { get; }
    string RemoteEndpoint { get; }
    IReadOnlyList<BacnetNamedOption> ObjectTypeOptions { get; }
    IReadOnlyList<BacnetNamedOption> PropertyOptions { get; }
    Task ConnectAsync(string localIp, int port, int timeoutMs, CancellationToken ct);
    Task<IReadOnlyList<BacnetDeviceInfo>> DiscoverAsync(int? lowLimit, int? highLimit, int waitMs, CancellationToken ct);
    Task<BacnetReadResult> ReadAsync(BacnetDeviceInfo device, BacnetObjectRef obj, int propertyId, CancellationToken ct);
    Task WriteAsync(BacnetDeviceInfo device, BacnetObjectRef obj, int propertyId, string valueText, CancellationToken ct);
    void Disconnect();
}

public interface IEtherNetIpService : IDisposable
{
    bool IsConnected { get; }
    string RemoteEndpoint { get; }
    Task ConnectAsync(EnipConnectionOptions options, CancellationToken ct);
    void Disconnect();
    Task<EnipReadResult> ReadAsync(string tagName, EnipDataType type, int elementCount, CancellationToken ct);
    Task WriteAsync(string tagName, EnipDataType type, int elementCount, string valueText, CancellationToken ct);
    Task<IReadOnlyList<EnipTagInfo>> ListTagsAsync(CancellationToken ct);
}

public interface IFinsService : IDisposable
{
    bool IsConnected { get; }
    byte AssignedNode { get; }
    byte PlcNode { get; }
    Task ConnectAsync(CancellationToken ct = default);
    Task DisconnectAsync();
    Task<ushort[]> ReadWordsAsync(FinsMemoryArea area, int wordAddress, int count, CancellationToken ct = default);
    Task<bool[]> ReadBitsAsync(FinsMemoryArea area, int wordAddress, int bitPosition, int count, CancellationToken ct = default);
    Task WriteWordsAsync(FinsMemoryArea area, int wordAddress, IReadOnlyList<ushort> words, CancellationToken ct = default);
    Task WriteBitAsync(FinsMemoryArea area, int wordAddress, int bitPosition, bool value, CancellationToken ct = default);
}

public interface IHttpService
{
    Task<HttpResponse> SendAsync(
        string method,
        string url,
        IReadOnlyList<KeyValuePair<string, string>> headers,
        byte[] body,
        string? contentType,
        int timeoutMs,
        CancellationToken cancellationToken);
}

public interface IWebSocketService : IDisposable
{
    bool IsConnected { get; }
    string Remote { get; }
    Task ConnectAsync(string url, IReadOnlyList<KeyValuePair<string, string>> headers, CancellationToken cancellationToken);
    Task SendAsync(byte[] payload, bool isText, CancellationToken cancellationToken);
    Task ReceiveLoopAsync(Func<byte[], bool, Task> onMessage, CancellationToken cancellationToken);
    Task DisconnectAsync(CancellationToken cancellationToken);
}

public interface IMcService : IDisposable
{
    bool IsConnected { get; }
    string RemoteEndpoint { get; }
    bool TryParseDevice(string? text, out string code, out string address);
    bool IsSupportedDevice(string code);
    Task ConnectAsync(McConnectionOptions options, CancellationToken cancellationToken);
    Task DisconnectAsync(CancellationToken cancellationToken);
    Task<McReadValue> ReadSingleAsync(string deviceCode, string address, PlcDataType type, ushort stringPoints, CancellationToken cancellationToken);
    Task<IReadOnlyList<McReadValue>> ReadBatchAsync(string deviceCode, string address, PlcDataType type, ushort length, CancellationToken cancellationToken);
    Task WriteSingleAsync(string deviceCode, string address, PlcDataType type, string valueText, CancellationToken cancellationToken);
    Task RemoteOperationAsync(McRemoteOperation operation, CancellationToken cancellationToken);
}

public interface IModbusMasterService : IDisposable
{
    bool IsConnected { get; }
    string RemoteEndpoint { get; }
    Task ConnectAsync(string host, int port, byte unitId, int timeoutMs, CancellationToken cancellationToken);
    Task DisconnectAsync(CancellationToken cancellationToken);
    Task<byte[]> ReadCoilsAsync(byte unitId, ushort address, ushort count, CancellationToken cancellationToken);
    Task<byte[]> ReadDiscreteInputsAsync(byte unitId, ushort address, ushort count, CancellationToken cancellationToken);
    Task<byte[]> ReadHoldingRegistersAsync(byte unitId, ushort address, ushort count, CancellationToken cancellationToken);
    Task<byte[]> ReadInputRegistersAsync(byte unitId, ushort address, ushort count, CancellationToken cancellationToken);
    Task WriteSingleCoilAsync(byte unitId, ushort address, bool value, CancellationToken cancellationToken);
    Task WriteSingleRegisterAsync(byte unitId, ushort address, byte[] value, CancellationToken cancellationToken);
    Task WriteMultipleCoilsAsync(byte unitId, ushort address, bool[] values, CancellationToken cancellationToken);
    Task WriteMultipleRegistersAsync(byte unitId, ushort address, byte[] data, CancellationToken cancellationToken);
}

public interface IModbusServerService : IDisposable
{
    bool IsRunning { get; }
    int ConnectionCount { get; }
    int WriteRequestCount { get; }
    string LastAccessSummary { get; }
    event Action? Changed;
    void Start(int port, byte unitId);
    void Stop();
    IReadOnlyList<ModbusServerClientInfo> GetConnectedClients();
    void WriteHoldingRegisters(byte unitId, ushort address, byte[] data);
    void WriteCoils(byte unitId, ushort address, bool[] values);
    int GetHoldingRegisterCount(byte unitId);
    ushort[] ReadHoldingRegisters(byte unitId, int startAddress, int count);
    void WriteHoldingRegister(byte unitId, int address, ushort value);
    int GetAreaCapacity(ModbusArea area, byte unitId);
    ushort[] ReadRegisters(ModbusArea area, byte unitId, int startAddress, int count);
    bool[] ReadBits(ModbusArea area, byte unitId, int startAddress, int count);
    void WriteRegisterValue(ModbusArea area, byte unitId, int address, ushort value);
    void WriteBitValue(ModbusArea area, byte unitId, int address, bool value);
    void FillHoldingRamp(byte unitId, int registerCount);
}

public interface IMqttService : IDisposable
{
    bool IsConnected { get; }
    string RemoteEndpoint { get; }
    event EventHandler<MqttReceivedMessage>? MessageReceived;
    event EventHandler? ConnectionLost;
    Task ConnectAsync(MqttConnectOptions options, CancellationToken cancellationToken);
    Task DisconnectAsync(CancellationToken cancellationToken);
    Task SubscribeAsync(string topic, MqttQosLevel qos, CancellationToken cancellationToken);
    Task UnsubscribeAsync(string topic, CancellationToken cancellationToken);
    Task PublishAsync(string topic, byte[] payload, MqttQosLevel qos, bool retain, CancellationToken cancellationToken);
}

public interface IOpcUaService : IDisposable
{
    bool IsConnected { get; }
    string RemoteEndpoint { get; }
    int MonitoredCount { get; }
    event EventHandler? ConnectionLost;
    Task<IReadOnlyList<OpcUaEndpointSummary>> DiscoverEndpointsAsync(string url, int timeoutMs, CancellationToken cancellationToken);
    Task ConnectAsync(OpcUaConnectOptions options, CancellationToken cancellationToken);
    Task DisconnectAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<OpcUaBrowseNode>> BrowseChildrenAsync(string nodeIdText, CancellationToken cancellationToken);
    Task<OpcUaReadResult> ReadAsync(string nodeIdText, CancellationToken cancellationToken);
    Task<OpcUaWriteResult> WriteAsync(string nodeIdText, string text, CancellationToken cancellationToken);
    Task<OpcUaMonitoredHandle> SubscribeAsync(string nodeIdText, double samplingIntervalMs, double publishingIntervalMs, Action<OpcUaMonitoredUpdate> onUpdate, CancellationToken cancellationToken);
    Task UnsubscribeAsync(OpcUaMonitoredHandle handle, CancellationToken cancellationToken);
}

public interface IS7Service : IDisposable
{
    bool IsConnected { get; }
    string RemoteEndpoint { get; }
    event Action<string>? Disconnected;
    Task ConnectAsync(S7ConnectionParams parameters, CancellationToken ct);
    void Disconnect();
    Task<S7ReadResult> ReadAsync(S7Address address, S7DataType type, int stringMaxLength, CancellationToken ct);
    Task WriteAsync(S7Address address, S7DataType type, string value, int stringMaxLength, CancellationToken ct);
}

public interface ISnmpService : IDisposable
{
    string RemoteEndpoint { get; }
    void Configure(SnmpConnectionOptions options);
    Task<IReadOnlyList<SnmpValueItem>> GetAsync(IReadOnlyList<string> oids, CancellationToken cancellationToken);
    Task<IReadOnlyList<SnmpValueItem>> WalkAsync(string rootOid, int maxCount, IProgress<SnmpValueItem>? progress, CancellationToken cancellationToken);
}

/// <summary>按会话创建协议服务实例的工厂（DI 单例，ViewModel 不直接 new 适配器）。</summary>
public interface IProtocolServiceFactory
{
    IAdsService CreateAds();
    IBacnetService CreateBacnet();
    IEtherNetIpService CreateEtherNetIp();
    IFinsService CreateFins(FinsOptions options);
    IHttpService CreateHttp();
    IWebSocketService CreateWebSocket();
    IMcService CreateMc();
    IModbusMasterService CreateModbusMaster();
    IModbusServerService CreateModbusServer();
    IMqttService CreateMqtt();
    IOpcUaService CreateOpcUa();
    IS7Service CreateS7();
    ISnmpService CreateSnmp();
}
