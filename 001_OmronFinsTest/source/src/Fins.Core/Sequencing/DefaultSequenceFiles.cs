using System.Reflection;
using System.Text;

namespace Fins.Core.Sequencing;

/// <summary>
/// 测试序列默认脚本兜底：首次运行或 config 目录缺失时，从程序集内嵌资源生成默认脚本，
/// 避免仅拷贝单个可执行文件时“找不到测试序列文件”。
/// </summary>
public static class DefaultSequenceFiles
{
    /// <summary>若目标文件不存在，则从 <paramref name="resourceAssembly"/> 的内嵌资源中查找同名 JSON 并写出；返回是否生成了文件。</summary>
    public static bool EnsureExists(string filePath, Assembly resourceAssembly)
    {
        if (File.Exists(filePath))
        {
            return false;
        }

        try
        {
            string fileName = Path.GetFileName(filePath);
            string? resourceName = resourceAssembly
                .GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith("." + fileName, StringComparison.OrdinalIgnoreCase));
            if (resourceName is null)
            {
                return false;
            }

            using Stream? stream = resourceAssembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                return false;
            }

            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            string content = reader.ReadToEnd();
            File.WriteAllText(filePath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return true;
        }
        catch
        {
            return false;
        }
    }
}