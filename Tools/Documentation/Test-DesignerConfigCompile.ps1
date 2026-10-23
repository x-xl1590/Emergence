param(
    [string]$ProjectRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path,
    [string]$EditorData = 'C:/Program Files/Unity/Hub/Editor/2022.3.62f3/Editor/Data',
    [string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) ('Perception-ConfigCompile-' + [Guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $EditorData 'DotNetSdkRoslyn/csc.dll'
$toolDirectory = Join-Path $ProjectRoot 'Assets/Editor/DesignerConfig'
if (!(Test-Path -LiteralPath $compiler)) { throw "Unity Roslyn 不存在：$compiler" }
if (!(Test-Path -LiteralPath $toolDirectory)) { throw "工具目录不存在：$toolDirectory" }
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$response = Join-Path $OutputDirectory 'compile.rsp'
$outputAssembly = Join-Path $OutputDirectory 'DesignerConfig.EditorChecks.dll'
$arguments = @('/nologo','/target:library','/langversion:9.0','/define:UNITY_EDITOR,UNITY_2022_3,UNITY_2022_3_OR_NEWER','/nostdlib+',('/out:"' + $outputAssembly + '"'))
$references = @((Join-Path $EditorData 'NetStandard/ref/2.1.0/netstandard.dll'))
$references += Get-ChildItem -LiteralPath (Join-Path $EditorData 'Managed/UnityEngine') -Filter 'UnityEngine*.dll' | Select-Object -ExpandProperty FullName
$references += Get-ChildItem -LiteralPath (Join-Path $EditorData 'Managed') -Filter 'UnityEditor*.dll' | Select-Object -ExpandProperty FullName
$arguments += $references | Sort-Object -Unique | ForEach-Object { '/reference:"' + $_ + '"' }
$sources = @(Get-ChildItem -LiteralPath $toolDirectory -Filter '*.cs' -Recurse | Where-Object { $_.FullName -notmatch '[\\/]Tests[\\/]' })
$arguments += $sources | ForEach-Object { '"' + $_.FullName + '"' }
[IO.File]::WriteAllLines($response, $arguments, [Text.UTF8Encoding]::new($false))
& dotnet $compiler ("@$response")
if ($LASTEXITCODE -ne 0) { throw "Unity 引用程序集独立编译失败：exit=$LASTEXITCODE" }
Write-Output ('PASS Unity 2022.3 Roslyn 独立编译，源文件数：' + $sources.Count)
Write-Output ('DLL 和编译参数保留在：' + $OutputDirectory)
