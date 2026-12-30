namespace Fins.Core.Sequencing;

/// <summary>
/// 测试序列流程图辅助：为旧版线性脚本补齐节点 ID / 坐标 / 连线，并校验流程图。
/// 流程是有向无环图：普通步骤只有一个「出」端口；有多种结果的节点有两个输出端口：
/// 判定（assert）为 pass（通过）/ fail（不通过），等待条件（waitUntil）为 pass（满足）/ fail（超时）。
/// 不连接 fail 时，判定不通过或等待超时会直接终止本轮并失败。
/// 每个端口最多连接一条线，每个节点最多一个输入；允许分支各自结束。
/// </summary>
public static class TestSequenceGraph
{
    public const double DefaultLeft = 120;
    public const double DefaultTop = 32;
    public const double ColumnGap = 410;
    public const double RowGap = 88;
    public const int Columns = 3;
    /// <summary>每列自上而下排列的节点数；满一列后换到下一列顶部（列优先），便于竖向连线。</summary>
    public const int RowsPerColumn = 7;
    public const double NodeCardWidth = 190;
    public const double NodeCardHeight = 54;
    /// <summary>当前流程图布局版本：竖向列优先布局。</summary>
    public const int CurrentLayoutVersion = 2;

    public const string PortOut = "out";
    public const string PortPass = "pass";
    public const string PortFail = "fail";

    public static bool IsDecision(TestSequenceStep? step) =>
        step is not null && string.Equals(step.Kind, "assert", StringComparison.OrdinalIgnoreCase);

    public static bool IsWaitUntil(TestSequenceStep? step) =>
        step is not null && string.Equals(step.Kind, "waitUntil", StringComparison.OrdinalIgnoreCase);

    /// <summary>是否为有多种结果、拥有「正向 / 负向」两个输出端口的节点（判定 assert / 等待条件 waitUntil）。</summary>
    public static bool IsBranchNode(TestSequenceStep? step) => IsDecision(step) || IsWaitUntil(step);

    /// <summary>某个分支节点正向输出端口的显示名称：判定为「通过」，等待条件为「满足」。</summary>
    public static string PositivePortName(TestSequenceStep? step) => IsWaitUntil(step) ? "满足" : "通过";

    /// <summary>某个分支节点负向输出端口的显示名称：判定为「不通过」，等待条件为「超时」。</summary>
    public static string NegativePortName(TestSequenceStep? step) => IsWaitUntil(step) ? "超时" : "不通过";

    /// <summary>某类节点默认的主输出端口：分支节点默认走正向分支（通过 / 满足）。旧版连线迁移时也按此规则。</summary>
    public static string DefaultPort(TestSequenceStep? step) => IsBranchNode(step) ? PortPass : PortOut;

    /// <summary>
    /// 把端口名统一成小写；空值回退到默认端口。旧版流程图中分支节点残留的 out 端口也归一到正向端口 pass。
    /// 未知端口由校验报错。
    /// </summary>
    public static string NormalizePort(string? port, TestSequenceStep? source)
    {
        string key = (port ?? string.Empty).Trim().ToLowerInvariant();
        if (IsBranchNode(source) && (string.IsNullOrEmpty(key) || key == PortOut))
        {
            return PortPass;
        }

        return string.IsNullOrEmpty(key) ? DefaultPort(source) : key;
    }

    /// <summary>
    /// 规范化图形数据：补齐/修正节点 ID、旧脚本默认连线与节点坐标。
    /// 旧版线性脚本（flowGraph=false）按现有顺序自动串成链，分支节点默认接正向（通过 / 满足）分支。
    /// </summary>
    public static void Normalize(TestSequence sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        sequence.Steps ??= new List<TestSequenceStep>();
        sequence.Connections ??= new List<TestSequenceConnection>();
        bool legacyLinear = !sequence.FlowGraph;

        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int seed = 1;
        foreach (var step in sequence.Steps)
        {
            if (string.Equals(step.Kind, "write", StringComparison.OrdinalIgnoreCase))
            {
                NormalizeWrites(step);
            }

            if (string.IsNullOrWhiteSpace(step.Id) || !usedIds.Add(step.Id))
            {
                string id;
                do
                {
                    id = $"n{seed++}";
                }
                while (!usedIds.Add(id));

                step.Id = id;
            }
        }

        if (legacyLinear && sequence.Connections.Count == 0 && sequence.Steps.Count > 1)
        {
            for (int i = 0; i < sequence.Steps.Count - 1; i++)
            {
                sequence.Connections.Add(new TestSequenceConnection
                {
                    From = sequence.Steps[i].Id,
                    FromPort = DefaultPort(sequence.Steps[i]),
                    To = sequence.Steps[i + 1].Id
                });
            }
        }

        var byId = sequence.Steps
            .Where(s => !string.IsNullOrWhiteSpace(s.Id))
            .GroupBy(s => s.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var connection in sequence.Connections)
        {
            byId.TryGetValue(connection.From ?? string.Empty, out var source);
            connection.FromPort = NormalizePort(connection.FromPort, source);
        }

        // 旧版脚本（无坐标）及旧版横向布局（LayoutVersion < 2）按 3 列 × 7 行「列优先」竖向网格重新排布：
        // 每列从上到下紧凑顺序执行，满一列后换到下一列顶部，连线以底部输出 → 顶部输入的竖向走线为主。
        bool needsVerticalLayout = legacyLinear || sequence.LayoutVersion < CurrentLayoutVersion;
        if (needsVerticalLayout)
        {
            for (int i = 0; i < sequence.Steps.Count; i++)
            {
                ApplyAutoPosition(sequence.Steps[i], i);
            }
        }

        sequence.FlowGraph = true;
        sequence.LayoutVersion = CurrentLayoutVersion;
    }

