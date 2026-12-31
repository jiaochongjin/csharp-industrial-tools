using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Fins.Core.Sequencing;
using Fins.TestApp.Infrastructure;
using Tools.Wpf.Common.Logging;

namespace Fins.TestApp.ViewModels;

/// <summary>
/// 单轴测试序列的 ViewModel（Nodify 流程图编辑器）：每条轴各自持有一个独立脚本与执行器，可分别启动、取消并并行运行。
/// 启动后默认不加载任何测试序列，需由用户新建或打开已有序列文件后再编辑、保存、运行。
/// </summary>
public sealed class AxisSequenceViewModel : ObservableObject
{
    public static IReadOnlyList<string> ConditionOptions { get; } = new[]
    {
        "truthy", "falsy", "reached", "==", "!=", ">=", "<=", ">", "<"
    };

    public static IReadOnlyList<SequencePaletteItemViewModel> PaletteItems { get; } =
        SequenceStepCatalog.All.Select(x => new SequencePaletteItemViewModel(x)).ToList();

    private readonly string _configDirectory;
    private string _sequencePath = string.Empty;
    private bool _hasSequence;
    private readonly TestSequenceRunner _runner;
    private readonly Func<bool> _isConnected;
    private readonly Action<string, AppLogLevel> _log;
    private readonly Dispatcher _dispatcher;
    private readonly Action _onStarted;
    private readonly Action _onStopped;

    private TestSequence _sequence = new();
    private string _displayName = string.Empty;
    private CancellationTokenSource? _cts;
    private string? _cancelReason;
    private bool _isRunning;
    private bool _isSelected;
    private string _status = "未运行";
    private string _repeatCountText = "0";
    private string _editorMessage = string.Empty;
    private string _runningSequenceName = string.Empty;
    private int _lastRound;
    private int _totalRounds;
    private int _currentStepIndex;
    private SequenceNodeViewModel? _selectedNode;

