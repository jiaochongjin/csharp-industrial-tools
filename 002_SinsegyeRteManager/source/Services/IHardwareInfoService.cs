using SinsegyeRteManager.Models;

namespace SinsegyeRteManager.Services;

/// <summary>
/// 控制器硬件信息采集服务：通过 SSH 读取 CPU 型号、架构、核心 / 线程、主频、缓存、
/// 操作系统、内核版本与内存容量，用于关于页“控制器硬件信息”卡片。
/// </summary>
public interface IHardwareInfoService
{
    /// <summary>读取控制器硬件信息；SSH 命令失败或输出无法解析时抛出异常。</summary>
    Task<ControllerHardwareInfo> ReadAsync(CancellationToken cancellationToken = default);
}