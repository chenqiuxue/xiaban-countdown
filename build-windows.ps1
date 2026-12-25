# 构建 Windows 托盘版：下班倒计时
# 依赖 Windows 自带的 .NET Framework 4.x（csc.exe），不需要安装额外 SDK
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$candidates = @(
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
$csc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw "未找到 csc.exe（需要 .NET Framework 4.x）" }

& $csc /nologo /target:winexe /optimize+ `
    /out:XiabanCountdown.exe `
    /win32icon:assets\AppIcon.ico `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    Sources\xiaban_countdown_windows.cs
if ($LASTEXITCODE -ne 0) { throw "csc 编译失败" }

Write-Host "OK: $PSScriptRoot\XiabanCountdown.exe"