    public AxisSequenceViewModel(
        string axis,
        string configDirectory,
        TestSequenceRunner runner,
        Func<bool> isConnected,
        Action<string, AppLogLevel> log,
        Dispatcher dispatcher,
        Action onStarted,
        Action onStopped,
        ObservableCollection<string>? variableOptions = null)
    {
        Axis = axis.Trim().ToUpperInvariant();
        VariableOptions = variableOptions ?? new ObservableCollection<string>();
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _isConnected = isConnected ?? throw new ArgumentNullException(nameof(isConnected));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _onStarted = onStarted ?? throw new ArgumentNullException(nameof(onStarted));
        _onStopped = onStopped ?? throw new ArgumentNullException(nameof(onStopped));
        _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));

        SelectedNodes.CollectionChanged += OnSelectedNodesChanged;
        PendingConnection = new PendingConnectionViewModel();

        RunCommand = new AsyncRelayCommand(RunAsync, () => HasSequence && _isConnected() && !IsRunning,
            ex => _log($"[轴 {Axis}] 序列异常：{ex.Message}", AppLogLevel.Error));
        CancelCommand = new RelayCommand(Cancel, () => IsRunning);
        SaveCommand = new RelayCommand(() => SaveSequence(), () => CanEdit,
            ex => _log($"[轴 {Axis}] 保存序列失败：{ex.Message}", AppLogLevel.Error));
        ValidateCommand = new RelayCommand(Validate, () => CanEdit);
        DeleteNodeCommand = new RelayCommand(
            p => DeleteNode(p as SequenceNodeViewModel),
            p => CanEdit && (p is SequenceNodeViewModel || SelectedNode is not null));
        StartConnectionCommand = new RelayCommand(p =>
        {
            if (!CanEdit)
            {
                return;
            }

            PendingConnection.Source = p as SequenceConnectorViewModel;
            PendingConnection.Target = null;
            PendingConnection.IsVisible = PendingConnection.Source is not null;
        }, p => CanEdit && p is SequenceConnectorViewModel);
        CreateConnectionCommand = new RelayCommand(p =>
        {
            if (!CanEdit)
            {
                return;
            }

            PendingConnection.Target = p switch
            {
                SequenceConnectorViewModel connector => connector,
                SequenceNodeViewModel node => PendingConnection.Source?.IsInput == true ? node.Output : node.Input,
                _ => null
            };
            CompletePendingConnection();
        }, _ => CanEdit);
        DisconnectConnectorCommand = new RelayCommand(OnDisconnectConnector, p => CanEdit && p is SequenceConnectorViewModel);
        RemoveConnectionCommand = new RelayCommand(OnRemoveConnection, p => CanEdit && p is SequenceConnectionViewModel);
        RemoveIncomingCommand = new RelayCommand(OnRemoveIncoming, p => CanEdit && p is SequenceNodeViewModel n && n.HasIncoming);
        RemoveOutgoingCommand = new RelayCommand(OnRemoveOutgoing, p => CanEdit && p is SequenceNodeViewModel n && n.HasOutgoing);

        _runner.RoundStarted += round => _dispatcher.BeginInvoke(new Action(() =>
        {
            _lastRound = round;
            if (_runningSequenceName.Length > 0)
            {
                Status = $"运行中：{_runningSequenceName}（第 {round} 轮）";
            }

            NotifyRunProgress();
        }));
        _runner.StepStarted += step => _dispatcher.BeginInvoke(new Action(() =>
        {
            var activeNode = Nodes.FirstOrDefault(n => ReferenceEquals(n.Step, step));
            _currentStepIndex = activeNode is null ? 0 : Nodes.IndexOf(activeNode) + 1;
            foreach (var node in Nodes)
            {
                node.IsActive = ReferenceEquals(node.Step, step);
            }

            OnPropertyChanged(nameof(CurrentStepText));
        }));
    }

    /// <summary>轴代号：A / B / C ……由测试序列库分配，用于卡片徽标与日志前缀。</summary>
    public string Axis { get; }

    /// <summary>变量监视页当前变量表的变量名列表（与主窗口共享，变量表增删后下拉选项实时同步）。</summary>
    public ObservableCollection<string> VariableOptions { get; }

    /// <summary>序列显示名称：优先使用创建时填写的名称或 JSON 中的 name，缺省为“轴 X 测试序列”。</summary>
    public string Title => string.IsNullOrWhiteSpace(_displayName) ? $"轴 {Axis} 测试序列" : _displayName;

    /// <summary>默认测试序列所在配置目录（供打开/保存对话框作为初始目录）。</summary>
    public string ConfigDirectory => _configDirectory;

    /// <summary>新建后首次保存时建议的文件名。</summary>
    public string DefaultSuggestedFileName => $"test-sequence-{Axis}.json";

    /// <summary>当前轴是否已经新建或打开了测试序列；未打开时页面显示空状态，不展示流程图编辑器。</summary>
    public bool HasSequence => _hasSequence;

    public bool HasNoSequence => !_hasSequence;

    /// <summary>已新建但尚未保存到文件（无文件路径）。</summary>
    public bool IsUntitled => HasSequence && string.IsNullOrWhiteSpace(_sequencePath);

    public string FileName => !HasSequence ? "未打开序列" : IsUntitled ? "未保存" : Path.GetFileName(_sequencePath);

    public string FilePath => HasSequence ? _sequencePath : string.Empty;

    public string Subtitle => HasSequence
        ? $"流程图编辑：拖入节点、连线控制执行顺序；当前文件 {FileName}，与其他轴独立并行。"
        : "尚未打开测试序列，可新建或打开已有测试序列文件。";

    public ObservableCollection<SequenceNodeViewModel> Nodes { get; } = new();

    public ObservableCollection<SequenceConnectionViewModel> Connections { get; } = new();

    public ObservableCollection<SequenceNodeViewModel> SelectedNodes { get; } = new();

    public PendingConnectionViewModel PendingConnection { get; }

    public SequenceNodeViewModel? SelectedNode
    {
        get => _selectedNode;
        private set
        {
            if (SetProperty(ref _selectedNode, value))
            {
                OnPropertyChanged(nameof(HasSelectedNode));
                OnPropertyChanged(nameof(NoSelectedNode));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool HasSelectedNode => SelectedNode is not null;

    public bool NoSelectedNode => SelectedNode is null;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
            {
                OnPropertyChanged(nameof(CanEdit));
                OnPropertyChanged(nameof(CanManageSequence));
                OnPropertyChanged(nameof(RunCountText));
                OnPropertyChanged(nameof(CurrentStepText));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    /// <summary>卡片停止按钮后显示：已运行次数 / 本轮总次数（循环时标明循环），空闲时显示“运行 0 次”。</summary>
    public string RunCountText
    {
        get
        {
            if (IsRunning)
            {
                int current = Math.Max(_lastRound, 1);
                return _totalRounds > 0 ? $"运行 {current}/{_totalRounds} 次" : $"运行 {current} 次（循环）";
            }

            return _lastRound > 0 ? $"运行 {_lastRound} 次" : "运行 0 次";
        }
    }

    /// <summary>卡片停止按钮后显示：当前正在执行第几步（共 N 步）；未运行时显示“当前步骤 -”。</summary>
    public string CurrentStepText => IsRunning && _currentStepIndex > 0 ? $"当前第 {_currentStepIndex}/{Nodes.Count} 步" : "当前步骤 -";

    private void NotifyRunProgress()
    {
        OnPropertyChanged(nameof(RunCountText));
        OnPropertyChanged(nameof(CurrentStepText));
    }

    /// <summary>编辑/保存/校验等操作需要已打开或新建测试序列，且当前未在运行。</summary>
    public bool CanEdit => HasSequence && !IsRunning;

    /// <summary>新建/打开操作可用（非运行中）。</summary>
    public bool CanManageSequence => !IsRunning;

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    /// <summary>编辑器提示：校验结果、保存结果、操作失败原因等。</summary>
    public string EditorMessage
    {
        get => _editorMessage;
        private set => SetProperty(ref _editorMessage, value);
    }

    /// <summary>序列轮数：1 = 只跑一遍，0 = 无限循环（点取消停止），N = 跑 N 轮。</summary>
    public string RepeatCountText
    {
        get => _repeatCountText;
        set => SetProperty(ref _repeatCountText, value);
    }

    public ICommand RunCommand { get; }

    public ICommand CancelCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand ValidateCommand { get; }

    public ICommand DeleteNodeCommand { get; }

    public ICommand StartConnectionCommand { get; }

    public ICommand CreateConnectionCommand { get; }

    public ICommand DisconnectConnectorCommand { get; }

    public ICommand RemoveConnectionCommand { get; }

    public ICommand RemoveIncomingCommand { get; }

    public ICommand RemoveOutgoingCommand { get; }

    /// <summary>连接断开时取消本轴正在运行的序列（重连成功后不自动重启，需手动再次点击运行）。</summary>
    public void CancelForDisconnect()
    {
        if (!IsRunning || _cts is null || _cts.IsCancellationRequested)
        {
            return;
        }

        _cancelReason = "连接已断开";
        _cts.Cancel();
        _log($"[轴 {Axis}] 连接已断开，正在取消运行中的测试序列。", AppLogLevel.Warn);
    }

    /// <summary>窗口关闭时取消本轴正在运行的序列。</summary>
    public void CancelForShutdown() => _cts?.Cancel();

    /// <summary>从步骤库添加节点到画布指定坐标（拖放落点）。</summary>
    public void AddNode(string kind, double x, double y)
    {
        if (!HasSequence)
        {
            EditorMessage = "请先新建或打开测试序列";
            return;
        }

        if (IsRunning)
        {
            EditorMessage = "序列运行中，停止后才能编辑流程";
            return;
        }

        var step = SequenceStepCatalog.Create(kind, TestSequenceGraph.NextId(Nodes.Select(n => n.Step)));
        step.X = Math.Round(x, 1);
        step.Y = Math.Round(y, 1);
        var node = new SequenceNodeViewModel(step, VariableOptions);
        Nodes.Add(node);
        SelectedNodes.Clear();
        SelectedNodes.Add(node);
        EditorMessage = node.IsBranchNode
            ? $"已添加「{node.KindTitle}」：1 个输入、2 个输出（{TestSequenceGraph.PositivePortName(node.Step)} / {TestSequenceGraph.NegativePortName(node.Step)}），从对应端口拖线到下一步"
            : $"已添加「{node.KindTitle}」，从输出端口拖到下一步的输入端口完成连线";
        _log($"[轴 {Axis}] 添加节点：{node.KindTitle}（{node.Id}）", AppLogLevel.Debug);
        RefreshGraphState();
    }

    /// <summary>创建空白测试序列并立即写入序列库文件（Repeat 默认 1，可在编辑或运行前修改）。</summary>
    public bool InitializeNewSequence(string title, string path)
    {
        if (IsRunning || string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string name = string.IsNullOrWhiteSpace(title) ? $"轴 {Axis} 测试序列" : title.Trim();
        try
        {
            string fullPath = Path.GetFullPath(path);
            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var sequence = new TestSequence { Name = name, Repeat = 1 };
            sequence.Save(fullPath);
            _sequence = sequence;
            _sequencePath = fullPath;
            _displayName = name;
            _runningSequenceName = string.Empty;
            _lastRound = 0;
            _totalRounds = 0;
            _currentStepIndex = 0;
            Status = "未运行";
            _hasSequence = true;
            NotifySequenceStateChanged();
            NotifyRunProgress();
            RebuildGraph();
            EditorMessage = "空白测试序列已创建：右键序列卡片选择“编辑”添加步骤并保存";
            _log($"[轴 {Axis}] 已创建测试序列「{name}」：{_sequencePath}", AppLogLevel.Info);
            CommandManager.InvalidateRequerySuggested();
            return true;
        }
        catch (Exception ex)
        {
            EditorMessage = "创建失败：" + ex.Message;
            _log($"[轴 {Axis}] 创建测试序列失败：{ex.Message}", AppLogLevel.Error);
            return false;
        }
    }

    /// <summary>从序列库或用户选择的文件加载测试序列；解析失败时保留当前状态并提示错误。</summary>
    public bool OpenSequence(string path, bool fromLibrary = false)
    {
        if (IsRunning || string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            TestSequence loaded = TestSequence.Load(path);
            TestSequenceGraph.Normalize(loaded);
            if (string.IsNullOrWhiteSpace(loaded.Name))
            {
                loaded.Name = Title;
            }
            else
            {
                _displayName = loaded.Name.Trim();
            }

            _sequence = loaded;
            _sequencePath = Path.GetFullPath(path);
            _runningSequenceName = string.Empty;
            _lastRound = 0;
            _totalRounds = 0;
            _currentStepIndex = 0;
            Status = "未运行";
            _hasSequence = true;
            NotifySequenceStateChanged();
            NotifyRunProgress();
            RebuildGraph();
            EditorMessage = $"已载入 {FileName}：{Nodes.Count} 个节点，{Connections.Count} 条连线";
            _log(fromLibrary
                    ? $"[轴 {Axis}] 已载入测试序列「{Title}」：{_sequencePath}（{Nodes.Count} 个节点，{Connections.Count} 条连线）。"
                    : $"[轴 {Axis}] 已打开测试序列「{Title}」：{_sequencePath}（{Nodes.Count} 个节点，{Connections.Count} 条连线）。",
                fromLibrary ? AppLogLevel.Debug : AppLogLevel.Info);
            CommandManager.InvalidateRequerySuggested();
            return true;
        }
        catch (Exception ex)
        {
            EditorMessage = "打开失败：" + ex.Message;
            _log($"[轴 {Axis}] 打开测试序列失败：{ex.Message}", AppLogLevel.Error);
            return false;
        }
    }

    /// <summary>保存当前测试序列到指定路径；不传路径时保存到已打开的文件（新建未保存时需先选择路径）。</summary>
    public bool SaveSequence(string? path = null)
    {
        if (!CanEdit)
        {
            return false;
        }

        string target = string.IsNullOrWhiteSpace(path) ? _sequencePath : path!;
        if (string.IsNullOrWhiteSpace(target))
        {
            EditorMessage = "请选择保存位置";
            return false;
        }

        try
        {
            string fullPath = Path.GetFullPath(target);
            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var sequence = BuildCurrentSequence();
            sequence.Name = Title;

            bool valid = TestSequenceGraph.TryValidate(sequence, out string error);
            sequence.Save(fullPath);
            _sequence = sequence;
            _sequencePath = fullPath;
            NotifySequenceStateChanged();
            EditorMessage = valid
                ? $"已保存到 {FileName}：共 {Nodes.Count} 个节点、{Connections.Count} 条连线"
                : $"已保存草稿到 {FileName}（流程尚未通过校验：{error}）";
            _log($"[轴 {Axis}] 测试序列已保存：{_sequencePath}（{Nodes.Count} 个节点，{Connections.Count} 条连线）。", AppLogLevel.Info);
            CommandManager.InvalidateRequerySuggested();
            return true;
        }
        catch (Exception ex)
        {
            EditorMessage = "保存失败：" + ex.Message;
            _log($"[轴 {Axis}] 保存测试序列失败：{ex.Message}", AppLogLevel.Error);
            return false;
        }
    }

    /// <summary>右键卡片“重命名”：更新显示标题并写回当前序列 JSON 文件。</summary>
    public bool RenameSequence(string newTitle)
    {
        if (!CanEdit)
        {
            return false;
        }

        string name = newTitle.Trim();
        if (name.Length == 0)
        {
            EditorMessage = "序列名称不能为空";
            return false;
        }

        string oldName = Title;
        _displayName = name;
        OnPropertyChanged(nameof(Title));
        if (!SaveSequence())
        {
            _displayName = oldName;
            OnPropertyChanged(nameof(Title));
            return false;
        }

        return true;
    }

    private void NotifySequenceStateChanged()
    {
        OnPropertyChanged(nameof(HasSequence));
        OnPropertyChanged(nameof(HasNoSequence));
        OnPropertyChanged(nameof(IsUntitled));
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanManageSequence));
        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(FilePath));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Subtitle));
        CommandManager.InvalidateRequerySuggested();
    }

    private void RebuildGraph()
    {
        PendingConnection.IsVisible = false;
        PendingConnection.Source = null;
        PendingConnection.Target = null;
        SelectedNodes.Clear();
        Nodes.Clear();
        Connections.Clear();

        foreach (var step in _sequence.Steps)
        {
            Nodes.Add(new SequenceNodeViewModel(step, VariableOptions));
        }

        var byId = Nodes.ToDictionary(n => n.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var connection in _sequence.Connections)
        {
            if (!byId.TryGetValue(connection.From, out var from) || !byId.TryGetValue(connection.To, out var to))
            {
                continue;
            }

            var output = from.GetOutput(connection.FromPort);
            if (output is null || output.IsConnected || to.Input.IsConnected || ReferenceEquals(from, to))
            {
                continue;
            }

            Connections.Add(new SequenceConnectionViewModel(output, to.Input));
        }

        RefreshGraphState();
        if (Nodes.Count > 0)
        {
            SelectedNodes.Add(Nodes[0]);
        }
    }

    private void OnSelectedNodesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        SelectedNode = SelectedNodes.LastOrDefault();
        foreach (var node in Nodes)
        {
            node.IsSelected = SelectedNodes.Contains(node);
        }

        CommandManager.InvalidateRequerySuggested();
    }

    private void RefreshGraphState()
    {
        foreach (var node in Nodes)
        {
            foreach (var outputConnector in node.OutputList)
            {
                outputConnector.IsConnected = Connections.Any(c => ReferenceEquals(c.Source, outputConnector));
            }

            node.HasIncoming = Connections.Any(c => ReferenceEquals(c.Target, node.Input));
            node.HasOutgoing = Connections.Any(c => ReferenceEquals(c.Source.Owner, node));
            node.Input.IsConnected = node.HasIncoming;
            if (!Connections.Any(c => ReferenceEquals(c.Source.Owner, node) || ReferenceEquals(c.Target.Owner, node)))
            {
                node.IsActive = false;
            }
        }

        CommandManager.InvalidateRequerySuggested();
    }

    private void CompletePendingConnection()
    {
        var source = PendingConnection.Source;
        var target = PendingConnection.Target;
        PendingConnection.IsVisible = false;
        PendingConnection.Source = null;
        PendingConnection.Target = null;

        if (!CanEdit || source is null)
        {
            return;
        }

        if (target is null)
        {
            EditorMessage = "请从出端口连接到目标输入端口";
            return;
        }

        if (source.IsInput == target.IsInput)
        {
            EditorMessage = "连线无效：必须从「出」端口连接到下一步的「入」端口";
            return;
        }

        var output = source.IsInput ? target : source;
        var input = target.IsInput ? target : source;
        if (ReferenceEquals(output.Owner, input.Owner))
        {
            EditorMessage = "连线无效：节点不能连接自身";
            return;
        }

        if (output.IsConnected)
        {
            EditorMessage = $"连线无效：「{output.Owner.KindTitle}」的「{output.Label}」端口已有下一步，请先删除原连线";
            return;
        }

        if (input.IsConnected)
        {
            EditorMessage = $"连线无效：「{input.Owner.KindTitle}」已有上一步，请先删除原连线";
            return;
        }

        Connections.Add(new SequenceConnectionViewModel(output, input));
        RefreshGraphState();
        string portText = output.IsDecisionOutput ? $"（{output.Label}）" : string.Empty;
        EditorMessage = $"已连接：「{output.Owner.KindTitle}」{portText} → 「{input.Owner.KindTitle}」";
        _log($"[轴 {Axis}] 连线：{output.Owner.Id}[{output.PortKey}] → {input.Owner.Id}", AppLogLevel.Debug);
    }

    private void OnDisconnectConnector(object? parameter)
    {
        if (parameter is not SequenceConnectorViewModel connector)
        {
            return;
        }

        var affected = Connections.Where(c => ReferenceEquals(c.Source, connector) || ReferenceEquals(c.Target, connector)).ToList();
        foreach (var connection in affected)
        {
            Connections.Remove(connection);
        }

        if (affected.Count > 0)
        {
            RefreshGraphState();
            EditorMessage = "已断开连线";
        }
    }

    private void OnRemoveConnection(object? parameter)
    {
        if (parameter is SequenceConnectionViewModel connection && Connections.Remove(connection))
        {
            RefreshGraphState();
            EditorMessage = "已删除连线";
        }
    }

    private void OnRemoveIncoming(object? parameter)
    {
        if (parameter is not SequenceNodeViewModel node)
        {
            return;
        }

        var affected = Connections.Where(c => ReferenceEquals(c.Target, node.Input)).ToList();
        foreach (var connection in affected)
        {
            Connections.Remove(connection);
        }

        if (affected.Count > 0)
        {
            RefreshGraphState();
            EditorMessage = $"已删除「{node.KindTitle}」的上一步连线";
        }
    }

    private void OnRemoveOutgoing(object? parameter)
    {
        if (parameter is not SequenceNodeViewModel node)
        {
            return;
        }

        var affected = Connections.Where(c => ReferenceEquals(c.Source.Owner, node)).ToList();
        foreach (var connection in affected)
        {
            Connections.Remove(connection);
        }

        if (affected.Count > 0)
        {
            RefreshGraphState();
            EditorMessage = node.IsBranchNode ? $"已删除「{node.KindTitle}」两条分支连线" : $"已删除「{node.KindTitle}」的下一步连线";
        }
    }

    private void DeleteNode(SequenceNodeViewModel? target)
    {
        if (!CanEdit)
        {
            return;
        }

        var node = target ?? SelectedNode;
        if (node is null)
        {
            return;
        }

        var affected = Connections.Where(c => ReferenceEquals(c.Source.Owner, node) || ReferenceEquals(c.Target.Owner, node)).ToList();
        foreach (var connection in affected)
        {
            Connections.Remove(connection);
        }

        Nodes.Remove(node);
        SelectedNodes.Remove(node);
        RefreshGraphState();
        SelectedNode = SelectedNodes.LastOrDefault();
        EditorMessage = $"已删除节点「{node.KindTitle}」";
        _log($"[轴 {Axis}] 删除节点：{node.KindTitle}（{node.Id}）", AppLogLevel.Debug);
    }

    private void Validate()
    {
        if (!HasSequence)
        {
            EditorMessage = "请先新建或打开测试序列";
            return;
        }

        var sequence = BuildCurrentSequence();
        if (TestSequenceGraph.TryValidate(sequence, out string error))
        {
            int branches = Nodes.Count(n => n.IsBranchNode);
            EditorMessage = branches > 0
                ? $"校验通过：共 {Nodes.Count} 个节点、{Connections.Count} 条连线；{branches} 个多结果节点按结果走分支（判定：通过 / 不通过；等待条件：满足 / 超时）"
                : $"校验通过：共 {Nodes.Count} 个节点、{Connections.Count} 条连线";
            _log($"[轴 {Axis}] 流程校验通过：{Nodes.Count} 个节点，{Connections.Count} 条连线，{branches} 个多结果分支节点。", AppLogLevel.Debug);
        }
        else
        {
            EditorMessage = "校验未通过：" + error;
            _log($"[轴 {Axis}] 流程校验未通过：{error}", AppLogLevel.Warn);
        }
    }

    private TestSequence BuildCurrentSequence()
    {
        foreach (var node in Nodes)
        {
            node.SyncToStep();
        }

        return new TestSequence
        {
            Name = string.IsNullOrWhiteSpace(_sequence.Name) ? Title : _sequence.Name,
            Description = _sequence.Description,
            Repeat = _sequence.Repeat,
            RepeatDelayMs = _sequence.RepeatDelayMs,
            FlowGraph = true,
            LayoutVersion = TestSequenceGraph.CurrentLayoutVersion,
            Steps = Nodes.Select(n => n.Step).ToList(),
            Connections = Connections
                .Select(c => new TestSequenceConnection
                {
                    From = c.Source.Owner.Id,
                    FromPort = c.Source.PortKey,
                    To = c.Target.Owner.Id
                })
                .ToList()
        };
    }

    private void Cancel() => _cts?.Cancel();

    private async Task RunAsync()
    {
        if (!HasSequence)
        {
            EditorMessage = "请先新建或打开测试序列";
            return;
        }

        TestSequence sequence = BuildCurrentSequence();
        if (!TestSequenceGraph.TryValidate(sequence, out string error))
        {
            Status = "校验失败：" + error;
            EditorMessage = "校验未通过：" + error;
            _log($"[轴 {Axis}] 无法运行测试序列：{error}", AppLogLevel.Warn);
            return;
        }

        // 界面上的"轮数"优先于脚本里的 repeat：1=单次，0=无限循环，N=N 轮
        if (int.TryParse(RepeatCountText, out int repeat))
        {
            sequence.Repeat = repeat;
        }

        _cancelReason = null;
        _cts = new CancellationTokenSource();
        IsRunning = true;
        _onStarted();
        _runningSequenceName = sequence.Name;
        _lastRound = 0;
        _totalRounds = sequence.Repeat > 0 ? sequence.Repeat : 0;
        _currentStepIndex = 0;
        NotifyRunProgress();
        EditorMessage = $"按流程执行 {sequence.Name}：{Nodes.Count} 个节点、{Connections.Count} 条连线";
        Status = sequence.Repeat <= 0
            ? $"运行中：{sequence.Name}（循环，点停止结束）"
            : $"运行中：{sequence.Name}（{sequence.Repeat} 轮）";
        var token = _cts.Token;

        try
        {
            TestResult result = await Task.Run(() => _runner.RunAsync(sequence, token), token);
            _lastRound = result.Rounds;
            Status = result.Success
                ? $"通过：{result.SequenceName}（{result.Rounds} 轮，{result.Elapsed.TotalSeconds:F2} s）"
                : $"第 {result.Rounds} 轮第 {result.FailedStep} 步失败：{result.Error}";
            _log($"[轴 {Axis}] 序列结果 → {Status}", AppLogLevel.Info);
        }
        catch (OperationCanceledException)
        {
            if (_cancelReason is not null)
            {
                Status = $"{_cancelReason}，已取消序列（完成 {_lastRound} 轮）";
                _log($"[轴 {Axis}] {_cancelReason}，测试序列已取消，完成 {_lastRound} 轮。", AppLogLevel.Warn);
            }
            else
            {
                Status = $"已取消（完成 {_lastRound} 轮）";
                _log($"[轴 {Axis}] 测试序列已取消，完成 {_lastRound} 轮。", AppLogLevel.Info);
            }
        }
        catch (Exception ex)
        {
            Status = "异常：" + ex.Message;
            _log($"[轴 {Axis}] 测试序列异常：{ex.Message}", AppLogLevel.Error);
        }
        finally
        {
            foreach (var node in Nodes)
            {
                node.IsActive = false;
            }

            _runningSequenceName = string.Empty;
            _currentStepIndex = 0;
            IsRunning = false;
            NotifyRunProgress();
            _cancelReason = null;
            _cts?.Dispose();
            _cts = null;
            _onStopped();
        }
    }
}