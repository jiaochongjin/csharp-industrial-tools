using NetPortDebug.Infrastructure.Protocols.Ads;
using NetPortDebug.Infrastructure.Protocols.Bacnet;
using NetPortDebug.Infrastructure.Protocols.EtherNetIp;
using NetPortDebug.Infrastructure.Protocols.Fins;
using NetPortDebug.Infrastructure.Protocols.Http;
using NetPortDebug.Infrastructure.Protocols.Mc;
using NetPortDebug.Infrastructure.Protocols.Modbus;
using NetPortDebug.Infrastructure.Protocols.Mqtt;
using NetPortDebug.Infrastructure.Protocols.OpcUa;
using NetPortDebug.Infrastructure.Protocols.Siemens;
using NetPortDebug.Infrastructure.Protocols.Snmp;
using NetPortDebug.Services.Protocols.Fins;

namespace NetPortDebug.Services;

/// <summary>
/// 协议服务工厂：集中创建 Infrastructure 层协议适配器并向上层暴露 Services 层接口。
/// 全局单例经 DI 注入到各会话宿主，每次新建会话获得互相独立的适配器实例。
/// </summary>
public sealed class ProtocolServiceFactory : IProtocolServiceFactory
{
    public IAdsService CreateAds() => new AdsClientAdapter();

    public IBacnetService CreateBacnet() => new BacnetClientAdapter();

    public IEtherNetIpService CreateEtherNetIp() => new EtherNetIpAdapter();

    public IFinsService CreateFins(FinsOptions options) => new FinsClient(options);

    public IHttpService CreateHttp() => new HttpClientService();

    public IWebSocketService CreateWebSocket() => new WebSocketClientAdapter();

    public IMcService CreateMc() => new McClientAdapter();

    public IModbusMasterService CreateModbusMaster() => new ModbusMasterAdapter();

    public IModbusServerService CreateModbusServer() => new ModbusServerAdapter();

    public IMqttService CreateMqtt() => new MqttClientAdapter();

    public IOpcUaService CreateOpcUa() => new OpcUaAdapter();

    public IS7Service CreateS7() => new S7ClientAdapter();

    public ISnmpService CreateSnmp() => new SnmpClientAdapter();
}
