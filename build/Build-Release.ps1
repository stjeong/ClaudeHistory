<#
.SYNOPSIS
  ClaudeHistory 를 Release 로 게시하고 zip 과 msix 를 만든다.

.PARAMETER Version
  세 자리(1.2.3) 또는 네 자리(1.2.3.0) 버전. msix 에는 네 자리로 들어간다.

.PARAMETER PfxPath
  msix 서명용 인증서(.pfx). 없으면 자체 서명 인증서를 만들어 서명하고,
  설치 전에 신뢰시켜야 하는 공개 인증서(.cer)도 함께 출력한다.

.PARAMETER PfxPassword
  PfxPath 인증서의 암호.

.EXAMPLE
  ./build/Build-Release.ps1 -Version 1.0.0
#>
param(
    [Parameter(Mandatory)] [string] $Version,
    [string] $PfxPath,
    [string] $PfxPassword,
    [string] $Runtime = 'win-x64',
    [string] $OutDir = (Join-Path $PSScriptRoot '..\artifacts')
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$project = Join-Path $root 'src\ClaudeHistory.csproj'

if ($Version -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') { throw "버전 형식이 잘못됐습니다: $Version" }
$msixVersion = if ($Version.Split('.').Count -eq 3) { "$Version.0" } else { $Version }

$OutDir = [IO.Path]::GetFullPath($OutDir)
$work = Join-Path $OutDir 'work'
$publishDir = Join-Path $work 'publish'
$layoutDir = Join-Path $work 'msix'
Remove-Item $OutDir -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $publishDir, $layoutDir | Out-Null

# ---------------------------------------------------------------- 게시
# self-contained: 대상 PC 에 .NET 런타임이 없어도 실행된다.
dotnet publish $project -c Release -r $Runtime --self-contained true `
    -p:Version=$Version -p:PublishSingleFile=false -o $publishDir
if ($LASTEXITCODE) { throw 'dotnet publish 실패' }
Get-ChildItem $publishDir -Filter *.pdb | Remove-Item

# ---------------------------------------------------------------- zip
$zipPath = Join-Path $OutDir "ClaudeHistory-$Version-$Runtime.zip"
Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $zipPath
Write-Host "zip: $zipPath"

# ---------------------------------------------------------------- Windows SDK 도구
$kits = 'C:\Program Files (x86)\Windows Kits\10\bin'
function Find-SdkTool([string] $name) {
    $tool = Get-ChildItem $kits -Recurse -Filter $name -ErrorAction SilentlyContinue |
        Where-Object { $_.DirectoryName -like '*\x64' } |
        Sort-Object { [version]($_.Directory.Parent.Name -replace '[^\d.]', '0') } -Descending |
        Select-Object -First 1
    if (-not $tool) { throw "$name 을 찾을 수 없습니다. Windows SDK 가 필요합니다." }
    $tool.FullName
}
$makeappx = Find-SdkTool 'makeappx.exe'
$signtool = Find-SdkTool 'signtool.exe'

# ---------------------------------------------------------------- 서명 인증서
$generated = $false
if ($PfxPath) {
    $securePwd = ConvertTo-SecureString $PfxPassword -AsPlainText -Force
    $cert = Get-PfxData -FilePath $PfxPath -Password $securePwd
    $publisher = $cert.EndEntityCertificates[0].Subject
} else {
    $publisher = 'CN=ClaudeHistory'
    $PfxPassword = [Guid]::NewGuid().ToString('N')
    $securePwd = ConvertTo-SecureString $PfxPassword -AsPlainText -Force
    $cert = New-SelfSignedCertificate -Type Custom -Subject $publisher `
        -KeyUsage DigitalSignature -FriendlyName 'ClaudeHistory MSIX' `
        -CertStoreLocation 'Cert:\CurrentUser\My' `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
    $PfxPath = Join-Path $work 'signing.pfx'
    Export-PfxCertificate -Cert $cert -FilePath $PfxPath -Password $securePwd | Out-Null
    Export-Certificate -Cert $cert -FilePath (Join-Path $OutDir 'ClaudeHistory.cer') | Out-Null
    Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)"
    $generated = $true
}
Write-Host "publisher: $publisher"

# ---------------------------------------------------------------- msix 레이아웃
Copy-Item (Join-Path $publishDir '*') $layoutDir -Recurse

$manifest = Get-Content (Join-Path $root 'packaging\Package.appxmanifest') -Raw -Encoding UTF8
$escapedPublisher = [Security.SecurityElement]::Escape($publisher)
$manifest = $manifest.Replace('$VERSION$', $msixVersion).Replace('$PUBLISHER$', $escapedPublisher)
[IO.File]::WriteAllText((Join-Path $layoutDir 'AppxManifest.xml'), $manifest, [Text.UTF8Encoding]::new($false))

# app.ico 에서 msix 로고 PNG 를 만든다.
Add-Type -AssemblyName System.Drawing
$assets = Join-Path $layoutDir 'Assets'
New-Item -ItemType Directory -Force $assets | Out-Null
$icoPath = Join-Path $root 'src\app.ico'
foreach ($logo in @(@{ Name = 'StoreLogo.png'; Size = 50 },
                    @{ Name = 'Square44x44Logo.png'; Size = 44 },
                    @{ Name = 'Square150x150Logo.png'; Size = 150 })) {
    $size = $logo.Size
    $icon = New-Object System.Drawing.Icon($icoPath, 256, 256)
    $src = $icon.ToBitmap()
    $bmp = New-Object System.Drawing.Bitmap($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($src, 0, 0, $size, $size)
    $bmp.Save((Join-Path $assets $logo.Name), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose(); $src.Dispose(); $icon.Dispose()
}

# ---------------------------------------------------------------- msix 생성, 서명
$msixPath = Join-Path $OutDir "ClaudeHistory-$Version-$Runtime.msix"
& $makeappx pack /o /d $layoutDir /p $msixPath
if ($LASTEXITCODE) { throw 'makeappx 실패' }

& $signtool sign /fd SHA256 /f $PfxPath /p $PfxPassword $msixPath
if ($LASTEXITCODE) { throw 'signtool 실패' }
Write-Host "msix: $msixPath"
if ($generated) { Write-Host '자체 서명 인증서로 서명했습니다. ClaudeHistory.cer 를 신뢰할 수 있는 사용자(Trusted People)에 설치해야 msix 를 설치할 수 있습니다.' }

Remove-Item $work -Recurse -Force
