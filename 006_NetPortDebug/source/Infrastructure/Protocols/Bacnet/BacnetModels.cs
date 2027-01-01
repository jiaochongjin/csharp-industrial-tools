namespace NetPortDebug.Infrastructure.Protocols.Bacnet;

/// <summary>通过 I-Am 通告发现到的 BACnet 设备。</summary>
public sealed record BacnetDeviceInfo(
    uint DeviceId,
    string Ip,
    int Port,
    ushort VendorId,
    uint MaxApdu,
    string AddressText);

/// <summary>下拉选项（纯值类型，避免 ViewModel 直接引用协议库枚举）。</summary>
public sealed record BacnetNamedOption(string DisplayName, int Value);

/// <summary>读写对象定位：对象类型 + 实例号。</summary>
public sealed record BacnetObjectRef(int ObjectType, uint Instance);

/// <summary>属性读取结果。</summary>
public sealed record BacnetReadResult(string ValueText, string TypeText, string StatusText);
