namespace SinsegyeRteManager.Services;

/// <summary>
/// 拼装 amidelnx_64（AMI DMI Edit for Linux）写入命令的纯函数集合，便于单独验证。
/// </summary>
public static class DmiScriptBuilder
{
    private const string SafeChars = "._:/~+-=@";

    /// <summary>
    /// 解析工具路径，返回 "cd 目录 &amp;&amp; chmod +x 可执行文件" 前缀。
    /// ~ 会按登录用户展开（sudo 下 ~ 会变成 /root，必须自己转换）。
    /// </summary>
    public static bool TryResolveTool(string toolPath, string userName, out string prefix, out string exe, out string? error)
    {
        prefix = string.Empty;
        exe = string.Empty;

        var path = toolPath.Trim();
        if (path.Length == 0)
        {
            error = "请先填写 amidelnx_64 工具路径。";
            return false;
        }

        if (path.StartsWith('~'))
        {
            path = "/home/" + userName + path[1..];
        }

        var slash = path.LastIndexOf('/');
        var directory = slash > 0 ? path[..slash] : ".";
        var fileName = slash >= 0 ? path[(slash + 1)..] : path;

        if (fileName.Length == 0)
        {
            error = "工具路径无效：" + toolPath;
            return false;
        }

        exe = "./" + fileName;
        prefix = $"cd {Quote(directory)} && chmod +x {Quote(exe)}";
        error = null;
        return true;
    }

    /// <summary>
    /// 写系统序列号：amidelnx_64 /SS "xxxx"（dmidecode -t 1 可读回）。
    /// 输入什么就原样写什么，不自动补 "SN:" 前缀。
    /// </summary>
    public static string BuildWriteSerialNumberScript(string prefix, string exe, string serialNumber) =>
        $"{prefix} && {exe} /SS {Quote(serialNumber.Trim())}";

    /// <summary>写产品型号：/BP 基板型号（dmidecode -t 2）+ /SP 系统型号（dmidecode -t 1）。</summary>
    public static string BuildWriteProductModelScript(string prefix, string exe, string productModel) =>
        $"{prefix} && {exe} /BP {Quote(productModel.Trim())} && {exe} /SP {Quote(productModel.Trim())}";

    /// <summary>按需加引号：安全字符直接裸写（日志可读），否则用单引号包裹并转义。</summary>
    public static string Quote(string value)
    {
        var safe = value.Length > 0 && value.All(c => char.IsLetterOrDigit(c) || SafeChars.Contains(c));
        return safe ? value : "'" + value.Replace("'", "'\\''") + "'";
    }

    /// <summary>创建远程目录（幂等）。</summary>
    public static string BuildMakeDirectoryScript(string remoteDir) =>
        $"mkdir -p {Quote(remoteDir)}";

    /// <summary>给上传好的 amidelnx_64 加上执行权限并列出权限确认。</summary>
    public static string BuildChmodScript(string remoteFilePath) =>
        $"chmod +x {Quote(remoteFilePath)} && ls -l {Quote(remoteFilePath)}";

    /// <summary>安装控制器上的 deb 包：sudo dpkg -i 包名（登录会话默认就在 /home/&lt;用户&gt; 目录，不带目录名）。</summary>
    public static string BuildInstallDebScript(string packageFileName) =>
        $"sudo dpkg -i {Quote(packageFileName)}";

    /// <summary>
    /// 修改 GRUB 默认内核命令行（/etc/default/grub 的 GRUB_CMDLINE_LINUX_DEFAULT）：
    /// 1) 先把原文件备份为 /etc/default/grub.bak.时间戳；
    /// 2) 删掉旧的 isolcpus / nohz_full / rcu_nocbs / irqaffinity 四个参数；
    /// 3) 把新参数追加到 GRUB_CMDLINE_LINUX_DEFAULT 的引号内；
    /// 4) 回显修改后的配置行，并执行 update-grub。需以 root 执行（调用方走 sudo 通道）。
    /// </summary>
    public static string BuildCpuProfileScript(string cpuParams)
    {
        var parameters = cpuParams.Trim();

        var stripOld = "sed -i -E 's/ ?(isolcpus|nohz_full|rcu_nocbs|irqaffinity)=[^\" ]*//g' /etc/default/grub";
        var appendNew = $"sed -i -E 's/^(GRUB_CMDLINE_LINUX_DEFAULT=\"[^\"]*)\"/\\1 {parameters}\"/' /etc/default/grub";

        return "cp -a /etc/default/grub /etc/default/grub.bak.$(date +%Y%m%d%H%M%S) && " +
               stripOld + " && " +
               appendNew + " && " +
               "grep '^GRUB_CMDLINE_LINUX_DEFAULT=' /etc/default/grub && " +
               "update-grub";
    }
}
