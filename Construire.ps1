# Sentinelle | Diffusion gratuite, revente interdite. Voir LICENSE.
param([switch]$Tests)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    $compiler = Get-ChildItem -Path "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $compiler) { throw 'Un SDK .NET récent est requis pour compiler.' }

    $assemblies = 'mscorlib','System','System.Core','System.Xml','System.Xml.Linq','System.Management',
        'System.Drawing','System.Windows.Forms','System.Runtime.Serialization','System.Net.Http',
        'System.IO.Compression','System.IO.Compression.FileSystem',
        'WPF\UIAutomationClient','WPF\UIAutomationTypes','WPF\WindowsBase'
    $refs = $assemblies | ForEach-Object { "/reference:$framework\$_.dll" }
    $options = @('/noconfig','/nostdlib+','/nologo','/langversion:10.0','/codepage:65001',
        '/deterministic+','/optimize+','/platform:x64','/warn:4')
    $files = @(Get-ChildItem -LiteralPath src -Filter '*.cs' | ForEach-Object FullName)
    $options += '/resource:LICENSE,Sentinelle.Licence',"/pathmap:$PSScriptRoot=/_"
    foreach ($langue in Get-ChildItem -LiteralPath 'lang' -Filter '*.txt' -File) {
        $options += "/resource:$($langue.FullName),Sentinelle.lang.$($langue.BaseName)"
    }
    $null = New-Item -ItemType Directory -Path 'bin' -Force
    if ($Tests) {
        $out = 'bin\Verifier.exe'
        $options += '/target:exe','/main:Verifier','/define:TESTS'
        $files += @(Get-ChildItem -LiteralPath Tests -Filter '*.cs' | ForEach-Object FullName)
    } else {
        $out = 'bin\Sentinelle.exe'
        $options += '/target:winexe','/main:Sentinelle.Program','/win32icon:src\signal.ico'
    }
    & $dotnet $compiler.FullName @options @refs "/out:$out" @files
    if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }
    Copy-Item -LiteralPath 'LICENSE' -Destination 'bin\LICENSE' -Force
    Get-Item -LiteralPath $out | Select-Object Name,Length
} finally {
    Pop-Location
}
