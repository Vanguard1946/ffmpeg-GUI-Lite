$ErrorActionPreference='Stop'
$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $root 'build.ps1') -Test
Set-Location -LiteralPath $PSScriptRoot
if (!(Test-Path -LiteralPath '.\中文 视频 & test.mkv')) {
    & ffmpeg.exe -v error -n -f lavfi -i "testsrc2=size=640x360:rate=30" -f lavfi -i "sine=frequency=440:sample_rate=44100" -t 4 -c:v libx264 -preset ultrafast -c:a aac '.\中文 视频 & test.mkv'
    if ($LASTEXITCODE -ne 0) { throw "Video test source failed" }
}
if (!(Test-Path -LiteralPath '.\音乐.wav')) {
    & ffmpeg.exe -v error -n -f lavfi -i "sine=frequency=440:sample_rate=44100" -t 1 '.\音乐.wav'
    if ($LASTEXITCODE -ne 0) { throw "Audio test source failed" }
}
foreach ($clip in @(@('蓝色 无声.mp4','blue','240x320',25,0),@("红色 O'Brien.mp4",'red','320x240',30,440),@('绿色 & 音轨.mp4','green','320x240',30,880),@('黄色 无声.mp4','yellow','240x320',25,0))) {
    if (Test-Path -LiteralPath $clip[0]) {continue}
    $audio=@()
    if($clip[4]) {$audio=@('-f','lavfi','-i',"sine=frequency=$($clip[4]):sample_rate=44100",'-c:a','aac')}
    & ffmpeg.exe -v error -n -f lavfi -i "color=c=$($clip[1]):size=$($clip[2]):rate=$($clip[3])" @audio -t 1.2 -c:v libx264 -preset ultrafast $clip[0]
    if ($LASTEXITCODE -ne 0) {throw 'Clip generation failed'}
}
& .\Check.exe
if ($LASTEXITCODE -ne 0) {throw 'Test failed'}
