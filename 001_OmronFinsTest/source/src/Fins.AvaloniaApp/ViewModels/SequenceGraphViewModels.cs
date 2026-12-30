using System.Collections.ObjectModel;
using System.Windows.Input;
using Avalonia;
using Fins.Core.Sequencing;
using Fins.AvaloniaApp.Infrastructure;

namespace Fins.AvaloniaApp.ViewModels;

/// <summary>流程图中的一个步骤节点（包装 TestSequenceStep，供 Nodify.Avalonia 绑定与属性编辑）。</summary>
public sealed class SequenceNodeViewModel : ObservableObject
{
    private Point _location;
    private Size _size;
    private bool _isActive;
    private bool _isSelected;
    private bool _hasIncoming;
    private bool _hasOutgoing;

    public SequenceNodeViewModel(TestSequenceStep step, ObservableCollection<string>? variableOptions = null)
    {
        Step = step;
        step.Kind = SequenceStepCatalog.NormalizeKind(step.Kind);
        VariableOptions = variableOptions ?? new ObservableCollection<string>();
        _location = new Point(step.X, step.Y);
        Input = new SequenceConnectorViewModel(this, isInput: true, "in", "入");
        if (IsBranchNode)
        {
            PassOutput = new SequenceConnectorViewModel(this, isInput: false, TestSequenceGraph.PortPass, TestSequenceGraph.PositivePortName(Step));
            FailOutput = new SequenceConnectorViewModel(this, isInput: false, TestSequenceGraph.PortFail, TestSequenceGraph.NegativePortName(Step));
            Output = PassOutput;
            OutputList = new[] { PassOutput, FailOutput };
        }
        else
        {
            Output = new SequenceConnectorViewModel(this, isInput: false, TestSequenceGraph.PortOut, "出");
            OutputList = new[] { Output };
        }

        InputList = new[] { Input };
        InitializeWriteItems();
        AddWriteItemCommand = new RelayCommand(AddWriteItem);
    }

    /// <summary>节点属性面板“变量名”下拉选项，来源为变量监视页当前变量表（与主窗口共享同一个集合）。</summary>
    public ObservableCollection<string> VariableOptions { get; }

    public TestSequenceStep Step { get; }

    public string Id => Step.Id;

    public string Kind => Step.Kind;

    public bool IsDecision => string.Equals(Step.Kind, "assert", StringComparison.OrdinalIgnoreCase);

    public bool IsWaitUntil => string.Equals(Step.Kind, "waitUntil", StringComparison.OrdinalIgnoreCase);

    /// <summary>是否为多种结果节点（判定 assert / 等待条件 waitUntil）：1 进 2 出，正向走通过/满足，负向走不通过/超时。</summary>
    public bool IsBranchNode => IsDecision || IsWaitUntil;

    /// <summary>选中节点时属性面板中的分支提示。</summary>
    public string BranchHint => IsWaitUntil
        ? "等待条件节点为 1 进 2 出：顶部输入，底部左侧绿点为「满足」、右侧红点为「超时」。超时填 0 表示一直等待，不会走超时分支；超时大于 0 且等待超时后，若「超时」端口已连线则继续执行超时分支，未连线则终止本轮并报错。"
        : "判定节点为 1 进 2 出：顶部输入，底部左侧绿点为「通过」、右侧红点为「不通过」。不通过分支未连线时，判定不通过会直接终止本轮并报错；已连线则继续执行该分支。";

    public string KindTitle => SequenceStepCatalog.KindTitle(Step.Kind);

    public string Badge => SequenceStepCatalog.Badge(Step.Kind);

    public string Summary => SequenceStepCatalog.Summary(Step);

    public SequenceConnectorViewModel Input { get; }

    /// <summary>主输出端口（普通节点为「出」，分支节点为正向端口「通过」或「满足」）。</summary>
    public SequenceConnectorViewModel Output { get; }

    /// <summary>分支节点的正向输出（判定「通过」/ 等待条件「满足」）。</summary>
    public SequenceConnectorViewModel? PassOutput { get; }

    /// <summary>分支节点的负向输出（判定「不通过」/ 等待条件「超时」）。</summary>
    public SequenceConnectorViewModel? FailOutput { get; }