    /// <summary>为新加入画布的节点计算一个不与已有节点重叠的默认坐标（列优先：优先放在当前列下方，满列再换列）。</summary>
    public static (double X, double Y) NextFreePosition(IReadOnlyList<TestSequenceStep> existing)
    {
        int index = existing.Count;
        for (int attempt = 0; attempt < 200; attempt++)
        {
            int slot = index + attempt;
            int column = slot / RowsPerColumn;
            int row = slot % RowsPerColumn;
            double x = DefaultLeft + column * ColumnGap;
            double y = DefaultTop + row * RowGap;
            bool overlap = existing.Any(s =>
                Math.Abs(s.X - x) < NodeCardWidth - 4 && Math.Abs(s.Y - y) < NodeCardHeight - 2);
            if (!overlap)
            {
                return (x, y);
            }
        }

        int fallbackColumn = index / RowsPerColumn;
        int fallbackRow = index % RowsPerColumn;
        return (DefaultLeft + fallbackColumn * ColumnGap, DefaultTop + fallbackRow * RowGap);
    }

    /// <summary>生成新的唯一节点 ID。</summary>
    public static string NextId(IEnumerable<TestSequenceStep> steps)
    {
        var used = new HashSet<string>(steps.Select(s => s.Id), StringComparer.OrdinalIgnoreCase);
        int n = used.Count + 1;
        while (used.Contains($"n{n}"))
        {
            n++;
        }

        return $"n{n}";
    }

    /// <summary>
    /// 校验流程图是否合法。成功返回 true；失败返回 false 并给出可直接显示的中文原因。
    /// </summary>
    public static bool TryValidate(TestSequence sequence, out string error)
    {
        error = string.Empty;
        if (sequence.Steps is null || sequence.Steps.Count == 0)
        {
            error = "序列为空，请先从左侧步骤库添加步骤节点";
            return false;
        }

        var byId = new Dictionary<string, TestSequenceStep>(StringComparer.OrdinalIgnoreCase);
        foreach (var step in sequence.Steps)
        {
            if (string.IsNullOrWhiteSpace(step.Id))
            {
                error = "存在缺少 ID 的节点，请重新加载序列文件";
                return false;
            }

            if (!byId.TryAdd(step.Id, step))
            {
                error = $"节点 ID 重复：{step.Id}";
                return false;
            }
        }

        // 旧脚本无连线：单节点或线性旧格式（尚未转为流程图）允许按列表顺序执行
        if (sequence.Connections is null || sequence.Connections.Count == 0)
        {
            if (sequence.Steps.Count == 1 || !sequence.FlowGraph)
            {
                return true;
            }

            error = "节点尚未连接，请使用「出 → 入」端口连线；判定节点有「通过 / 不通过」两个输出，等待条件节点有「满足 / 超时」两个输出";
            return false;
        }

        var outgoing = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var incoming = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var seenEdges = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var connection in sequence.Connections)
        {
            string from = connection.From ?? string.Empty;
            string to = connection.To ?? string.Empty;
            if (!byId.TryGetValue(from, out var fromStep) || !byId.TryGetValue(to, out var toStep))
            {
                error = $"存在指向已删除节点的连线（{from} → {to}）";
                return false;
            }

            if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            {
                error = "不允许节点连接到自身";
                return false;
            }

            string port = NormalizePort(connection.FromPort, fromStep);
            bool validPort = IsBranchNode(fromStep)
                ? port is PortPass or PortFail
                : port == PortOut;
            if (!validPort)
            {
                error = $"「{Describe(fromStep)}」没有「{port}」输出端口";
                return false;
            }

            string edgeKey = from + "|" + port + "→" + to;
            if (!seenEdges.Add(edgeKey))
            {
                continue;
            }

            string outKey = from + "|" + port;
            if (outgoing.TryGetValue(outKey, out string? existingNext))
            {
                string portName = PortDisplayName(fromStep, port);
                error = $"「{Describe(fromStep)}」的「{portName}」端口只能连接一个下一步，当前同时连接到「{Describe(byId[existingNext])}」和「{Describe(toStep)}」";
                return false;
            }

            if (incoming.TryGetValue(to, out string? existingPrevious))
            {
                error = $"一个步骤只能有一个前驱：「{Describe(toStep)}」同时被「{Describe(byId[existingPrevious])}」和「{Describe(fromStep)}」连接";
                return false;
            }

            outgoing[outKey] = to;
            incoming[to] = from;
        }

