$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$ff = Get-ChildItem build\media-tools -Filter 'ffmpeg*.exe' -Recurse | Select-Object -First 1
if (!$ff) { throw "Install imageio-ffmpeg in build\media-tools first." }
New-Item -ItemType Directory -Force build\streams | Out-Null
Push-Location build\streams
try {
    foreach ($h in 720,1080) {
        $w=$h*16/9
        & $ff.FullName -hide_banner -loglevel error -y -f lavfi -i "testsrc2=size=$($w)x$($h):rate=30" -f lavfi -i 'anullsrc=r=48000:cl=stereo' -t 22 -c:v libx264 -threads 3 -preset veryfast -b:v 3200k -g 60 -sc_threshold 0 -c:a aac -hls_time 2 -hls_list_size 0 -f hls "$h.m3u8"
        if($LASTEXITCODE){throw "FFmpeg failed."}
    }
} finally {Pop-Location}
