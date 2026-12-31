# The chest as it would be in a real computer: started by Windows, as Windows, and an ordinary person trying to read it.
# It makes an account of Windows and a task, so it only runs in a machine of GitHub, that is thrown away afterwards.
if (-not $env:GITHUB_ACTIONS) { 'Só nas máquinas do GitHub.'; exit 1 }
$ErrorActionPreference = 'Stop'; $script:bad = 0
function Say($what, $ok) { $(if ($ok) { 'ok    ' } else { 'FALHA ' }) + $what; if (-not $ok) { $script:bad++ } }
$ErrorActionPreference = 'Continue'; cargo build --locked --release -p boxbox-cofre; $ErrorActionPreference = 'Stop'; if ($LASTEXITCODE) { exit 1 }
$safe = Join-Path $env:ProgramFiles 'BoxBox'; $loose = 'C:\Users\Public\solto'; $room = 'C:\ProgramData\BoxBox-Cofre'
New-Item $safe, $loose -ItemType Directory -Force | Out-Null
Copy-Item target\release\boxbox-cofre.exe, target\release\prova-do-cofre.exe $safe; Copy-Item target\release\prova-do-cofre.exe $loose
& "$safe\boxbox-cofre.exe" chip
cmd /c "`"$safe\boxbox-cofre.exe`" servir 2>nul"; Say 'aberto por uma pessoa, não serve' ($LASTEXITCODE -eq 3)

# Somebody without permission arrived first and made the folder: it is not used.
New-Item $room -ItemType Directory | Out-Null
schtasks /Create /TN BoxBox-Cofre /SC ONCE /ST 00:00 /RU SYSTEM /RL HIGHEST /TR "\`"$safe\boxbox-cofre.exe\`" servir" /F | Out-Null
schtasks /Run /TN BoxBox-Cofre | Out-Null; Start-Sleep 4
Say 'pasta que já era de outro não é usada' (-not (Get-Process boxbox-cofre -ErrorAction SilentlyContinue)); Remove-Item $room -Recurse
schtasks /Run /TN BoxBox-Cofre | Out-Null; Start-Sleep 4
$p = Get-Process boxbox-cofre -ErrorAction SilentlyContinue; Say 'o cofre está aberto, como o Windows' ($null -ne $p)

# An ordinary person, without administrator.
$word = -join ((1..20) | ForEach-Object { [char](Get-Random -Minimum 97 -Maximum 122) }) + 'A1!'
New-LocalUser provador -Password (ConvertTo-SecureString $word -AsPlainText -Force) | Out-Null; Add-LocalGroupMember -SID S-1-5-32-545 -Member provador -ErrorAction SilentlyContinue
$who = New-Object Management.Automation.PSCredential "$env:COMPUTERNAME\provador", (ConvertTo-SecureString $word -AsPlainText -Force)
function As-Person($file, $say) {
  $out = "C:\Users\Public\saida.txt"; Remove-Item $out -ErrorAction SilentlyContinue
  $a = @{ FilePath = $file; Credential = $who; WorkingDirectory = 'C:\Users\Public'; PassThru = $true; Wait = $true; RedirectStandardOutput = $out }; if ($say) { $a.ArgumentList = $say }
  $q = Start-Process @a; $t = @(Get-Content $out -Encoding UTF8); $t; if (@($t | Where-Object { $_ -match '^FALHA' }).Count -or -not @($t | Where-Object { $_ -match '^ok' }).Count) { $script:bad++; 'FALHA na parte da pessoa comum' }
}
As-Person "$safe\prova-do-cofre.exe" 'guardar'
As-Person "$loose\prova-do-cofre.exe" 'recusado'

# The side of Box Box itself, in the folder that is protected, and a real browser with pages of this machine.
if (Test-Path ..\BoxBox.exe) {
  Copy-Item ..\BoxBox.exe $safe; New-SelfSignedCertificate -DnsName '*.example.com', 'example.org' -FriendlyName 'boxbox-prova' -CertStoreLocation Cert:\CurrentUser\My | Out-Null
  $told = Join-Path (Get-Location) 'ligado.txt'; $k = Start-Process "$safe\BoxBox.exe" -ArgumentList '--test', "`"$told`"", '23' -PassThru; $null = $k.Handle
  if (-not $k.WaitForExit(420000)) { $k.Kill(); Say 'o lado do Box Box terminou a tempo' $false } elseif (Test-Path $told) { Get-Content $told -Encoding UTF8; if ($k.ExitCode) { $script:bad++ } } else { Say "o lado do Box Box escreveu o que viu ($($k.ExitCode))" $false }
} else { Say 'BoxBox.exe foi compilado' $false }
@'
param([int]$id, [string]$room)
function Say($what, $ok) { $(if ($ok) { 'ok    ' } else { 'FALHA ' }) + $what }
Add-Type 'using System; using System.Runtime.InteropServices; public static class K { [DllImport("kernel32", SetLastError=true)] public static extern IntPtr OpenProcess(uint a, bool b, int id); [DllImport("kernel32")] public static extern bool CloseHandle(IntPtr h); }'
$me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
Say 'quem tenta não é administrador' (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator))
$n = 0; try { $n = @(Get-ChildItem $room -Recurse -ErrorAction Stop).Count; $can = $true } catch { $can = $false }; Say 'programa comum não lista a pasta do cofre' (-not $can)
foreach ($r in 0x10, 0x20, 0x8, 0x2, 0x40, 0x1) { $h = [K]::OpenProcess($r, $false, $id); Say ("programa comum não abre o processo com o direito 0x{0:x}" -f $r) ($h -eq [IntPtr]::Zero) }
$e = $null; try { $s = New-Object IO.Pipes.NamedPipeServerStream 'BoxBox.Cofre', 'InOut', 10; $s.Dispose(); $made = $true } catch { $made = $false }; Say 'programa comum não atende no lugar do cofre' (-not $made)
'@ | Set-Content C:\Users\Public\espia.ps1 -Encoding UTF8
As-Person "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" "-NoProfile -ExecutionPolicy Bypass -File C:\Users\Public\espia.ps1 -id $($p.Id) -room $room"

