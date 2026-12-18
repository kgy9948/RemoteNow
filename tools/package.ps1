# RemoteNow 릴리스 파일 만들기 → release\
#   RemoteNow-<ver>-Setup.exe (설치 · /S 조용히) · RemoteNow-<ver>-Portable.zip · RemoteNow-<ver>.apk
#   powershell -ExecutionPolicy Bypass -File tools\package.ps1 [-Installer <DeckNow 저장소의 installer 폴더>] [-NoApk]
param([string]$Installer = "$PSScriptRoot\..\..\DeckNow\installer", [switch]$NoApk)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\.."
$host_ = Join-Path $root 'host'
$ver = ([xml](Get-Content "$host_\RemoteNow.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$out = Join-Path $root 'release'; $stage = Join-Path $out 'stage'
Remove-Item -Recurse -Force $stage -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $stage | Out-Null
"RemoteNow $ver"
# 0) 웹 화면을 사이트(docs/app)에도: P2P 는 https://kgy9948.github.io/RemoteNow/app/#p2p=코드 에서 이 화면을 연다
New-Item -ItemType Directory -Force "$root\docs\app" | Out-Null
Copy-Item "$host_\wwwroot\index.html", "$host_\wwwroot\app.js", "$host_\wwwroot\app.css", "$host_\wwwroot\icon.svg", "$host_\wwwroot\app.webmanifest" "$root\docs\app\" -Force

# 1) 한 파일 exe
dotnet publish "$host_\RemoteNow.csproj" -c Release -nologo -v q -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $stage
if ($LASTEXITCODE) { throw 'publish failed' }
Remove-Item "$stage\*.pdb", "$stage\*.xml" -ErrorAction SilentlyContinue
Copy-Item "$root\LICENSE", "$root\THIRD-PARTY-NOTICES.txt" $stage

# 2) 설치 파일 (DeckNow 의 공용 설치 프로그램 껍데기 + setup.ini)
$ins = Resolve-Path $Installer
$stubDir = Join-Path $out 'stub'
dotnet build "$ins\Setup.csproj" -c Release -nologo -v q "-p:Product=RemoteNow" "-p:ProductIcon=$host_\app.ico" -o $stubDir
if ($LASTEXITCODE) { throw 'installer build failed' }
(Get-Content "$host_\setup.ini" -Raw -Encoding UTF8).Replace('{ver}', $ver) | Set-Content "$out\setup.ini" -Encoding UTF8 -NoNewline
python "$ins\make_setup.py" "$stubDir\RemoteNow-Setup.exe" "$out\RemoteNow-$ver-Setup.exe" "$out\setup.ini" "app=$stage"

# 3) 포터블 zip (exe 옆 portable.txt 가 있으면 설정을 그 폴더에)
$port = Join-Path $out "RemoteNow-$ver-Portable"
Remove-Item -Recurse -Force $port -ErrorAction SilentlyContinue
Copy-Item -Recurse $stage $port
Set-Content "$port\portable.txt" 'This file makes RemoteNow keep its settings in the data folder next to the exe (portable). / 이 파일이 있으면 설정을 exe 옆 data 폴더에 저장합니다.' -Encoding UTF8
Compress-Archive -Path "$port\*" -DestinationPath "$out\RemoteNow-$ver-Portable.zip" -Force
Remove-Item -Recurse -Force $port

# 4) Android 앱
if (-not $NoApk) {
  Push-Location "$root\android"
  try { .\gradlew.bat assembleRelease --no-daemon -q; if ($LASTEXITCODE) { throw 'apk build failed' } } finally { Pop-Location }
  Copy-Item "$root\android\app\build\outputs\apk\release\app-release.apk" "$out\RemoteNow-$ver.apk" -Force
}
Get-ChildItem $out -File | Where-Object Name -like "RemoteNow-$ver*" | Select-Object Name, @{n='MB';e={[math]::Round($_.Length/1MB,1)}}
