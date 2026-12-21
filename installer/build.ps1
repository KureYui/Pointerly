param(
    [string]$WixDll,
    [switch]$SkipRestore
)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $project = [xml](Get-Content Pointerly.csproj -Raw)
    $version = $project.Project.PropertyGroup.Version
    $publisher = $project.Project.PropertyGroup.Authors
    $publish = 'bin\installer\app'
    $msi = "bin\installer\Pointerly-$version-win-x64.msi"
    $options = @()
    if ($SkipRestore) { $options += '--no-restore' }
    dotnet publish Pointerly.csproj -c Release -r win-x64 --self-contained true -o $publish @options `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false `
        -p:EnableCompressionInSingleFile=true -p:DebugType=None
    if ($LASTEXITCODE) { throw 'Publish failed' }

    $assets = Get-Content obj\project.assets.json -Raw | ConvertFrom-Json
    $packages = $assets.packageFolders.PSObject.Properties.Name
    $names = @('Microsoft.NETCore.App.Runtime.win-x64', 'Avalonia.Angle.Windows.Natives',
               'SkiaSharp.NativeAssets.Win32', 'HarfBuzzSharp.NativeAssets.Win32')
    $notices = foreach ($name in $names) {
        $reference = @($assets.libraries.PSObject.Properties.Name |
            Where-Object { $_ -like "$name/*" })
        if ($name -eq 'Microsoft.NETCore.App.Runtime.win-x64') {
            $config = Get-Content bin\Release\net10.0-windows\win-x64\Pointerly.runtimeconfig.json -Raw | ConvertFrom-Json
            $runtime = $config.runtimeOptions.includedFrameworks | Where-Object name -eq 'Microsoft.NETCore.App'
            $reference = @("$name/$($runtime.version)")
        }
        if ($reference.Count -ne 1) { throw "Cannot resolve $name" }
        $folder = $packages | ForEach-Object { Join-Path $_ $reference[0] } |
            Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (!$folder) { throw "Package $name not found" }
        $reference[0]
        $license = if ($name -like 'Avalonia.*') { 'LICENSE' } else { 'LICENSE.txt' }
        Get-Content (Join-Path $folder $license) -Raw -Encoding UTF8
        if ($license -eq 'LICENSE.txt') {
            Get-Content (Join-Path $folder 'THIRD-PARTY-NOTICES.txt') -Raw -Encoding UTF8
        }
    }
    $mit = Get-Content LICENSE -Raw
    $copyright = $project.Project.PropertyGroup.Copyright
    if (!$copyright -or !$mit.Contains($copyright)) { throw 'Project copyright must match LICENSE' }
    $notices += $mit.Replace($copyright, "Avalonia - Copyright 2013-2026 The AvaloniaUI Project" + [Environment]::NewLine + "MicroCom.Runtime - Copyright 2021 Nikita Tsukanov")
    $notices | Set-Content "$publish\ThirdPartyNotices.txt" -Encoding UTF8

    if (!$WixDll) {
        $tools = 'bin\installer\tools'
        $wix = "$tools\wix.exe"
        if (!(Test-Path $wix)) {
            dotnet tool install wix --version 5.0.2 --allow-roll-forward --tool-path $tools
            if ($LASTEXITCODE) { throw 'WiX installation failed' }
        }
    }
    $arguments = @('build', 'installer\Pointerly.wxs', '-arch', 'x64', '-d', "Version=$version",
                   '-d', "Publisher=$publisher", '-d', "PublishDir=$publish", '-pdbtype', 'none', '-o', $msi)
    if ($WixDll) { dotnet --roll-forward Major $WixDll @arguments }
    else { & $wix @arguments }
    if ($LASTEXITCODE) { throw 'MSI build failed' }
    Get-Item $msi
}
finally {
    Pop-Location
}