        var starts = sequence.Steps.Where(s => !incoming.ContainsKey(s.Id)).ToList();
        if (starts.Count == 0)
        {
            error = "流程存在环路，找不到起始节点";
            return false;
        }

        if (starts.Count > 1)
        {
            error = $"存在多个起点或未连接节点（{string.Join("、", starts.Take(3).Select(Describe))}），请保证只有一个起点且所有节点可达";
            return false;
        }

        // 从唯一起点沿所有输出端口遍历（分支节点的两个分支都要遍历）
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var stack = new Stack<TestSequenceStep>();
        stack.Push(starts[0]);
        while (stack.Count > 0)
        {
            var step = stack.Pop();
            if (!visited.Add(step.Id))
            {
                continue;
            }

            foreach (string port in OutputPorts(step))
            {
                if (outgoing.TryGetValue(step.Id + "|" + port, out string? nextId) && byId.TryGetValue(nextId, out var nextStep))
                {
                    stack.Push(nextStep);
                }
            }
        }

        if (visited.Count != sequence.Steps.Count)
        {
            var unvisited = sequence.Steps.Where(s => !visited.Contains(s.Id)).Take(3).Select(Describe);
            error = $"存在未连接到主流程的节点：{string.Join("、", unvisited)}";
            return false;
        }

        return true;
    }

    /// <summary>兼容旧调用：校验通过时返回节点列表（按 Steps 顺序）；流程图执行顺序由运行器沿连线动态决定。</summary>
    public static bool TryResolveOrder(TestSequence sequence, out List<TestSequenceStep> ordered, out string error)
    {
        ordered = new List<TestSequenceStep>();
        if (!TryValidate(sequence, out error))
        {
            return false;
        }

        ordered.AddRange(sequence.Steps);
        return true;
    }

    /// <summary>节点的输出端口列表（普通节点只有一个 out；判定 / 等待条件节点有 pass 和 fail 两个输出）。</summary>
    public static IReadOnlyList<string> OutputPorts(TestSequenceStep step) =>
        IsBranchNode(step) ? new[] { PortPass, PortFail } : new[] { PortOut };

    public static string PortDisplayName(TestSequenceStep? step, string? port)
    {
        string key = NormalizePort(port, step);
        if (IsBranchNode(step))
        {
            return key == PortFail ? NegativePortName(step) : key == PortPass ? PositivePortName(step) : key;
        }

        return "出";
    }

    /// <summary>规范化写变量步骤的写入项：旧版单变量 Tag/Value 自动迁移为一项，并同步首项到 Tag/Value。</summary>
    private static void NormalizeWrites(TestSequenceStep step)
    {
        step.Writes = (step.Writes ?? new List<TestSequenceWriteItem>())
            .Where(w => w is not null)
            .ToList();

        if (step.Writes.Count == 0)
        {
            // 旧版单变量写步骤：没有 Writes 字段，由 Tag / Value 生成一项；二者都为空时也保留一行空项供界面选择变量
            step.Writes.Add(new TestSequenceWriteItem
            {
                Tag = step.Tag ?? string.Empty,
                Value = step.Value ?? "0"
            });
        }

        foreach (var write in step.Writes)
        {
            write.Tag ??= string.Empty;
            write.Value ??= string.Empty;
        }

        step.Tag = step.Writes[0].Tag;
        step.Value = step.Writes[0].Value;
    }

    private static string Describe(TestSequenceStep step) => string.IsNullOrWhiteSpace(step.Tag)
        ? $"[{KindTitle(step.Kind)}]"
        : $"[{KindTitle(step.Kind)} {step.Tag}]";

    public static string KindTitle(string? kind) => (kind ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "write" => "写变量",
        "pulse" => "按钮脉冲",
        "delay" => "延时",
        "waituntil" => "等待条件",
        "assert" => "判定",
        "log" => "日志",
        _ => string.IsNullOrWhiteSpace(kind) ? "步骤" : kind!
    };

    private static void ApplyAutoPosition(TestSequenceStep step, int index)
    {
        step.X = DefaultLeft + (index / RowsPerColumn) * ColumnGap;
        step.Y = DefaultTop + (index % RowsPerColumn) * RowGap;
    }
}