# What an administrator can do is not hidden: it is said, and it is also how the memory and the files are looked at here.
Add-Type @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Text;
public static class Look {
  [StructLayout(LayoutKind.Sequential)] struct Part { public IntPtr Base, All; public uint First; public ushort Set, X; public IntPtr Size; public uint State, Protect, Kind; }
  [DllImport("kernel32")] static extern IntPtr OpenProcess(uint a, bool b, int id); [DllImport("kernel32")] static extern IntPtr VirtualQueryEx(IntPtr h, IntPtr at, out Part p, IntPtr n); [DllImport("kernel32")] static extern bool ReadProcessMemory(IntPtr h, IntPtr at, byte[] b, IntPtr n, out IntPtr got);
  static int Count(byte[] b, int n, byte[] w) { int c = 0; for (int i = 0; i + w.Length <= n; i++) { if (b[i] != w[0]) continue; int k = 1; while (k < w.Length && b[i + k] == w[k]) k++; if (k == w.Length) c++; } return c; }
  public static int[] In(int id, string word) { IntPtr h = OpenProcess(0x410, false, id); if (h == IntPtr.Zero) return new int[] { -1, 0 }; int c = 0; long all = 0, at = 0; Part p; while (VirtualQueryEx(h, (IntPtr)at, out p, (IntPtr)Marshal.SizeOf(typeof(Part))) != IntPtr.Zero) { long n = p.Size.ToInt64(); if (p.State == 0x1000 && (p.Protect & 0x101) == 0 && n < 1 << 28) { byte[] b = new byte[n]; IntPtr got; if (ReadProcessMemory(h, p.Base, b, (IntPtr)n, out got)) { all += got.ToInt64(); c += Count(b, (int)got, Encoding.UTF8.GetBytes(word)) + Count(b, (int)got, Encoding.Unicode.GetBytes(word)); } } at = p.Base.ToInt64() + n; if (n == 0) break; } return new int[] { c, (int)(all >> 10) }; }
}
'@
$planted = 'SENHA', 'plantada', '7Kq', 'na', 'maquina' -join '-'; $seen = [Look]::In($p.Id, $planted); $name = [Look]::In($p.Id, 'Horta da Ana')
"administrador lê a memória do cofre: $($seen[1]) KB; o nome da conta aparece $($name[0]) vezes, a senha $($seen[0])"
Say 'administrador consegue olhar, como está escrito no plano' ($seen[1] -gt 0 -and $name[0] -gt 0)
Say 'depois de guardada, a senha não ficou na memória do cofre' ($seen[0] -eq 0)
# The folder is only of Windows, so even an administrator has to take it first: a copy made by Windows itself is what is looked at.
schtasks /Create /TN BoxBox-Copia /SC ONCE /ST 00:00 /RU SYSTEM /TR "cmd /c xcopy $room C:\Users\Public\copia /E /I /Y" /F | Out-Null; schtasks /Run /TN BoxBox-Copia | Out-Null; Start-Sleep 4
$files = @(Get-ChildItem C:\Users\Public\copia -Recurse -File); $all = -join ($files | ForEach-Object { [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($_.FullName)) })
"$($files.Count) arquivos, $($all.Length) bytes: $($files.Name -join ', ')"; Say 'nos arquivos copiados não há senha, nome nem site' ($files.Count -ge 2 -and $all -notmatch 'SENHA|Horta|example')
Stop-Process -Id $p.Id -Force; exit $script:bad
