using System.Collections.ObjectModel;
using System.Windows.Input;
using Fins.Core.Control;
using Fins.Core.Plc;
using Fins.Core.Tags;
using Fins.AvaloniaApp.Infrastructure;

namespace Fins.AvaloniaApp.ViewModels;

/// <summary>单个轴面板的 ViewModel：目标值、命令按钮、反馈表。</summary>
public sealed class AxisViewModel : ObservableObject
{
    private readonly AxisControlService _control;
    private readonly Action<string> _log;

    private double _targetPosition;
    private double _targetVelocity = 10;
    private bool _isPowerOn;
    private bool _isError;
    private bool _isInGear;
    private string _runStepText = "—";
    private string _replyText = "就绪";
    private string _targetReadbackText = "—";

    public AxisViewModel(string prefix, OmronPlcChannel channel, TagCatalog catalog, Action<string> log)
    {
        _log = log;
        Prefix = prefix.ToUpperInvariant();
        var tags = AxisTags.Resolve(catalog, Prefix, out string error)
                   ?? throw new InvalidOperationException($"轴 {Prefix} 变量解析失败：{error}");
        _control = new AxisControlService(channel, tags);
        Tags = tags;

        Feedback = new ObservableCollection<FeedbackRowViewModel>();
        for (int i = 0; i < Math.Max(1, tags.FeedbackPosition.ArrayLength); i++)
        {
            Feedback.Add(new FeedbackRowViewModel(i));
        }

        PowerCommand = new AsyncRelayCommand(() => RunAsync("使能", () => _control.PowerOnAsync()), onError: LogError);
        StopCommand = new AsyncRelayCommand(() => RunAsync("停止", () => _control.StopAsync()), onError: LogError);
        ResetCommand = new AsyncRelayCommand(() => RunAsync("复位", () => _control.ResetAsync()), onError: LogError);
        SetPositionCommand = new AsyncRelayCommand(() => RunAsync("设定位置", () => _control.SetPositionAsync()), onError: LogError);
        MoveCommand = new AsyncRelayCommand(() => RunAsync("移动到位置", () => _control.MoveAsync()), onError: LogError);
        GearCommand = new AsyncRelayCommand(() => RunAsync("齿轮同步", () => _control.EngageGearAsync()), onError: LogError);
        ApplyTargetCommand = new AsyncRelayCommand(ApplyTargetAsync, onError: LogError);
    }

    public string Prefix { get; }

    public string Title => $"轴 {Prefix}";

    public AxisTags Tags { get; }

    public ObservableCollection<FeedbackRowViewModel> Feedback { get; }

    public bool HasInGear => Tags.InGearBtn is not null;

    /// <summary>齿轮同步按钮提示：未配置该轴 InGear 变量时按钮置灰并说明原因。</summary>
    public string GearHint => HasInGear ? "切换该轴齿轮同步" : "当前变量表未配置该轴 InGear 变量，齿轮同步不可用";

    public double TargetPosition
    {
        get => _targetPosition;
        set => SetProperty(ref _targetPosition, value);
    }

    public double TargetVelocity
    {
        get => _targetVelocity;
        set => SetProperty(ref _targetVelocity, value);
    }

    public bool IsPowerOn
    {
        get => _isPowerOn;
        private set => SetProperty(ref _isPowerOn, value);
    }

    public bool IsError
    {
        get => _isError;
        private set => SetProperty(ref _isError, value);
    }

    public bool IsInGear
    {
        get => _isInGear;
        private set => SetProperty(ref _isInGear, value);
    }

    public string RunStepText
    {
        get => _runStepText;
        private set => SetProperty(ref _runStepText, value);
    }

    public string ReplyText
    {
        get => _replyText;
        private set => SetProperty(ref _replyText, value);
    }

    public string TargetReadbackText
    {
        get => _targetReadbackText;
        private set => SetProperty(ref _targetReadbackText, value);
    }