    /// <summary>按端口键取输出连接器：普通节点 out；分支节点 pass（正向）/ fail（负向），兼容旧数据的 out。</summary>
    public SequenceConnectorViewModel? GetOutput(string? portKey)
    {
        string key = (portKey ?? string.Empty).Trim().ToLowerInvariant();
        if (IsBranchNode)
        {
            if (key == TestSequenceGraph.PortFail)
            {
                return FailOutput;
            }

            if (key == TestSequenceGraph.PortPass || string.IsNullOrEmpty(key) || key == TestSequenceGraph.PortOut)
            {
                return PassOutput;
            }

            return null;
        }

        return string.IsNullOrEmpty(key) || key == TestSequenceGraph.PortOut ? Output : null;
    }

    /// <summary>供 Nodify.Avalonia Node.Input 绑定的端口列表（Node.Input/Output 属性为 IEnumerable）。</summary>
    public IReadOnlyList<SequenceConnectorViewModel> InputList { get; }

    /// <summary>供 Nodify.Avalonia Node.Output 绑定的端口列表（判定为「通过」「不通过」，等待条件为「满足」「超时」）。</summary>
    public IReadOnlyList<SequenceConnectorViewModel> OutputList { get; }

    public Point Location
    {
        get => _location;
        set
        {
            if (SetProperty(ref _location, value))
            {
                Step.X = value.X;
                Step.Y = value.Y;
            }
        }
    }

    public Size Size
    {
        get => _size;
        set => SetProperty(ref _size, value);
    }

    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool HasIncoming
    {
        get => _hasIncoming;
        set => SetProperty(ref _hasIncoming, value);
    }

    public bool HasOutgoing
    {
        get => _hasOutgoing;
        set => SetProperty(ref _hasOutgoing, value);
    }

