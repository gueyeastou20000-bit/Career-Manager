$ErrorActionPreference = 'Stop'
$db = 'C:\Users\GOLD COMPUTERS\AppData\Local\Packages\ff5c2770-73bb-401c-991b-a1ec4d5e6434_ycbtsaevs229r\LocalCache\Local\Carreer_manager\career_manager.db'
$dir = Split-Path -Parent $db
$report = Join-Path $PSScriptRoot 'demo-db-path-inspection.txt'
$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add("DATABASE_PATH=$db")
if (Test-Path -LiteralPath $db -PathType Leaf) {
    $f = Get-Item -LiteralPath $db
    $lines.Add('DATABASE_EXISTS=True')
    $lines.Add("DATABASE_LENGTH=$($f.Length)")
    $lines.Add("DATABASE_LASTWRITE=$($f.LastWriteTime.ToString('o'))")
} else {
    $lines.Add('DATABASE_EXISTS=False')
}
if (Test-Path -LiteralPath $dir -PathType Container) {
    $lines.Add('DATABASE_DIRECTORY_EXISTS=True')
    $lines.Add('NEIGHBORING_FILES:')
    Get-ChildItem -LiteralPath $dir -Force -File |
        Where-Object { $_.Name -match 'career_manager\.db|\.bak|backup|\.sqlite|\.db-wal|\.db-shm' } |
        Sort-Object Name |
        ForEach-Object { $lines.Add(('{0}`t{1}`t{2}' -f $_.Name, $_.Length, $_.LastWriteTime.ToString('o'))) }
} else {
    $lines.Add('DATABASE_DIRECTORY_EXISTS=False')
}
$lines.Add('ALL_NEIGHBORING_FILES:')
if (Test-Path -LiteralPath $dir -PathType Container) {
    Get-ChildItem -LiteralPath $dir -Force -File | Sort-Object Name |
        ForEach-Object { $lines.Add(('{0}`t{1}`t{2}' -f $_.Name, $_.Length, $_.LastWriteTime.ToString('o'))) }
}
$lines.Add('CAREER_MANAGER_PROCESSES:')
Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match 'Carreer|Career' } |
    ForEach-Object { $lines.Add(('{0}`tPID={1}' -f $_.ProcessName, $_.Id)) }
$lines | Set-Content -LiteralPath $report -Encoding UTF8
