param([string]$Editor='C:\Program Files\Unity\Hub\Editor\6000.3.2f1\Editor')
$ErrorActionPreference='Stop'
$project=(Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$src=Join-Path $project 'Assets\Scripts\Expedition\ExpeditionRules.cs'
$config=Join-Path $project 'Assets\Resources\Expedition\Expedition.json'
$root=Split-Path (Get-Command dotnet.exe).Source
$pack=Get-ChildItem "$root\packs\Microsoft.NETCore.App.Ref" -Directory -Filter '10.*'|Sort-Object {[version]$_.Name} -Descending|Select-Object -First 1
if(!$pack){throw 'Requires .NET SDK 10'}
$run=New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('VRClubCheck-'+[guid]::NewGuid().ToString('N')))
Push-Location $run.FullName
try{
    Copy-Item -LiteralPath $config -Destination .
    Copy-Item "$Editor\Data\Managed\UnityEngine\UnityEngine.CoreModule.dll","$Editor\Data\Managed\UnityEngine\UnityEngine.SharedInternalsModule.dll" .
    $refs=Get-ChildItem "$($pack.FullName)\ref\net10.0\*.dll"|ForEach-Object {'-r:"'+$_.FullName+'"'}
    $refs | Set-Content refs.rsp -Encoding utf8
    '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}'|Set-Content Campaign.runtimeconfig.json -Encoding ascii
    dotnet "$Editor\Data\DotNetSdkRoslyn\csc.dll" -nologo -noconfig -nostdlib '@refs.rsp' -r:UnityEngine.CoreModule.dll -r:UnityEngine.SharedInternalsModule.dll -out:Campaign.dll "$PSScriptRoot\CampaignTests.cs.txt" $src
    if($LASTEXITCODE){throw 'Compilation failed'}
    dotnet Campaign.dll
    if($LASTEXITCODE){throw 'Campaign test failed'}
}finally{
    Pop-Location
    foreach($file in 'Campaign.dll','Campaign.runtimeconfig.json','refs.rsp','Expedition.json','UnityEngine.CoreModule.dll','UnityEngine.SharedInternalsModule.dll'){
        $target=Join-Path $run.FullName $file
        if(Test-Path -LiteralPath $target){Remove-Item -LiteralPath $target}
    }
    if(!(Get-ChildItem -LiteralPath $run.FullName -Force)){Remove-Item -LiteralPath $run.FullName}
}
