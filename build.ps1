param([switch]$ReusePack)
Set-Location -LiteralPath $PSScriptRoot
$ErrorActionPreference='Stop'
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("/nologo","/utf8output","/optimize+","/r:System.Drawing.dll","/r:System.Windows.Forms.dll","/r:System.IO.Compression.dll","/r:$net\WPF\WindowsBase.dll","/r:$net\WPF\PresentationCore.dll","/r:$net\WPF\PresentationFramework.dll","/r:System.Xaml.dll","/resource:build\pack.zip,pack.zip","/resource:build\art.zip,art.zip","/resource:build\sky.jpg,sky.jpg")
$shared=@("src\Common.cs","src\Theme.cs","src\Settings.cs","src\Temporary.cs")
foreach($d in 'build','release','dist'){if(!(Test-Path $d)){New-Item -ItemType Directory -Path $d | Out-Null}}
if(!$ReusePack){
    & "$net\csc.exe" /nologo /optimize+ /out:build\Pack.exe /r:System.IO.Compression.dll /r:System.Drawing.dll src\Pack.cs src\Common.cs
    if($LASTEXITCODE){throw 'Pack compiler error'}
    .\build\Pack.exe
    if($LASTEXITCODE){throw 'Pack error'}
}
& "$net\csc.exe" @refs /define:QA /out:build\Check.exe /main:Check @shared src\App.cs src\Pack.cs tests\ColorTests.cs tests\SessionTests.cs tests\Mock.cs tests\SettingsTests.cs tests\Check.cs
if($LASTEXITCODE){throw 'Test compiler error'}
.\build\Check.exe
if($LASTEXITCODE){throw 'Native tests failed'}
& "$net\csc.exe" @refs /target:winexe /win32icon:build\main.ico /out:release\逐火指针.exe @shared src\App.cs
if($LASTEXITCODE){throw 'Desktop compiler error'}
$preview = [Diagnostics.ProcessStartInfo]::new()
$preview.FileName = (Resolve-Path 'release/逐火指针.exe').Path
$preview.WorkingDirectory = $PSScriptRoot
$preview.Arguments = '--preview'
$preview.UseShellExecute = $false
$preview.CreateNoWindow = $true
$proc = [Diagnostics.Process]::Start($preview)
$proc.WaitForExit()
if($proc.ExitCode){throw (Get-Content build\error.txt -Raw -Encoding UTF8)}
& "$net\csc.exe" @refs /r:System.Web.Extensions.dll /out:build\Web.exe @shared src\Web.cs
if($LASTEXITCODE){throw 'Web compiler error'}
.\build\Web.exe
if($LASTEXITCODE){throw 'Web builder error'}
Copy-Item -LiteralPath 'src\使用说明.txt' -Destination release -Force
& .\installer.ps1
$base='dist\ChrysosCursors-1.0.7'
Compress-Archive -LiteralPath 'release\逐火指针.exe','release\悬停试用.html','release\使用说明.txt' -DestinationPath "$base-portable.zip" -Force
Compress-Archive -LiteralPath "$base.msi",'release\使用说明.txt' -DestinationPath "$base-share.zip" -Force
@("$base.msi","$base-portable.zip","$base-share.zip") | ForEach-Object {
    (Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_)
} | Set-Content -LiteralPath dist\SHA256SUMS.txt -Encoding ascii
Copy-Item build\preview-Together.png docs\preview.png -Force
Copy-Item build\check.png docs\cursors.png -Force
