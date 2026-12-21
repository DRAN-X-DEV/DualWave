param(
    [Parameter(Mandatory)][string]$DependencyFile,
    [Parameter(Mandatory)][string]$AssetsFile,
    [Parameter(Mandatory)][string]$PublishDirectory
)

$ErrorActionPreference = 'Stop'
$deps = Get-Content -LiteralPath $DependencyFile -Raw | ConvertFrom-Json -AsHashtable
$assets = Get-Content -LiteralPath $AssetsFile -Raw | ConvertFrom-Json -AsHashtable
$target = $deps.targets[$deps.runtimeTarget.name]
$licenseDirectory = Join-Path $PublishDirectory 'Licenses'
New-Item -ItemType Directory -Path $licenseDirectory | Out-Null
Copy-Item -LiteralPath (Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'LICENSE') -Destination (Join-Path $PublishDirectory 'LICENSE.txt')

$components = foreach ($entry in $target.GetEnumerator()) {
    $record = $entry.Value
    $metadata = $deps.libraries[$entry.Key]
    if ($metadata.type -eq 'project') { continue }
    if (!$record.runtime -and !$record.native -and !$record.resources -and !$record.runtimeTargets) { continue }
    $id, $version = ($entry.Key -replace '^runtimepack\.', '') -split '/', 2
    $package = $null
    foreach ($cache in $assets.packageFolders.Keys) {
        $candidate = Join-Path $cache "$($id.ToLowerInvariant())/$version"
        if (Test-Path -LiteralPath $candidate -PathType Container) { $package = $candidate; break }
    }
    if (!$package) { throw "Cannot inventory restored package $id/$version" }
    $nuspec = Get-ChildItem -LiteralPath $package -Filter '*.nuspec' -File | Select-Object -First 1
    [xml]$spec = Get-Content -LiteralPath $nuspec.FullName -Raw
    $info = $spec.package.metadata
    $component = @{
        type = 'library'
        name = $id
        version = $version
        purl = "pkg:nuget/$id@$version"
        properties = @(@{name = 'dualwave:resolved-package-type'; value = $metadata.type})
    }
    if ($info.license.type -eq 'expression') {
        $component.licenses = @(@{expression = $info.license.InnerText})
    } elseif ($id -eq 'NAudio') {
        $component.licenses = @(@{license = @{id = 'MIT'}})
    } elseif ($info.licenseUrl) {
        $component.licenses = @(@{license = @{name = 'Publisher license terms'; url = [string]$info.licenseUrl}})
    }
    if ($info.copyright) { $component.copyright = [string]$info.copyright }
    foreach ($notice in Get-ChildItem -LiteralPath $package -File | Where-Object Name -Match '^(license|notice|third.party)') {
        Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $licenseDirectory "$id-$($notice.Name)")
    }
    $component
}

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'licenses/Apache-2.0.txt') -Destination $licenseDirectory
$components = @($components) + @(@{ type = 'data'; name = 'Inter font family'; licenses = @(@{license = @{id = 'OFL-1.1'}}) })
$product = $target.Keys | Where-Object { $_ -like 'DualWave/*' } | Select-Object -First 1
$application = @{
    type = 'application'
    name = 'DualWave'
    version = ($product -split '/', 2)[1]
    properties = @(@{
        name = 'dualwave:informational-version'
        value = (Get-Item -LiteralPath (Join-Path $PublishDirectory 'DualWave.dll')).VersionInfo.ProductVersion
    })
}
$bom = @{
    bomFormat = 'CycloneDX'
    specVersion = '1.5'
    version = 1
    metadata = @{
        timestamp = [DateTime]::UtcNow.ToString('o')
        component = $application
    }
    components = @($components | Sort-Object { $_.name })
}
$bom | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $PublishDirectory 'DualWave.cdx.json') -Encoding utf8NoBOM
