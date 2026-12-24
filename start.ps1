# 数据中心管理平台 · 一键启动
# 入口：双击根目录 start.cmd（或终端执行 .\start.ps1）
# 行为：后台调用 run.ps1（保持原有启动方式不变），控制台日志写入 logs\datahub-console.log，
#       服务可访问后自动打开浏览器；停止服务请双击 stop.cmd。

param(
    [switch]$NoBrowser
)

$ErrorActionPreference = 'Stop'

# 端口与 run.ps1 中的监听地址保持一致
$Port           = 5080
$TimeoutSeconds = 240

$Root       = $PSScriptRoot
$RunScript  = Join-Path $Root 'run.ps1'
$LogDir     = Join-Path $Root 'logs'
$PidFile    = Join-Path $LogDir 'datahub.pid'
$ConsoleLog = Join-Path $LogDir 'datahub-console.log'
$Url        = "http://localhost:$Port"

function Write-Step { param([string]$Message) Write-Host "==> $Message" -ForegroundColor Cyan }
function Write-Fail { param([string]$Message) Write-Host "[失败] $Message" -ForegroundColor Red }

function Get-PortOwner {
    param([int]$PortNumber)
    $conn = Get-NetTCPConnection -LocalPort $PortNumber -State Listen -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($conn) { return [int]$conn.OwningProcess }
    return 0
}

function Test-IsOurRunProcess {
    param([int]$ProcessId)
    $info = Get-CimInstance Win32_Process -Filter "ProcessId = $ProcessId" -ErrorAction SilentlyContinue
    if (-not $info) { return $false }
    if ($info.Name -notin @('powershell.exe', 'pwsh.exe')) { return $false }
    return ($info.CommandLine -like '*run.ps1*')
}

# ---------- 前置检查 ----------
if (-not (Test-Path -LiteralPath $RunScript)) {
    Write-Fail "未找到启动脚本 run.ps1（路径：$RunScript）"
    exit 1
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Fail "未检测到 .NET SDK，请先安装 .NET 8 SDK 并加入 PATH 后重试。"
    exit 1
}

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null

# ---------- 已在运行 ----------
if (Test-Path -LiteralPath $PidFile) {
    $runningId = 0
    [void][int]::TryParse((Get-Content -LiteralPath $PidFile -ErrorAction SilentlyContinue |
        Select-Object -First 1), [ref]$runningId)

    if ($runningId -gt 0 -and (Test-IsOurRunProcess -ProcessId $runningId)) {
        Write-Host "服务已在运行（PID $runningId）：$Url" -ForegroundColor Green
        if (-not $NoBrowser) { Start-Process $Url }
        exit 0
    }

    # PID 文件已失效（进程不存在或不是本服务）
    Remove-Item -LiteralPath $PidFile -Force -ErrorAction SilentlyContinue
}

# ---------- 端口占用检查 ----------
$ownerId = Get-PortOwner -PortNumber $Port
if ($ownerId -ne 0) {
    $ownerName = (Get-Process -Id $ownerId -ErrorAction SilentlyContinue).ProcessName
    Write-Fail "端口 $Port 已被进程 $ownerName（PID $ownerId）占用，请先停止该进程或双击 stop.cmd 清理。"
    exit 1
}

# ---------- 后台启动（复用 run.ps1，行为不变） ----------
$HostShell = (Get-Process -Id $PID).Path
$childCommand = "& '$RunScript' 2>&1 | Out-File -FilePath '$ConsoleLog' -Encoding utf8"

$startInfo = New-Object System.Diagnostics.ProcessStartInfo
$startInfo.FileName               = $HostShell
$startInfo.Arguments              = "-NoProfile -ExecutionPolicy Bypass -Command `"$childCommand`""
$startInfo.WorkingDirectory       = $Root
$startInfo.UseShellExecute        = $false
$startInfo.CreateNoWindow         = $true
$startInfo.RedirectStandardOutput = $false
$startInfo.RedirectStandardError  = $false

$process = New-Object System.Diagnostics.Process
$process.StartInfo = $startInfo
[void]$process.Start()

Set-Content -LiteralPath $PidFile -Value $process.Id -Encoding ascii

Write-Step "服务启动中（首次启动需编译，请稍候）…… 日志：$ConsoleLog"

# ---------- 等待可访问 ----------
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$ready = $false
while ((Get-Date) -lt $deadline) {
    if ($process.HasExited) { break }
    try {
        $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 3 -ErrorAction Stop
        if ($response.StatusCode -ge 200 -and $response.StatusCode -lt 500) { $ready = $true; break }
    } catch {
        # 服务尚未监听，继续等待
    }
    Start-Sleep -Milliseconds 1500
}

# ---------- 启动失败 ----------
if (-not $ready) {
    if ($process.HasExited) {
        Write-Fail "服务进程已退出（退出码 $($process.ExitCode)），日志末尾如下："
    } else {
        Write-Fail "服务在 $TimeoutSeconds 秒内未就绪，日志末尾如下："
    }
    if (Test-Path -LiteralPath $ConsoleLog) {
        Get-Content -LiteralPath $ConsoleLog -Tail 20 -ErrorAction SilentlyContinue |
            ForEach-Object { Write-Host "    $_" -ForegroundColor DarkGray }
    }
    if ($process.HasExited) { Remove-Item -LiteralPath $PidFile -Force -ErrorAction SilentlyContinue }
    exit 1
}

# ---------- 启动成功 ----------
Write-Host ""
Write-Host "服务已启动：$Url" -ForegroundColor Green
Write-Host "登录账号：admin / Admin@12345"
Write-Host "运行日志：$ConsoleLog"
Write-Host "停止服务：双击 stop.cmd（或执行 .\stop.ps1）"

if (-not $NoBrowser) { Start-Process $Url }
exit 0
