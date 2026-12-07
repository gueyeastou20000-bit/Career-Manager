param([Parameter(Mandatory=$true)][string]$DatabasePath)
$ErrorActionPreference = 'Stop'
$native = 'C:\Users\GOLD COMPUTERS\Documents\GitHub\DEVOIR_C#\Carreer_Manager\Carreer_manager\tests\Carreer_manager.RepositoryTests\bin\Debug\net10.0\runtimes\win-x64\native\e_sqlite3.dll'
if (-not (Test-Path -LiteralPath $DatabasePath -PathType Leaf)) { throw 'Isolated demo database not found.' }
if (-not (Test-Path -LiteralPath $native -PathType Leaf)) { throw 'Local SQLite native library not found.' }
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class CMReadOnlySqlite {
 [DllImport(@"$native", CallingConvention=CallingConvention.Cdecl, EntryPoint="sqlite3_open_v2")] public static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string f, out IntPtr db, int flags, IntPtr vfs);
 [DllImport(@"$native", CallingConvention=CallingConvention.Cdecl, EntryPoint="sqlite3_errmsg")] public static extern IntPtr Error(IntPtr db);
 [DllImport(@"$native", CallingConvention=CallingConvention.Cdecl, EntryPoint="sqlite3_prepare_v2")] public static extern int Prepare(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, int bytes, out IntPtr stmt, IntPtr tail);
 [DllImport(@"$native", CallingConvention=CallingConvention.Cdecl, EntryPoint="sqlite3_step")] public static extern int Step(IntPtr stmt);
 [DllImport(@"$native", CallingConvention=CallingConvention.Cdecl, EntryPoint="sqlite3_column_count")] public static extern int ColumnCount(IntPtr stmt);
 [DllImport(@"$native", CallingConvention=CallingConvention.Cdecl, EntryPoint="sqlite3_column_text")] public static extern IntPtr ColumnText(IntPtr stmt, int i);
 [DllImport(@"$native", CallingConvention=CallingConvention.Cdecl, EntryPoint="sqlite3_column_bytes")] public static extern int ColumnBytes(IntPtr stmt, int i);
 [DllImport(@"$native", CallingConvention=CallingConvention.Cdecl, EntryPoint="sqlite3_finalize")] public static extern int Finalize(IntPtr stmt);
 [DllImport(@"$native", CallingConvention=CallingConvention.Cdecl, EntryPoint="sqlite3_close_v2")] public static extern int Close(IntPtr db);
 public static string Value(IntPtr stmt, int i) { IntPtr p=ColumnText(stmt,i); if(p==IntPtr.Zero)return "NULL"; int n=ColumnBytes(stmt,i); byte[] b=new byte[n]; Marshal.Copy(p,b,0,n); return Encoding.UTF8.GetString(b); }
 public static List<string[]> Query(IntPtr db,string sql) { IntPtr st; int rc=Prepare(db,sql,-1,out st,IntPtr.Zero); if(rc!=0)throw new Exception("SQLite prepare failed: "+Marshal.PtrToStringAnsi(Error(db))); var rows=new List<string[]>(); try { while((rc=Step(st))==100){int n=ColumnCount(st);string[] row=new string[n];for(int i=0;i<n;i++)row[i]=Value(st,i);rows.Add(row);} if(rc!=101)throw new Exception("SQLite step failed: "+Marshal.PtrToStringAnsi(Error(db))); } finally { Finalize(st); } return rows; }
}
"@
$db = [IntPtr]::Zero
$lines = [System.Collections.Generic.List[string]]::new()
try {
    $rc = [CMReadOnlySqlite]::Open([System.IO.Path]::GetFullPath($DatabasePath), [ref]$db, 1, [IntPtr]::Zero)
    if ($rc -ne 0) { throw "SQLite read-only open failed: $rc" }
    $lines.Add("DATABASE=$([System.IO.Path]::GetFullPath($DatabasePath))")
    $users = [CMReadOnlySqlite]::Query($db, "SELECT Id, Role, COALESCE(CAST(M3Role AS TEXT),'NULL'), Status, IsActive FROM Users WHERE lower(Email) LIKE '%elcholo%' OR lower(FullName) LIKE '%elcholo%'")
    $lines.Add("ELCHOLO_MATCHES=$($users.Count)")
    foreach($u in $users) {
        $lines.Add("USER_ID=$($u[0]); LEGACY_ROLE=$($u[1]); M3_ROLE=$($u[2]); STATUS=$($u[3]); ACTIVE=$($u[4])")
        $id = $u[0].Replace("'", "''")
        $clubs = [CMReadOnlySqlite]::Query($db, "SELECT c.Id, c.Name, COUNT(p.Id) FROM UserClubs uc JOIN Clubs c ON c.Id=uc.ClubId LEFT JOIN Players p ON p.ClubId=c.Id WHERE uc.UserId='$id' GROUP BY c.Id,c.Name ORDER BY c.Name")
        $lines.Add("USER_CLUBS=$($clubs.Count)")
        foreach($club in $clubs) { $lines.Add("CLUB=$($club[1]); PLAYERS=$($club[2]); ID=$($club[0])") }
    }
    $counts = [CMReadOnlySqlite]::Query($db, "SELECT (SELECT COUNT(*) FROM Leagues WHERE Name='Premier League'), (SELECT COUNT(*) FROM Competitions WHERE Name='Premier League' AND Season='2026/2027'), (SELECT COUNT(*) FROM Clubs), (SELECT COUNT(*) FROM Players), (SELECT COUNT(*) FROM CompetitionClubs)")
    if($counts.Count -gt 0){$lines.Add("PREMIER_LEAGUE_LEAGUES=$($counts[0][0]); PREMIER_LEAGUE_2026_2027=$($counts[0][1]); TOTAL_CLUBS=$($counts[0][2]); TOTAL_PLAYERS=$($counts[0][3]); COMPETITION_LINKS=$($counts[0][4])")}
} finally { if($db -ne [IntPtr]::Zero){[void][CMReadOnlySqlite]::Close($db)} }
$report = [System.IO.Path]::ChangeExtension($DatabasePath, '.audit.txt')
$lines | Set-Content -LiteralPath $report -Encoding UTF8
$lines