    public string Tag
    {
        get => Step.Tag ?? string.Empty;
        set
        {
            // 非可编辑下拉框在选项列表刷新时可能把值回推为 null；此时保留序列里原变量名，不静默清空
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            if (string.Equals(Step.Tag ?? string.Empty, value, StringComparison.Ordinal))
            {
                return;
            }

            Step.Tag = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public string Value
    {
        get => Step.Value ?? string.Empty;
        set
        {
            if (string.Equals(Step.Value ?? string.Empty, value ?? string.Empty, StringComparison.Ordinal))
            {
                return;
            }

            Step.Value = value ?? string.Empty;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public string Note
    {
        get => Step.Note ?? string.Empty;
        set
        {
            if (string.Equals(Step.Note ?? string.Empty, value ?? string.Empty, StringComparison.Ordinal))
            {
                return;
            }

            Step.Note = value ?? string.Empty;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public string Condition
    {
        get => string.IsNullOrWhiteSpace(Step.Condition) ? "reached" : Step.Condition!;
        set
        {
            string v = string.IsNullOrWhiteSpace(value) ? "reached" : value.Trim();
            if (string.Equals(Condition, v, StringComparison.Ordinal))
            {
                return;
            }

            Step.Condition = v;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public double Tolerance
    {
        get => Step.Tolerance;
        set
        {
            if (Math.Abs(Step.Tolerance - value) < 1e-9)
            {
                return;
            }

            Step.Tolerance = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public int Index
    {
        get => Step.Index;
        set
        {
            if (Step.Index == value)
            {
                return;
            }

            Step.Index = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public int HoldMs
    {
        get => Step.HoldMs;
        set
        {
            if (Step.HoldMs == value) return;
            Step.HoldMs = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public int DelayMs
    {
        get => Step.DelayMs;
        set
        {
            if (Step.DelayMs == value) return;
            Step.DelayMs = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public int TimeoutMs
    {
        get => Step.TimeoutMs;
        set
        {
            int v = Math.Max(0, value);
            if (Step.TimeoutMs == v) return;
            Step.TimeoutMs = v;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public int PollMs
    {
        get => Step.PollMs;
        set
        {
            if (Step.PollMs == value) return;
            Step.PollMs = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Summary));
        }
    }

    public bool IsWrite => string.Equals(Kind, "write", StringComparison.OrdinalIgnoreCase);

    /// <summary>写变量节点支持一次写入多个变量：属性面板显示写入项列表，而不是单个变量名/目标值输入框。</summary>
    public bool ShowWriteItems => IsWrite;

    public ObservableCollection<SequenceWriteItemViewModel> WriteItems { get; } = new();

    public string WriteCountText => $"写入变量（{WriteItems.Count}）";

    public ICommand AddWriteItemCommand { get; }

    public bool ShowTag => Kind is "pulse" or "waitUntil" or "assert";

    public bool ShowValue => Kind is "waitUntil" or "assert";

    public bool ShowCondition => Kind is "waitUntil" or "assert";

    public bool ShowTolerance => Kind is "waitUntil" or "assert";

    public bool ShowIndex => Kind is "waitUntil" or "assert";

    public bool ShowPoll => Kind == "waitUntil";

    public bool ShowTimeout => Kind == "waitUntil";

    public bool ShowHold => Kind == "pulse";

    public bool ShowDelay => Kind == "delay";

    public bool ShowNote => Kind == "log";

    private void InitializeWriteItems()
    {
        if (!IsWrite)
        {
            return;
        }

        Step.Writes = (Step.Writes ?? new List<TestSequenceWriteItem>())
            .Where(w => w is not null)
            .ToList();
        if (Step.Writes.Count == 0)
        {
            Step.Writes.Add(new TestSequenceWriteItem { Tag = Step.Tag ?? string.Empty, Value = Step.Value ?? "0" });
        }

        foreach (var write in Step.Writes)
        {
            write.Tag ??= string.Empty;
            write.Value ??= string.Empty;
            WriteItems.Add(CreateWriteItem(write));
        }

        SyncWriteLegacyFields();
    }

    private SequenceWriteItemViewModel CreateWriteItem(TestSequenceWriteItem item) =>
        new(this, item, VariableOptions, OnWriteItemChanged, OnWriteItemRemoved);

    public void AddWriteItem()
    {
        if (!IsWrite)
        {
            return;
        }

        var item = new TestSequenceWriteItem { Tag = string.Empty, Value = "0" };
        Step.Writes ??= new List<TestSequenceWriteItem>();
        Step.Writes.Add(item);
        WriteItems.Add(CreateWriteItem(item));
        OnWriteItemsChanged();
    }

    private void OnWriteItemRemoved(SequenceWriteItemViewModel item)
    {
        if (WriteItems.Count <= 1)
        {
            return;
        }

        if (WriteItems.Remove(item) && Step.Writes is not null)
        {
            Step.Writes.Remove(item.Item);
            OnWriteItemsChanged();
        }
    }

    private void OnWriteItemsChanged()
    {
        OnPropertyChanged(nameof(WriteCountText));
        OnWriteItemChanged();
        CommandRequery.Refresh();
    }

    internal void OnWriteItemChanged()
    {
        if (IsWrite && WriteItems.Count > 0)
        {
            Step.Writes ??= new List<TestSequenceWriteItem>();
            Step.Writes.Clear();
            foreach (var item in WriteItems)
            {
                Step.Writes.Add(item.Item);
            }

            // 同步第一项到 Tag/Value，保证旧版读取方式与节点描述仍可用
            Step.Tag = WriteItems[0].Tag;
            Step.Value = WriteItems[0].Value;
        }

        OnPropertyChanged(nameof(Summary));
    }

    private void SyncWriteLegacyFields()
    {
        if (IsWrite && WriteItems.Count > 0)
        {
            Step.Tag = WriteItems[0].Tag;
            Step.Value = WriteItems[0].Value;
        }
    }

    public void SyncToStep()
    {
        Step.Id = Id;
        Step.Kind = Kind;
        Step.X = Location.X;
        Step.Y = Location.Y;
    }
}

/// <summary>写变量节点中的一行“变量名 = 写入值”。变量名只能从变量监视页的变量表中选择，不能手工输入。</summary>
public sealed class SequenceWriteItemViewModel : ObservableObject
{
    private readonly SequenceNodeViewModel _owner;
    private readonly Action<SequenceWriteItemViewModel> _remove;
    private readonly Action _changed;

    public SequenceWriteItemViewModel(
        SequenceNodeViewModel owner,
        TestSequenceWriteItem item,
        ObservableCollection<string> variableOptions,
        Action changed,
        Action<SequenceWriteItemViewModel> remove)
    {
        _owner = owner;
        Item = item;
        VariableOptions = variableOptions;
        _changed = changed;
        _remove = remove;
        RemoveCommand = new RelayCommand(() => _remove(this), () => _owner.WriteItems.Count > 1);
    }

    internal TestSequenceWriteItem Item { get; }

    public ObservableCollection<string> VariableOptions { get; }

    public ICommand RemoveCommand { get; }

    public string Tag
    {
        get => Item.Tag ?? string.Empty;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || string.Equals(Item.Tag ?? string.Empty, value, StringComparison.Ordinal))
            {
                return;
            }

            Item.Tag = value;
            OnPropertyChanged();
            _changed();
        }
    }

    public string Value
    {
        get => Item.Value ?? string.Empty;
        set
        {
            if (string.Equals(Item.Value ?? string.Empty, value ?? string.Empty, StringComparison.Ordinal))
            {
                return;
            }

            Item.Value = value ?? string.Empty;
            OnPropertyChanged();
            _changed();
        }
    }
}

/// <summary>节点上的输入/输出端口，Anchor 由 Nodify.Avalonia 的 NodeInput / NodeOutput 写回。</summary>
public sealed class SequenceConnectorViewModel : ObservableObject
{
    private Point _anchor;
    private bool _isConnected;

    public SequenceConnectorViewModel(SequenceNodeViewModel owner, bool isInput, string portKey = TestSequenceGraph.PortOut, string? label = null)
    {
        Owner = owner;
        IsInput = isInput;
        PortKey = portKey;
        Label = label ?? (isInput ? "入" : "出");
    }

    public SequenceNodeViewModel Owner { get; }

    public bool IsInput { get; }

    /// <summary>端口键：输入为 in；普通输出为 out；分支输出为 pass（通过/满足）/ fail（不通过/超时）。</summary>
    public string PortKey { get; }

    public string Label { get; }

    public string PortTooltip => IsInput
        ? "输入端口：把其他步骤的输出拖到这里"
        : Owner.IsWaitUntil
            ? IsFailOutput
                ? "超时输出（红）：等待超时后走这条分支；未连接则等待超时直接终止本轮并报错（超时填 0 不会触发）"
                : IsPassOutput
                    ? "满足输出（绿）：等待条件满足后走这条分支"
                    : "输出端口：拖到下一步的输入端口"
            : IsFailOutput
                ? "不通过输出（红）：判定不通过时走这条分支；未连接则判定不通过直接终止本轮并报错"
                : IsPassOutput
                    ? "通过输出（绿）：判定通过时走这条分支"
                    : "输出端口：拖到下一步的输入端口";

    /// <summary>是否为分支节点的输出端口（判定 / 等待条件的正向或负向输出）。</summary>
    public bool IsDecisionOutput => !IsInput && (PortKey == TestSequenceGraph.PortPass || PortKey == TestSequenceGraph.PortFail);

    public bool IsPassOutput => !IsInput && PortKey == TestSequenceGraph.PortPass;

    public bool IsFailOutput => !IsInput && PortKey == TestSequenceGraph.PortFail;

    public Point Anchor
    {
        get => _anchor;
        set => SetProperty(ref _anchor, value);
    }

    public bool IsConnected
    {
        get => _isConnected;
        set => SetProperty(ref _isConnected, value);
    }
}

/// <summary>流程图中的一条连线：由前一步的 Output 指向后一步的 Input。</summary>
public sealed class SequenceConnectionViewModel : ObservableObject
{
    public SequenceConnectionViewModel(SequenceConnectorViewModel source, SequenceConnectorViewModel target)
    {
        Source = source;
        Target = target;
    }

    /// <summary>起点：前一步骤的输出端口。</summary>
    public SequenceConnectorViewModel Source { get; }

    /// <summary>终点：后一步骤的输入端口。</summary>
    public SequenceConnectorViewModel Target { get; }

    public bool IsFailBranch => Source.IsFailOutput;
}

/// <summary>拖拽连线过程中的临时连接状态。</summary>
public sealed class PendingConnectionViewModel : ObservableObject
{
    private SequenceConnectorViewModel? _source;
    private SequenceConnectorViewModel? _target;
    private bool _isVisible;
    private Point _targetLocation;

    public SequenceConnectorViewModel? Source
    {
        get => _source;
        set => SetProperty(ref _source, value);
    }

    public SequenceConnectorViewModel? Target
    {
        get => _target;
        set => SetProperty(ref _target, value);
    }

    public bool IsVisible
    {
        get => _isVisible;
        set => SetProperty(ref _isVisible, value);
    }

    public Point TargetLocation
    {
        get => _targetLocation;
        set => SetProperty(ref _targetLocation, value);
    }
}

/// <summary>左侧步骤库条目。</summary>
public sealed class SequencePaletteItemViewModel
{
    public SequencePaletteItemViewModel(SequenceStepKindInfo info)
    {
        Kind = info.Kind;
        Title = info.Title;
        Badge = info.Badge;
        Description = info.Description;
    }

    public string Kind { get; }

    public string Title { get; }

    public string Badge { get; }

    public string Description { get; }
}