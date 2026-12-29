using Fins.Core.Tags;
using Fins.AvaloniaApp.Infrastructure;

namespace Fins.AvaloniaApp.ViewModels;

/// <summary>变量监视表中的一行。</summary>
public sealed class TagRowViewModel : ObservableObject
{
    private string _valueText = "—";
    private string _updatedText = "—";
    private bool _isOk = true;

    public TagRowViewModel(PlcTag tag)
    {
        Tag = tag;
    }

    public PlcTag Tag { get; }

    public string Name => Tag.Name;

    public string TypeText => Tag.IsArray
        ? $"{Tag.DataType.ToDisplayName()}[{Tag.ArrayLength}]"
        : Tag.DataType.ToDisplayName();

    public string AddressText => Tag.IsInternal
        ? string.IsNullOrWhiteSpace(Tag.CodesysAddress) ? "—（内部变量）" : Tag.CodesysAddress
        : $"{Tag.CodesysAddress} → {Tag.FinsAddressText}";

    public string DirectionText => Tag.Direction switch
    {
        TagDirection.Read => "只读",
        TagDirection.Write => "写 / 回读",
        _ => "读写"
    };

    public string ValueText
    {
        get => _valueText;
        private set => SetProperty(ref _valueText, value);
    }

    public string UpdatedText
    {
        get => _updatedText;
        private set => SetProperty(ref _updatedText, value);
    }

    public bool IsOk
    {
        get => _isOk;
        private set => SetProperty(ref _isOk, value);
    }

    public void Apply(TagSnapshot snapshot)
    {
        ValueText = snapshot.Ok ? snapshot.Text : $"ERR: {snapshot.Error}";
        UpdatedText = snapshot.Timestamp.ToString("HH:mm:ss.fff");
        IsOk = snapshot.Ok;
    }
}

/// <summary>轴反馈数组中的一行（一个元素）。</summary>
public sealed class FeedbackRowViewModel : ObservableObject
{
    private double _position;
    private double _torque;
    private double _velocity;
    private int _state;

    public FeedbackRowViewModel(int index)
    {
        Index = index;
    }

    public int Index { get; }

    public double Position
    {
        get => _position;
        set => SetProperty(ref _position, value);
    }

    public double Torque
    {
        get => _torque;
        set => SetProperty(ref _torque, value);
    }

    public double Velocity
    {
        get => _velocity;
        set => SetProperty(ref _velocity, value);
    }

    public int State
    {
        get => _state;
        set => SetProperty(ref _state, value);
    }
}
