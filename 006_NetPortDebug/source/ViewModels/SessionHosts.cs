using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

// 各协议页的多会话宿主：负责按需创建独立会话实例（每个实例有各自的连接参数、状态、收发记录）。
// 注意：协议 ViewModel 不再注册到 DI 单例，全部由宿主按会话逐个创建。

public sealed class GenericDebugHostViewModel : SessionHostViewModel<GenericDebugViewModel>
{
    public GenericDebugHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new GenericDebugViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "G", protocolTitle: "通用 TCP/UDP")
    {
    }
}

public sealed class ModbusHostViewModel : SessionHostViewModel<ModbusViewModel>
{
    public ModbusHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new ModbusViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "M", protocolTitle: "Modbus TCP")
    {
    }
}

public sealed class S7HostViewModel : SessionHostViewModel<S7ViewModel>
{
    public S7HostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new S7ViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "S7", protocolTitle: "西门子 S7")
    {
    }
}

public sealed class FinsHostViewModel : SessionHostViewModel<FinsViewModel>
{
    public FinsHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new FinsViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "F", protocolTitle: "欧姆龙 FINS")
    {
    }
}

public sealed class McHostViewModel : SessionHostViewModel<McViewModel>
{
    public McHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new McViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "MC", protocolTitle: "三菱 MC")
    {
    }
}

public sealed class OpcUaHostViewModel : SessionHostViewModel<OpcUaViewModel>
{
    public OpcUaHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new OpcUaViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "UA", protocolTitle: "OPC UA")
    {
    }
}

public sealed class MqttHostViewModel : SessionHostViewModel<MqttViewModel>
{
    public MqttHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new MqttViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "MQ", protocolTitle: "MQTT")
    {
    }
}

public sealed class EtherNetIpHostViewModel : SessionHostViewModel<EtherNetIpViewModel>
{
    public EtherNetIpHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new EtherNetIpViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "EIP", protocolTitle: "EtherNet/IP")
    {
    }
}

public sealed class AdsHostViewModel : SessionHostViewModel<AdsViewModel>
{
    public AdsHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new AdsViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "ADS", protocolTitle: "TwinCAT ADS")
    {
    }
}

public sealed class BacnetHostViewModel : SessionHostViewModel<BacnetViewModel>
{
    public BacnetHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new BacnetViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "BAC", protocolTitle: "BACnet/IP")
    {
    }
}

public sealed class SnmpHostViewModel : SessionHostViewModel<SnmpViewModel>
{
    public SnmpHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new SnmpViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "SNMP", protocolTitle: "SNMP")
    {
    }
}

public sealed class HttpWebSocketHostViewModel : SessionHostViewModel<HttpWebSocketViewModel>
{
    public HttpWebSocketHostViewModel(IAppLogService log, IFrameLogService frames)
        : base(tag => new HttpWebSocketViewModel(new SessionLogService(log, tag), new SessionFrameLogService(frames, tag)), "HTTP", protocolTitle: "HTTP / WebSocket")
    {
    }
}
