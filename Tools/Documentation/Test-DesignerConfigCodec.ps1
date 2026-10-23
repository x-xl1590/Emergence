param(
    [string]$ProjectRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path,
    [string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) ('Perception-ConfigCodec-' + [Guid]::NewGuid().ToString('N'))),
    [string]$Workbook,
    [string]$Csv
)
$ErrorActionPreference = 'Stop'

# 使用已安装的 .NET SDK 和本地引用程序集；不启动 Unity、不访问网络、不改游戏场景。
$sdk = (& dotnet --list-sdks | Select-Object -Last 1)
if (!$sdk -or $sdk -notmatch '^(\S+) \[(.+)\]') { throw '没有找到本地 .NET SDK。' }
$sdkVersion = $Matches[1]
$sdkRoot = $Matches[2]
$dotnetRoot = Split-Path $sdkRoot
$compiler = Join-Path $sdkRoot "$sdkVersion/Roslyn/bincore/csc.dll"
$refRoot = Join-Path $dotnetRoot 'packs/Microsoft.NETCore.App.Ref'
$refVersion = Get-ChildItem -LiteralPath $refRoot -Directory | Sort-Object { [Version]$_.Name } | Select-Object -Last 1
$framework = Get-ChildItem -LiteralPath (Join-Path $refVersion.FullName 'ref') -Directory | Select-Object -First 1
$runtimeVersion = (& dotnet --list-runtimes | Where-Object { $_ -match '^Microsoft.NETCore.App ' } | Select-Object -Last 1) -replace '^Microsoft.NETCore.App (\S+).+$','$1'
$toolSource = Join-Path $ProjectRoot 'Assets/Editor/DesignerConfig/DesignerConfigTable.cs'
$checkSource = Join-Path $PSScriptRoot 'DesignerConfigCodecChecks.cs'
if (!(Test-Path -LiteralPath $toolSource)) { throw "工具源文件不存在：$toolSource" }
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$assembly = Join-Path $OutputDirectory 'DesignerConfigCodecChecks.dll'
$response = Join-Path $OutputDirectory 'compile.rsp'
$arguments = @('/nologo','/target:exe','/langversion:9.0','/define:UNITY_EDITOR','/nostdlib+',('/out:"' + $assembly + '"'))
$arguments += Get-ChildItem -LiteralPath $framework.FullName -Filter '*.dll' | ForEach-Object { '/reference:"' + $_.FullName + '"' }
$arguments += '"' + $toolSource + '"'
$arguments += '"' + $checkSource + '"'
[IO.File]::WriteAllLines($response, $arguments, [Text.UTF8Encoding]::new($false))
& dotnet $compiler ("@$response")
if ($LASTEXITCODE -ne 0) { throw "独立编译失败：exit=$LASTEXITCODE" }
$runtimeConfig = @{ runtimeOptions = @{ tfm = $framework.Name; framework = @{ name = 'Microsoft.NETCore.App'; version = $runtimeVersion } } } | ConvertTo-Json -Depth 4
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'DesignerConfigCodecChecks.runtimeconfig.json'), $runtimeConfig, [Text.UTF8Encoding]::new($false))
if ($Workbook -or $Csv) {
    if (!$Workbook -or !$Csv) { throw '成品对照验证必须同时提供 -Workbook 与 -Csv。' }
    & dotnet $assembly '--compare' $Workbook $Csv
} else {
    & dotnet $assembly (Join-Path $OutputDirectory 'fixtures')
}
if ($LASTEXITCODE -ne 0) { throw "Codec 检查失败：exit=$LASTEXITCODE" }
Write-Output ('验证输出保留在：' + $OutputDirectory)
