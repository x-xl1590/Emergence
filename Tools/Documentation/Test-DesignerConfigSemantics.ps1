param(
    [string]$ProjectRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path,
    [string]$EditorData = 'C:/Program Files/Unity/Hub/Editor/2022.3.62f3/Editor/Data',
    [string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) ('Perception-ConfigSemantics-' + [Guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'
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
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$assembly = Join-Path $OutputDirectory 'DesignerConfigSemanticChecks.dll'
$response = Join-Path $OutputDirectory 'compile.rsp'
$arguments = @('/nologo','/target:exe','/langversion:9.0','/define:UNITY_EDITOR','/nostdlib+',('/out:"' + $assembly + '"'))
$references = @(Get-ChildItem -LiteralPath $framework.FullName -Filter '*.dll' | Select-Object -ExpandProperty FullName)
$references += Get-ChildItem -LiteralPath (Join-Path $EditorData 'Managed/UnityEngine') -Filter 'UnityEngine*.dll' | Select-Object -ExpandProperty FullName
$references += Get-ChildItem -LiteralPath (Join-Path $EditorData 'Managed') -Filter 'UnityEditor*.dll' | Select-Object -ExpandProperty FullName
$arguments += $references | Sort-Object -Unique | ForEach-Object { '/reference:"' + $_ + '"' }
$arguments += '"' + (Join-Path $ProjectRoot 'Assets/Editor/DesignerConfig/DesignerConfigTable.cs') + '"'
$arguments += '"' + (Join-Path $ProjectRoot 'Assets/Editor/DesignerConfig/DesignerConfigBackend.cs') + '"'
$arguments += '"' + (Join-Path $PSScriptRoot 'DesignerConfigSemanticChecks.cs') + '"'
[IO.File]::WriteAllLines($response, $arguments, [Text.UTF8Encoding]::new($false))
& dotnet $compiler ("@$response")
if ($LASTEXITCODE -ne 0) { throw "语义检查编译失败：exit=$LASTEXITCODE" }
$runtimeConfig = @{ runtimeOptions = @{ tfm = $framework.Name; framework = @{ name = 'Microsoft.NETCore.App'; version = $runtimeVersion } } } | ConvertTo-Json -Depth 4
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'DesignerConfigSemanticChecks.runtimeconfig.json'), $runtimeConfig, [Text.UTF8Encoding]::new($false))
& dotnet $assembly $EditorData
if ($LASTEXITCODE -ne 0) { throw "语义检查失败：exit=$LASTEXITCODE" }
Write-Output ('验证输出保留在：' + $OutputDirectory)
