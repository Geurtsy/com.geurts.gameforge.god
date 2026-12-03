# IMPORTANT: Follow GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
param([string]$RepositoryRoot = ([IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))), [string]$TemporaryRoot = ([IO.Path]::Combine([IO.Path]::GetTempPath(), 'ggf-release-gate')))
$ErrorActionPreference = 'Stop'
$fixture = Join-Path $TemporaryRoot ([Guid]::NewGuid().ToString('N'))
$passed = 0
New-Item -ItemType Directory -Path $fixture -Force | Out-Null
$gate = Join-Path $fixture 'Tools~/Validate-Release.ps1'
function Check-Rejection([string]$Name, [string]$Relative, [scriptblock]$Change, [switch]$UnityEvidence) {
    $path = Join-Path $fixture $Relative
    $before = if (Test-Path -LiteralPath $path -PathType Leaf) { [IO.File]::ReadAllBytes($path) } else { $null }
    try {
        & $Change $path
        $rejected = $false
        try { & $gate -RepositoryRoot $fixture -RequireUnityEvidence:$UnityEvidence | Out-Null } catch { $rejected = $true }
        if (-not $rejected) { throw "Release gate accepted invalid fixture: $Name" }
        $script:passed++
    }
    finally { if ($null -eq $before) { if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force } } else { [IO.File]::WriteAllBytes($path, $before) } }
}
try {
    # Git evidence is checked against the same committed history as the release gate.
    $head = (& git -C $RepositoryRoot rev-parse HEAD)
    if ($LASTEXITCODE -ne 0 -or $head -cnotmatch '^[0-9a-f]{40}$') { throw 'The release regression fixture requires an exact repository commit.' }
    & git -C $fixture init --quiet
    if ($LASTEXITCODE -ne 0) { throw 'Could not initialize the disposable fixture repository.' }
    & git -C $fixture fetch --quiet --no-tags -- $RepositoryRoot $head
    if ($LASTEXITCODE -ne 0) { throw 'Could not copy the exact source history into the disposable fixture.' }
    & git -C $fixture checkout --quiet --detach FETCH_HEAD
    if ($LASTEXITCODE -ne 0 -or (& git -C $fixture rev-parse HEAD) -cne $head) { throw 'Could not check out the release candidate in the fixture.' }
    & $gate -RepositoryRoot $fixture -RequireUnityEvidence | Out-Null; $passed++
    Check-Rejection 'stale capability version' 'ForgeCapabilities.json' { param($p) $data=Get-Content -LiteralPath $p -Raw | ConvertFrom-Json; $data.packageVersion='0.0.1'; $data | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $p }
    Check-Rejection 'unsupported operation' 'ForgeCapabilities.json' { param($p) $data=Get-Content -LiteralPath $p -Raw | ConvertFrom-Json; $data.operations[0].id='invented_operation'; $data | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $p }
    Check-Rejection 'planned feature operation' 'ForgeCapabilities.json' { param($p) $data=Get-Content -LiteralPath $p -Raw | ConvertFrom-Json; $data.features[0].implemented=$false; $data.features[0].operations=@($data.operations[0].id); $data | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $p }
    Check-Rejection 'missing dependency declaration' 'ForgeCapabilities.json' { param($p) $data=Get-Content -LiteralPath $p -Raw | ConvertFrom-Json; $data.prerequisites=@(); $data | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $p }
    Check-Rejection 'stale guide release claim' 'Documentation~/AIUsability.md' { param($p) $text=[IO.File]::ReadAllText($p); $version=(Get-Content -LiteralPath (Join-Path $fixture 'package.json') -Raw | ConvertFrom-Json).version; $text=$text.Replace(('"packageVersion": "' + $version + '"'),'"packageVersion": "0.0.1"'); [IO.File]::WriteAllText($p,$text) }
    Check-Rejection 'damaged guide heading' 'Documentation~/AIUsability.md' { param($p) $text=[IO.File]::ReadAllText($p); $text=[regex]::Replace($text,'\A[^\r\n]*', { param($match) '$10.39.1' }); [IO.File]::WriteAllText($p,$text) }
    Check-Rejection 'missing guide heading' 'Documentation~/AIUsability.md' { param($p) $text=[IO.File]::ReadAllText($p); $text=[regex]::Replace($text,'\A[^\r\n]*\r?\n', ''); [IO.File]::WriteAllText($p,$text) }
    Check-Rejection 'stale prose dependency' 'Documentation~/AIUsability.md' { param($p) [IO.File]::AppendAllText($p,"`r`nRequires com.unity.inputsystem 0.0.1.`r`n") }
    Check-Rejection 'guide/example drift' 'Tools~/Examples/AutomationExample.cs' { param($p) [IO.File]::AppendAllText($p,"`r`n// Changed source without updating the supported guide example.") }
    Check-Rejection 'unclassified guide' 'Documentation~/UnclassifiedGateFixture.md' { param($p) [IO.File]::WriteAllText($p,'Current guide without release classification.') }
    Check-Rejection 'unmatched Unity evidence' 'Documentation~/AIUsabilityValidation.json' { param($p) [IO.File]::WriteAllText($p,'{"packageVersion":"0.36.1","unityVersion":"6000.6.3f1","failed":0,"passed":1,"examplesCompiled":true}') } -UnityEvidence
    Check-Rejection 'pending required acceptance' 'Documentation~/AIUsabilityValidation.json' { param($p) $data=Get-Content -LiteralPath $p -Raw | ConvertFrom-Json; $data.publicationReady=$false; $data | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $p } -UnityEvidence
    Check-Rejection 'stale installation tag' 'Documentation~/GameIntegration.md' { param($p) [IO.File]::AppendAllText($p,"`r`nInstall https://github.com/Geurtsy/com.geurts.gameforge.god.git#v0.0.1.`r`n") }
    Check-Rejection 'stale current banner' 'README.md' { param($p) [IO.File]::AppendAllText($p,"`r`n**Version:** 0.0.1`r`n") }
    Check-Rejection 'missing recipe tests' 'ReleaseDocumentation.json' { param($p) $data=Get-Content -LiteralPath $p -Raw | ConvertFrom-Json; $data.integrationRecipes[0].testSource='Tools~/Examples/Missing.cs'; $data | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $p }
    Check-Rejection 'compile-only recipe evidence' 'Documentation~/AIUsabilityValidation.json' { param($p) $data=Get-Content -LiteralPath $p -Raw | ConvertFrom-Json; $data.integrationRecipes=@(); $data | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $p } -UnityEvidence
    Check-Rejection 'embedded source instead of exact Git candidate' 'Documentation~/AIUsabilityValidation.json' {
        param($p)
        $data = Get-Content -LiteralPath $p -Raw | ConvertFrom-Json
        $godSources = @($data.testedPackageSources | Where-Object { $_.packageId -ceq 'com.geurts.gameforge.god' })
        if ($godSources.Count -ne 1) { throw 'Expected exactly one God package source in Unity evidence.' }
        $godSources[0].source = 'embedded'
        $data | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $p
    } -UnityEvidence
    Check-Rejection 'source changed after Unity evidence' 'Editor/BuildForgeStatus.cs' { param($p) [IO.File]::AppendAllText($p, "`r`n// Unqualified source change.") } -UnityEvidence
    Check-Rejection 'default compiler diagnostics remain blocking' 'Documentation~/AIUsabilityValidation.json' { param($p) $data=Get-Content -LiteralPath $p -Raw | ConvertFrom-Json; $data.compilerQualification.diagnostics=1; $data | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $p } -UnityEvidence
    $documents = Get-Content -LiteralPath (Join-Path $fixture 'ReleaseDocumentation.json') -Raw | ConvertFrom-Json
    $evidencePath = Join-Path $fixture 'Documentation~/AIUsabilityValidation.json'
    $evidenceBytes = [IO.File]::ReadAllBytes($evidencePath)
    try {
        foreach ($case in @(
            @{Unity='6000.6.3f1';Accepted=$true}, @{Unity='6000.6.5f1';Accepted=$true},
            @{Unity='6000.6.10f1';Accepted=$true}, @{Unity='6000.7.0f1';Accepted=$true},
            @{Unity='6000.6.3f2';Accepted=$true}, @{Unity='6000.6.3p1';Accepted=$true},
            @{Unity='6000.6.2f99';Accepted=$false}, @{Unity='6000.6.3b99';Accepted=$false},
            @{Unity='6000.6.3f0';Accepted=$false}, @{Unity='6000.6';Accepted=$false},
            @{Unity='6000.6.3f1junk';Accepted=$false}, @{Unity='6000.6.3f999999999999';Accepted=$false}
        )) {
            $admission = [Text.Encoding]::UTF8.GetString($evidenceBytes) | ConvertFrom-Json
            $admission.unityVersion = $case.Unity
            $admission.compilerQualification.unityVersion = $case.Unity
            $admission | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $evidencePath
            $accepted = $true
            try { & $gate -RepositoryRoot $fixture -RequireUnityEvidence | Out-Null } catch { $accepted = $false }
            if ($accepted -ne $case.Accepted) { throw "Unexpected Unity evidence admission: $($case.Unity)" }
            $passed++
        }
    } finally { [IO.File]::WriteAllBytes($evidencePath, $evidenceBytes) }
    $history = Join-Path $fixture $documents.historicalDocuments[0]; $historyBytes = [IO.File]::ReadAllBytes($history)
    try { [IO.File]::WriteAllText($history,'Historical release 0.0.1; deliberately retained evidence.'); & $gate -RepositoryRoot $fixture | Out-Null; $passed++ } finally { [IO.File]::WriteAllBytes($history,$historyBytes) }
    [pscustomobject]@{Passed=$passed;Failed=0;Scope='Current release invariants, minimum/newer Unity evidence admission, older/malformed rejection and explicitly retained history.'} | ConvertTo-Json -Compress
}
finally {
    $resolved = [IO.Path]::GetFullPath($fixture)
    $allowed = [IO.Path]::GetFullPath($TemporaryRoot).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    if (-not $resolved.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe gate fixture cleanup refused.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
