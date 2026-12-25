# Build soem_bridge.dll (x64) from SOEM 1.4.0 + Npcap import libraries.
#
# Usage (from 005_EcatTest\source\EcatNative):
#   powershell -ExecutionPolicy Bypass -File .\build_native.ps1
#   powershell -ExecutionPolicy Bypass -File .\build_native.ps1 -ZigPath "C:\path\to\zig.exe"
#
# Requires a x86_64 C compiler. The reference build in this repository uses
# Zig's bundled clang (zig cc -target x86_64-windows-gnu); the delivered
# 005_EcatTest\soem_bridge.dll is built with that toolchain from these sources.
# Visual Studio "x64 Native Tools Command Prompt" can also compile the same
# sources (cl /LD ...) with soem-1.4.0\oshw\win32\wpcap\Lib\x64\wpcap.lib and
# Packet.lib, ws2_32.lib, winmm.lib, iphlpapi.lib.

param(
    [string]$ZigPath = "",
    [string]$Output = ""
)

$ErrorActionPreference = "Stop"
$native = $PSScriptRoot
$soem = Join-Path $native "soem-1.4.0"
if ([string]::IsNullOrWhiteSpace($Output)) {
    $Output = Join-Path $native "soem_bridge.dll"
}

if ([string]::IsNullOrWhiteSpace($ZigPath)) {
    $cmd = Get-Command zig -ErrorAction SilentlyContinue
    if ($cmd) { $ZigPath = $cmd.Source }
    elseif ($env:ZIG_EXE -and (Test-Path $env:ZIG_EXE)) { $ZigPath = $env:ZIG_EXE }
    elseif (Test-Path (Join-Path $env:TEMP "ziglang_pkg\ziglang\zig.exe")) { $ZigPath = Join-Path $env:TEMP "ziglang_pkg\ziglang\zig.exe" }
}
if ([string]::IsNullOrWhiteSpace($ZigPath) -or -not (Test-Path $ZigPath)) {
    throw "未找到 zig.exe。请通过 -ZigPath 指定 Zig 路径，或改用 Visual Studio x64 Native Tools 按脚本注释中的 cl 命令编译。"
}

$incs = @(
    "-I$soem\soem",
    "-I$soem\osal",
    "-I$soem\oshw\win32",
    "-I$soem\oshw\win32\wpcap\Include",
    "-I$native"
)
$sources = @(
    "$native\soem_bridge.c",
    "$soem\soem\ethercatbase.c",
    "$soem\soem\ethercatcoe.c",
    "$soem\soem\ethercatconfig.c",
    "$soem\soem\ethercatdc.c",
    "$soem\soem\ethercateoe.c",
    "$soem\soem\ethercatfoe.c",
    "$soem\soem\ethercatmain.c",
    "$soem\soem\ethercatprint.c",
    "$soem\soem\ethercatsoe.c",
    "$soem\osal\osal.c",
    "$soem\oshw\win32\nicdrv.c",
    "$soem\oshw\win32\oshw.c"
)
$libs = @(
    "$soem\oshw\win32\wpcap\Lib\x64\wpcap.lib",
    "$soem\oshw\win32\wpcap\Lib\x64\Packet.lib"
)

& $ZigPath cc -target x86_64-windows-gnu -O2 -shared `
    -DEC_VER1 -DWIN32 -D_WIN32 -D_CRT_SECURE_NO_WARNINGS -Wno-unused-function `
    @incs @sources -o $Output @libs -lws2_32 -lwinmm -liphlpapi
if ($LASTEXITCODE -ne 0) {
    throw "soem_bridge.dll 编译失败（exit $LASTEXITCODE）"
}

$item = Get-Item -LiteralPath $Output
Write-Host "Built $($item.FullName) ($($item.Length) bytes)"