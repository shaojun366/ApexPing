param([switch]$Test, [switch]$Package, [string]$OutputDirectory = 'dist\ApexPing-0.9.0')
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Windows x64 with .NET Framework 4.8 is required.' }
$output = Join-Path $projectRoot $OutputDirectory
$build = Join-Path $projectRoot 'build'
New-Item -ItemType Directory -Force -Path $output,$build | Out-Null
$references = @('System.dll','System.Core.dll','System.Runtime.Serialization.dll','System.Xml.dll','System.Drawing.dll','System.Windows.Forms.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','System.Xaml.dll') | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
$sources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' | ForEach-Object FullName)
$arguments = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/warn:4','/warnaserror+',('/out:' + (Join-Path $output 'ApexPing.exe')),('/win32manifest:' + (Join-Path $projectRoot 'src\app.manifest')),('/resource:' + (Join-Path $projectRoot 'src\Theme.xaml') + ',Theme.xaml')) + $references + $sources
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'src\App.config') -Destination (Join-Path $output 'ApexPing.exe.config') -Force
foreach ($name in @('README.md','CHANGELOG.md','LICENSE')) { if (Test-Path -LiteralPath (Join-Path $projectRoot $name)) { Copy-Item -LiteralPath (Join-Path $projectRoot $name) -Destination $output -Force } }
if (Test-Path -LiteralPath (Join-Path $projectRoot 'docs')) { Copy-Item -LiteralPath (Join-Path $projectRoot 'docs') -Destination $output -Recurse -Force }
# Local voice assets are optional in a source-only checkout.
$voiceOutput = Join-Path $output 'voice-packs'
$voiceEntries = @()
foreach($language in @('zh-CN','en-US')) {
    $voiceLibrary = Join-Path $projectRoot ('voice-packs\all-legends-' + $language)
    $catalogFile = Join-Path $voiceLibrary 'catalog.json'
    if(-not (Test-Path -LiteralPath $catalogFile)) { continue }
    $catalog = Get-Content -LiteralPath $catalogFile -Raw -Encoding UTF8 | ConvertFrom-Json
    $voiceEntries += @($catalog.packs)
    New-Item -ItemType Directory -Force -Path $voiceOutput | Out-Null
    Get-ChildItem -LiteralPath $voiceLibrary -Directory | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $voiceOutput -Recurse -Force
    }
    foreach($note in @(Get-ChildItem -LiteralPath $voiceLibrary -File | Where-Object Name -ne 'catalog.json')) {
        Copy-Item -LiteralPath $note.FullName -Destination (Join-Path $voiceOutput ($language + '-' + $note.Name)) -Force
    }
}
if($voiceEntries.Count -gt 0) {
    if(@($voiceEntries | Group-Object id | Where-Object Count -gt 1).Count -gt 0) { throw 'Duplicate voice pack ID' }
    @{schema_version=1; packs=@($voiceEntries)} | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $voiceOutput 'catalog.json') -Encoding UTF8
}
$badges = Join-Path $projectRoot 'badge-assets'
if (Test-Path -LiteralPath $badges) {
    $badgeOutput=Join-Path $output 'badges'
    New-Item -ItemType Directory -Force -Path $badgeOutput | Out-Null
    Get-ChildItem -LiteralPath $badges -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $badgeOutput -Force }
}
$stickers=Join-Path $projectRoot 'pet-assets\stickers'
if(Test-Path -LiteralPath $stickers) {
    $stickerOutput=Join-Path $output 'pet-assets\stickers'
    New-Item -ItemType Directory -Force -Path $stickerOutput | Out-Null
    Get-ChildItem -LiteralPath $stickers -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $stickerOutput -Force }
}
$nessieModel=Join-Path $projectRoot 'pet-assets\nessie'
if(Test-Path -LiteralPath $nessieModel) {
    $modelOutput=Join-Path $output 'pets\nessie'
    New-Item -ItemType Directory -Force -Path $modelOutput | Out-Null
    Get-ChildItem -LiteralPath $nessieModel -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $modelOutput -Force }
}
Write-Output "Built: $output\ApexPing.exe"
if ($Test) {
    $testExe = Join-Path $build 'ApexPing.Tests.exe'
    $testArguments = @('/nologo','/target:exe','/platform:x64','/codepage:65001',('/out:' + $testExe)) + $references + @((Join-Path $projectRoot 'src\Core.cs'),(Join-Path $projectRoot 'tests\CoreTests.cs'))
    & $compiler @testArguments
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    & $testExe (Join-Path $build 'test-data')
    if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }
    $petTestExe=Join-Path $build 'ApexPing.PetTests.exe'
    $petArgs=@('/nologo','/target:exe','/platform:x64','/codepage:65001','/warn:4','/warnaserror+',('/out:'+$petTestExe))+$references+@((Join-Path $projectRoot 'src\Core.cs'),(Join-Path $projectRoot 'src\PetLogic.cs'),(Join-Path $projectRoot 'tests\PetTests.cs'))
    & $compiler @petArgs
    if($LASTEXITCODE -ne 0) { throw 'Pet tests compilation failed.' }
    & $petTestExe (Join-Path $build 'pet-test-data')
    if($LASTEXITCODE -ne 0) { throw 'Pet tests failed.' }
    $pointerTestExe=Join-Path $build 'ApexPing.PetPointerTests.exe'
    $pointerArgs=@('/nologo','/target:exe','/platform:x64','/codepage:65001','/warn:4','/warnaserror+',('/out:'+$pointerTestExe))+$references+@((Join-Path $projectRoot 'src\PetPointerGesture.cs'),(Join-Path $projectRoot 'tests\PetPointerTests.cs'))
    & $compiler @pointerArgs
    if($LASTEXITCODE -ne 0) { throw 'Pet pointer tests compilation failed.' }
    & $pointerTestExe
    if($LASTEXITCODE -ne 0) { throw 'Pet pointer tests failed.' }
    $rigTestExe=Join-Path $build 'ApexPing.PetRigTests.exe'
    $rigArgs=@('/nologo','/target:exe','/platform:x64','/codepage:65001','/warn:4','/warnaserror+',('/out:'+$rigTestExe))+$references+@((Join-Path $projectRoot 'src\PetRig2D.cs'),(Join-Path $projectRoot 'tests\PetRigTests.cs'))
    & $compiler @rigArgs
    if($LASTEXITCODE -ne 0) { throw 'Pet rig tests compilation failed.' }
    & $rigTestExe
    if($LASTEXITCODE -ne 0) { throw 'Pet rig tests failed.' }
    if((Test-Path -LiteralPath (Join-Path $nessieModel 'nessie.mesh')) -and (Test-Path -LiteralPath (Join-Path $nessieModel 'nessie.png'))) {
        # The transparent-window regression loads assets exactly as the application does.
        # Stage them next to the test executable so a full local build cannot silently skip it.
        $testModelAssets=Join-Path $build 'pets\nessie'
        New-Item -ItemType Directory -Force -Path $testModelAssets | Out-Null
        Get-ChildItem -LiteralPath $nessieModel -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $testModelAssets -Force }
        if(Test-Path -LiteralPath $stickers) {
            $testStickerAssets=Join-Path $build 'pet-assets\stickers'
            New-Item -ItemType Directory -Force -Path $testStickerAssets | Out-Null
            Get-ChildItem -LiteralPath $stickers -Filter '*.png' -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $testStickerAssets -Force }
        }
        $modelTestExe=Join-Path $build 'ApexPing.PetModelTests.exe'
        $modelArgs=@('/nologo','/target:exe','/platform:x64','/codepage:65001','/warn:4','/warnaserror+','/main:PetModelTests',('/out:'+$modelTestExe))+$references+$sources+@((Join-Path $projectRoot 'tests\PetModelTests.cs'))
        & $compiler @modelArgs
        if($LASTEXITCODE -ne 0) { throw '3D pet tests compilation failed.' }
        & $modelTestExe $nessieModel (Join-Path $build 'model-test-data')
        if($LASTEXITCODE -ne 0) { throw '3D pet tests failed.' }
    }
    $voiceTestExe = Join-Path $build 'ApexPing.VoicePackTests.exe'
    $voiceTestArguments = @('/nologo','/target:exe','/platform:x64','/codepage:65001','/warn:4','/warnaserror+',('/out:' + $voiceTestExe)) + $references + @((Join-Path $projectRoot 'src\Core.cs'),(Join-Path $projectRoot 'src\VoicePacks.cs'),(Join-Path $projectRoot 'tests\VoicePackTests.cs'))
    & $compiler @voiceTestArguments
    if ($LASTEXITCODE -ne 0) { throw 'Voice pack test build failed.' }
    & $voiceTestExe (Join-Path $build 'voice-test-data')
    if ($LASTEXITCODE -ne 0) { throw 'Voice pack tests failed.' }
    $audioTestExe = Join-Path $build 'ApexPing.AudioTests.exe'
    $audioTestArguments = @('/nologo','/target:exe','/platform:x64','/codepage:65001','/warn:4','/warnaserror+',('/out:' + $audioTestExe)) + $references + @((Join-Path $projectRoot 'src\Core.cs'),(Join-Path $projectRoot 'src\VoicePacks.cs'),(Join-Path $projectRoot 'src\AudioPlayback.cs'),(Join-Path $projectRoot 'src\PcmAudioOutput.cs'),(Join-Path $projectRoot 'src\AudioService.cs'),(Join-Path $projectRoot 'tests\AudioTests.cs'))
    & $compiler @audioTestArguments
    if ($LASTEXITCODE -ne 0) { throw 'Audio test build failed.' }
    & $audioTestExe (Join-Path $build 'audio-test-data')
    if ($LASTEXITCODE -ne 0) { throw 'Audio tests failed.' }
    $inputTestExe = Join-Path $build 'ApexPing.InputTests.exe'
    $inputTestArguments = @('/nologo','/target:exe','/platform:x64','/codepage:65001','/warn:4','/warnaserror+',('/out:' + $inputTestExe)) + $references + @((Join-Path $projectRoot 'src\Core.cs'),(Join-Path $projectRoot 'src\Native.cs'),(Join-Path $projectRoot 'src\InputService.cs'),(Join-Path $projectRoot 'tests\InputTests.cs'))
    & $compiler @inputTestArguments
    if ($LASTEXITCODE -ne 0) { throw 'Input test build failed.' }
    & $inputTestExe
    if ($LASTEXITCODE -ne 0) { throw 'Input tests failed.' }
}
if ($Package) {
    $zip = Join-Path $projectRoot 'dist\ApexPing-0.9.0-win-x64.zip'
    Compress-Archive -Path (Join-Path $output '*') -DestinationPath $zip -Force
    Write-Output "Packaged: $zip"
}
