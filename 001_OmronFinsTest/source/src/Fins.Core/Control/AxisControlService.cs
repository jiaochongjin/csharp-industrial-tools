using Fins.Core.Plc;
using Fins.Core.Tags;

namespace Fins.Core.Control;

/// <summary>一条轴上要用到的全部变量句柄（按 GVL_Fins 的命名规律从变量表解析）。</summary>
public sealed class AxisTags
{
    private AxisTags(string prefix)
    {
        Prefix = prefix;
    }

    public string Prefix { get; }

    public PlcTag PowerBtn { get; private init; } = null!;

    public PlcTag Stop { get; private init; } = null!;

    public PlcTag Reset { get; private init; } = null!;

    public PlcTag SetPosition { get; private init; } = null!;

    public PlcTag MovePosition { get; private init; } = null!;

    public PlcTag? InGearBtn { get; private init; }

    public PlcTag TargetPosition { get; private init; } = null!;

    public PlcTag TargetVelocity { get; private init; } = null!;

    public PlcTag PowerOn { get; private init; } = null!;

    public PlcTag Error { get; private init; } = null!;

    public PlcTag? InGear { get; private init; }

    public PlcTag FeedbackPosition { get; private init; } = null!;

    public PlcTag FeedbackTorque { get; private init; } = null!;

    public PlcTag FeedbackVelocity { get; private init; } = null!;

    public PlcTag FeedbackState { get; private init; } = null!;

    public PlcTag? RunStep { get; private init; }

    /// <summary>按 A/B 前缀解析；缺关键变量时返回 null 并给出原因。</summary>
    public static AxisTags? Resolve(TagCatalog catalog, string prefix, out string error)
    {
        prefix = prefix.Trim().ToUpperInvariant();
        error = string.Empty;

        PlcTag Require(string name)
        {
            var tag = catalog.Find(name);
            if (tag is null)
            {
                throw new KeyNotFoundException($"变量表缺少 {name}");
            }

            return tag;
        }

        try
        {
            return new AxisTags(prefix)
            {
                PowerBtn = Require($"x{prefix}AxisPowerBtn"),
                Stop = Require($"x{prefix}AxisStop"),
                Reset = Require($"x{prefix}AxisReset"),
                SetPosition = Require($"x{prefix}AxisSetPosition"),
                MovePosition = Require($"x{prefix}AxisMovePosition"),
                InGearBtn = catalog.Find($"x{prefix}AxisInGearBtn"),
                TargetPosition = Require($"f{prefix}AxisTargetPosition"),
                TargetVelocity = Require($"f{prefix}AxisTargetVelocity"),
                PowerOn = Require($"x{prefix}AxisPowerON"),
                Error = Require($"x{prefix}AxisError"),
                InGear = catalog.Find($"x{prefix}AxisInGear"),
                FeedbackPosition = Require($"f{prefix}AxisFeedbackPosition"),
                FeedbackTorque = Require($"f{prefix}AxisFeedbackTorque"),
                FeedbackVelocity = Require($"f{prefix}AxisFeedbackVelocity"),
                FeedbackState = Require($"i{prefix}AxisFeedbackState"),
                RunStep = catalog.Find($"i{prefix}AxisRunStep")
            };
        }
        catch (KeyNotFoundException ex)
        {
            error = ex.Message;
            return null;
        }
    }
}

/// <summary>
/// 单轴命令层：把“使能/停止/复位/设定位置/移动/齿轮”翻译成变量写入与按钮脉冲。
/// WPF 界面、后台命令行、测试序列都复用这一层，避免逻辑分散。
/// </summary>
public sealed class AxisControlService
{
    private readonly OmronPlcChannel _channel;

    public AxisControlService(OmronPlcChannel channel, AxisTags tags)
    {
        _channel = channel ?? throw new ArgumentNullException(nameof(channel));
        Tags = tags ?? throw new ArgumentNullException(nameof(tags));
    }

    public AxisTags Tags { get; }

    /// <summary>按钮保持时间，默认 200 ms。</summary>
    public int ButtonHoldMs { get; set; } = 200;

    /// <summary>使能：切换开关（当前 0 写 1，当前 1 写 0）。</summary>
    public Task PowerOnAsync(CancellationToken ct = default) => ToggleAsync(Tags.PowerBtn, ct);

    public Task StopAsync(CancellationToken ct = default) => PulseAsync(Tags.Stop, ct);

    public Task ResetAsync(CancellationToken ct = default) => PulseAsync(Tags.Reset, ct);

    public Task SetPositionAsync(CancellationToken ct = default) => PulseAsync(Tags.SetPosition, ct);

    public Task MoveAsync(CancellationToken ct = default) => PulseAsync(Tags.MovePosition, ct);

    public Task EngageGearAsync(CancellationToken ct = default)
    {
        if (Tags.InGearBtn is null)
        {
            throw new InvalidOperationException($"轴 {Tags.Prefix} 没有齿轮（InGear）按钮变量。");
        }

        // 与使能按钮一致：切换开关（当前 0 写 1，当前 1 写 0）
        return ToggleAsync(Tags.InGearBtn, ct);
    }

    /// <summary>切换 BOOL 变量：读当前值后写反值；读失败时按当前 0 处理写 1；写后回读校验。</summary>
    private async Task ToggleAsync(PlcTag tag, CancellationToken ct)
    {
        var snapshot = await _channel.ReadTagAsync(tag, ct).ConfigureAwait(false);
        var current = snapshot.Ok && snapshot.Value is bool b && b;
        var target = !current;
        await _channel.WriteTagAsync(tag, target, ct).ConfigureAwait(false);
        var check = await _channel.ReadTagAsync(tag, ct).ConfigureAwait(false);
        if (!check.Ok || check.Value is not bool actual || actual != target)
        {
            throw new InvalidOperationException(
                $"切换 {tag.Name} 后回读不一致：期望 {(target ? 1 : 0)}，实际 {(check.Ok ? check.Text : check.Error)}");
        }
    }

    /// <summary>先写目标速度再写目标位置（顺序对 PLC 侧更安全）。</summary>
    public async Task ApplyTargetAsync(double position, double velocity, CancellationToken ct = default)
    {
        await _channel.WriteTagAsync(Tags.TargetVelocity, velocity, ct).ConfigureAwait(false);
        await _channel.WriteTagAsync(Tags.TargetPosition, position, ct).ConfigureAwait(false);
    }

    public async Task SetTargetPositionAsync(double position, CancellationToken ct = default) =>
        await _channel.WriteTagAsync(Tags.TargetPosition, position, ct).ConfigureAwait(false);

    public async Task SetTargetVelocityAsync(double velocity, CancellationToken ct = default) =>
        await _channel.WriteTagAsync(Tags.TargetVelocity, velocity, ct).ConfigureAwait(false);

    private Task PulseAsync(PlcTag tag, CancellationToken ct) => _channel.PulseAsync(tag, ButtonHoldMs, ct);
}
