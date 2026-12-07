$ErrorActionPreference = 'Stop'
$source = 'C:\Users\GOLD COMPUTERS\AppData\Local\Packages\ff5c2770-73bb-401c-991b-a1ec4d5e6434_ycbtsaevs229r\LocalCache\Local\Carreer_manager\career_manager.db'
$destination = 'C:\Users\GOLD COMPUTERS\Documents\GitHub\DEVOIR_C#\Carreer_Manager\Carreer_manager\demo-data\career_manager_demo_20261207.db'
if (Test-Path -LiteralPath $destination) { throw 'Destination exists; refusing overwrite.' }
[System.IO.Directory]::CreateDirectory((Split-Path -Parent $destination)) | Out-Null
$src = [System.IO.FileStream]::new($source, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
$sha = [System.Security.Cryptography.SHA256]::Create()
$sourceHash = [BitConverter]::ToString($sha.ComputeHash($src)).Replace('-', '').ToLowerInvariant()
$src.Position = 0
$dst = [System.IO.FileStream]::new($destination, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
$src.CopyTo($dst); $dst.Flush($true); $dst.Dispose(); $src.Dispose()
$copyHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash.ToLowerInvariant()
if ($sourceHash -ne $copyHash) { throw 'SHA-256 mismatch; do not use the copy.' }
"SOURCE=$source`nDESTINATION=$destination`nSHA256=$copyHash`nSOURCE_MODIFIED=False`nSQLITE_OPENED=False" | Set-Content -LiteralPath ($destination + '.copy-report.txt') -Encoding UTF8
