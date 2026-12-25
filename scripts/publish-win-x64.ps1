$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '..\src\FarmPlus24\FarmPlus24.csproj'
$output = Join-Path $PSScriptRoot '..\publish\win-x64'

if (Test-Path $output) { Remove-Item $output -Recurse -Force }
New-Item -ItemType Directory -Path $output -Force | Out-Null

dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $output

if ($LASTEXITCODE -ne 0) { throw 'Публикация FarmPlus24 завершилась с ошибкой.' }
$exe = Join-Path $output 'FarmPlus24.exe'
if (!(Test-Path $exe)) { throw 'После публикации не найден FarmPlus24.exe.' }
Write-Host "Готово: $exe"
Write-Host 'Это автономный EXE для Windows x64; .NET Runtime отдельно устанавливать не требуется.'
