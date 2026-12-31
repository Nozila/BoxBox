# O que o Windows desta máquina faz quando se pede outro plano ou outro modo de energia: o sim dele não basta, conta o que se lê depois.
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class En { [DllImport("powrprof")] public static extern uint PowerSetActiveOverlayScheme(ref Guid s); [DllImport("powrprof")] public static extern uint PowerGetEffectiveOverlayScheme(out Guid s); [DllImport("powrprof")] static extern uint PowerGetActiveScheme(IntPtr r, out IntPtr s); [DllImport("powrprof")] public static extern uint PowerSetActiveScheme(IntPtr r, ref Guid s);
  public static string Le() { IntPtr p; uint a = PowerGetActiveScheme(IntPtr.Zero, out p); string t = a == 0 ? ((Guid)Marshal.PtrToStructure(p, typeof(Guid))).ToString().Substring(0, 8) : "erro " + a; Guid g; uint b = PowerGetEffectiveOverlayScheme(out g); return "plano " + t + ", modo " + (b == 0 ? g.ToString().Substring(0, 8) : "erro " + b); } }
'@
$eq = [Guid]'381b4222-f694-41f0-9685-ff5bb260df2e'; (Get-CimInstance Win32_OperatingSystem).Caption; powercfg /list; "antes: $([En]::Le())"; "pedir Equilibrado: $([En]::PowerSetActiveScheme([IntPtr]::Zero, [ref]$eq))"
foreach ($ms in 0, 50, 200, 1000, 4000) { Start-Sleep -Milliseconds $ms; "  mais $ms ms: $([En]::Le())" }
foreach ($m in @('eficiencia', '961cc777-2547-4f9d-8174-7d86181b8a7a'), @('desempenho', 'ded574b5-45a0-4f42-8737-46345c09c238'), @('equilibrado', '00000000-0000-0000-0000-000000000000')) { $g = [Guid]$m[1]; "pedir $($m[0]): $([En]::PowerSetActiveOverlayScheme([ref]$g))"; foreach ($ms in 0, 50, 200, 1000) { Start-Sleep -Milliseconds $ms; "  mais $ms ms: $([En]::Le())" } }