    public ICommand PowerCommand { get; }

    public ICommand StopCommand { get; }

    public ICommand ResetCommand { get; }

    public ICommand SetPositionCommand { get; }

    public ICommand MoveCommand { get; }

    public ICommand GearCommand { get; }

    public ICommand ApplyTargetCommand { get; }

    /// <summary>用一轮轮询结果刷新面板显示。</summary>
    public void Apply(IReadOnlyDictionary<string, TagSnapshot> map)
    {
        IsPowerOn = ReadBool(map, Tags.PowerOn.Name);
        IsError = ReadBool(map, Tags.Error.Name);
        if (Tags.InGear is not null)
        {
            IsInGear = ReadBool(map, Tags.InGear.Name);
        }

        if (map.TryGetValue(Tags.FeedbackPosition.Name, out var position) && position.Ok)
        {
            var values = AsDoubleArray(position.Value);
            for (int i = 0; i < Feedback.Count && i < values.Length; i++)
            {
                Feedback[i].Position = values[i];
            }
        }

        if (map.TryGetValue(Tags.FeedbackTorque.Name, out var torque) && torque.Ok)
        {
            var values = AsDoubleArray(torque.Value);
            for (int i = 0; i < Feedback.Count && i < values.Length; i++)
            {
                Feedback[i].Torque = values[i];
            }
        }

        if (map.TryGetValue(Tags.FeedbackVelocity.Name, out var velocity) && velocity.Ok)
        {
            var values = AsDoubleArray(velocity.Value);
            for (int i = 0; i < Feedback.Count && i < values.Length; i++)
            {
                Feedback[i].Velocity = values[i];
            }
        }

        if (map.TryGetValue(Tags.FeedbackState.Name, out var state) && state.Ok)
        {
            var values = AsIntArray(state.Value);
            for (int i = 0; i < Feedback.Count && i < values.Length; i++)
            {
                Feedback[i].State = values[i];
            }
        }

        RunStepText = Tags.RunStep is null || !map.TryGetValue(Tags.RunStep.Name, out var step) || !step.Ok
            ? "—"
            : step.Text;
    }

    private async Task ApplyTargetAsync()
    {
        await RunAsync("下发目标", () => _control.ApplyTargetAsync(TargetPosition, TargetVelocity));
        TargetReadbackText = $"位置 {TargetPosition:0.###} / 速度 {TargetVelocity:0.###}";
    }

    private async Task RunAsync(string action, Func<Task> work)
    {
        await work();
        ReplyText = $"{DateTime.Now:HH:mm:ss} {action} 已发送";
        _log($"[轴 {Prefix}] {action} 已发送");
    }

    private void LogError(Exception ex)
    {
        ReplyText = $"{DateTime.Now:HH:mm:ss} 失败：{ex.Message}";
        _log($"[轴 {Prefix}] 命令失败：{ex.Message}");
    }

    private static bool ReadBool(IReadOnlyDictionary<string, TagSnapshot> map, string name) =>
        map.TryGetValue(name, out var snapshot) && snapshot.Ok && snapshot.AsBool();

    private static double[] AsDoubleArray(object? value) => value switch
    {
        double[] doubles => doubles,
        float[] floats => floats.Select(x => (double)x).ToArray(),
        int[] ints => ints.Select(x => (double)x).ToArray(),
        short[] shorts => shorts.Select(x => (double)x).ToArray(),
        double single => new[] { single },
        _ => Array.Empty<double>()
    };

    private static int[] AsIntArray(object? value) => value switch
    {
        short[] shorts => shorts.Select(x => (int)x).ToArray(),
        int[] ints => ints,
        double[] doubles => doubles.Select(x => (int)x).ToArray(),
        ushort[] words => words.Select(x => (int)x).ToArray(),
        short single => new[] { (int)single },
        _ => Array.Empty<int>()
    };
}
