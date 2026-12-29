# Builds BoxBox.exe with the C# compiler that ships with Windows. Nothing to install.
$ErrorActionPreference = 'Stop'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Web.Extensions.dll', 'System.Xml.dll', 'System.Management.dll', 'System.Xaml.dll', 'System.Security.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'System.Runtime.dll',
        'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\UIAutomationTypes.dll', 'WPF\UIAutomationProvider.dll' |
    ForEach-Object { '/r:' + (Join-Path $fw $_) }
$src = Join-Path $PSScriptRoot 'src'
$icon = if (Test-Path "$src\boxbox.ico") { "/win32icon:$src\boxbox.ico" }
# The glass is drawn by a small program for the graphics chip, compiled with the DirectX library that Windows already has.
if (-not ('Shader' -as [type])) { Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Shader {
  [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)] static extern int D3DCompile(byte[] s, IntPtr n, string name, IntPtr d, IntPtr i, string entry, string target, uint f1, uint f2, out IntPtr code, out IntPtr error);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Get(IntPtr t);
  static byte[] Bytes(IntPtr b) { IntPtr v = Marshal.ReadIntPtr(b); Get p = (Get)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(v, 3 * IntPtr.Size), typeof(Get)), l = (Get)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(v, 4 * IntPtr.Size), typeof(Get)); byte[] r = new byte[l(b).ToInt64()]; Marshal.Copy(p(b), r, 0, r.Length); return r; }
  public static byte[] Compile(byte[] s) { IntPtr c, e; if (D3DCompile(s, (IntPtr)s.Length, "Glass", IntPtr.Zero, IntPtr.Zero, "main", "ps_2_0", 0x8000, 0, out c, out e) != 0) throw new Exception(System.Text.Encoding.ASCII.GetString(Bytes(e))); return Bytes(c); }
}
'@ }
# Windows describes its own interface for reading the screen inside UIAutomationCore.dll. This turns the description into something the compiler reads; it goes inside the program.
if (-not ('Describe' -as [type])) { Add-Type @'
using System; using System.Reflection; using System.Reflection.Emit; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
public class Describe : ITypeLibImporterNotifySink {
  [DllImport("oleaut32", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void LoadTypeLibEx(string f, int k, out ITypeLib t);
  public void ReportEvent(ImporterEventKind k, int c, string m) { } public Assembly ResolveRef(object o) { return null; }
  public static void Make(string from, string folder, string to) { ITypeLib t; LoadTypeLibEx(from, 2, out t); string was = Environment.CurrentDirectory; Environment.CurrentDirectory = folder; try { AssemblyBuilder a = new TypeLibConverter().ConvertTypeLibToAssembly(t, to, TypeLibImporterFlags.SafeArrayAsSystemArray, new Describe(), null, null, "Uia", null); a.Save(to); } finally { Environment.CurrentDirectory = was; } }
}
'@ }
$uia = Join-Path ([IO.Path]::GetTempPath()) "boxbox-uia-$PID.dll"; [Describe]::Make("$env:WINDIR\System32\UIAutomationCore.dll", [IO.Path]::GetTempPath(), "boxbox-uia-$PID.dll")
$voices = Get-ChildItem "$src\vozes\*.wav" | ForEach-Object { "/resource:$($_.FullName),voz-$($_.Name)" }
$voices += Get-ChildItem "$src\painel\*.*" | ForEach-Object { "/resource:$($_.FullName),painel-$($_.Name)" }
$voices += 'ponte.mjs', 'package.json', 'package-lock.json' | ForEach-Object { "/resource:$src\zap\$_,zap-$_" }
$shader = Join-Path ([IO.Path]::GetTempPath()) "boxbox-$PID.ps"; [IO.File]::WriteAllBytes($shader, [Shader]::Compile([IO.File]::ReadAllBytes("$src\Glass.hlsl")))
& (Join-Path $fw 'csc.exe') /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe /warn:4 "/win32manifest:$src\app.manifest" $icon `
    "/out:$PSScriptRoot\BoxBox.exe" "/resource:$src\Main.xaml,Main.xaml" "/link:$uia" "/resource:$shader,Glass.ps" "/resource:$src\boxbox.ico,boxbox.ico" "/resource:$src\idiomas\en.txt,en.txt" $voices $refs "$src\Engine.cs" "$src\Lamps.cs" "$src\TestsLamps.cs" "$src\Mouse.cs" "$src\MousePage.cs" "$src\TestsMouse.cs" "$src\Sketch.cs" "$src\Easel.cs" "$src\Artist.cs" "$src\Paint.cs" "$src\Snap.cs" "$src\Library.cs" "$src\Power.cs" "$src\Tune.cs" "$src\Trail.cs" "$src\Cross.cs" "$src\Memory.cs" "$src\Diagnosis.cs" "$src\Forecast.cs" "$src\Mind.cs" "$src\Talk.cs" "$src\English.cs" "$src\Diary.cs" "$src\Market.cs" "$src\Cook.cs" "$src\Ear.cs" "$src\Models.cs" "$src\Local.cs" "$src\Past.cs" "$src\Tasks.cs" "$src\Goals.cs" "$src\Drawer.cs" "$src\Shift.cs" "$src\Papers.cs" "$src\Bill.cs" "$src\BillPage.cs" "$src\Tour.cs" "$src\Showroom.cs" "$src\Ai.cs" "$src\Kit.cs" "$src\Brain.cs" "$src\Sure.cs" "$src\Skills.cs" "$src\Voice.cs" "$src\Keen.cs" "$src\Route.cs" "$src\Agent.cs" "$src\Steps.cs" "$src\StepsPage.cs" "$src\Which.cs" "$src\Topics.cs" "$src\Gaze.cs" "$src\Letters.cs" "$src\Dictate.cs" "$src\Mates.cs" "$src\House.cs" "$src\Wits.cs" "$src\Blame.cs" "$src\Pieces.cs" "$src\Switches.cs" "$src\ControlsPage.cs" "$src\Inquiry.cs" "$src\Hands.cs" "$src\Lesson.cs" "$src\Guide.cs" "$src\Deck.cs" "$src\Film.cs" "$src\Pointer.cs" "$src\Areas.cs" "$src\Before.cs" "$src\Lang.cs" "$src\Motion.cs" "$src\Tabs.cs" "$src\Reach.cs" "$src\Install.cs" "$src\TalkPage.cs" "$src\TalkSide.cs" "$src\AssistPage.cs" "$src\TasksPage.cs" "$src\LocalPage.cs" "$src\Mouth.cs" "$src\Vault.cs" "$src\Qr.cs" "$src\Phones.cs" "$src\Lines.cs" "$src\Whats.cs" "$src\TestsWhats.cs" "$src\TestsLines.cs" "$src\Net.cs" "$src\Away.cs" "$src\Board.cs" "$src\Stream.cs" "$src\Remote.cs" "$src\Sill.cs" "$src\LivePage.cs" "$src\TestsStream.cs" "$src\PhonePage.cs" "$src\Sessions.cs" "$src\TestsSessions.cs" "$src\Mcp.cs" "$src\ConnectPage.cs" "$src\Form.cs" "$src\Gauges.cs" "$src\Warnings.cs" "$src\AlertsPage.cs" "$src\Bench.cs" "$src\Clip.cs" "$src\Hud.cs" "$src\Overlay.cs" "$src\Grip.cs" "$src\Coffee.cs" "$src\Alive.cs" "$src\Legend.cs" "$src\Shield.cs" "$src\Moves.cs" "$src\Repeat.cs" "$src\Term.cs" "$src\TestsTerm.cs" "$src\TestsMoves.cs" "$src\Gifts.cs" "$src\Shops.cs" "$src\GiftsPage.cs" "$src\TestsGifts.cs" "$src\Nvidia.cs" "$src\Graphics.cs" "$src\Dials.cs" "$src\Tailor.cs" "$src\Stage.cs" "$src\Reel.cs" "$src\Glow.cs" "$src\Sound.cs" "$src\Music.cs" "$src\TestsMusic.cs" "$src\Menu.cs" "$src\Art.cs" "$src\Analyst.cs" "$src\Checkup.cs" "$src\Starts.cs" "$src\Charts.cs" "$src\Pages.cs" "$src\Plan.cs" "$src\Sensors.cs" "$src\Adapter.cs" "$src\Cards.cs" "$src\Sommelier.cs" "$src\SommelierPage.cs" "$src\TestsHardware.cs" "$src\Installed.cs" "$src\Elsewhere.cs" "$src\Monitor.cs" "$src\Gpu.cs" "$src\Tests.cs" "$src\TestsTune.cs" "$src\TestsTalk.cs" "$src\TestsEar.cs" "$src\TestsEnglish.cs" "$src\TestsAgent.cs" "$src\TestsSteps.cs" "$src\TestsWork.cs" "$src\TestsLive.cs" "$src\TestsPhone.cs" "$src\TestsNet.cs" "$src\TestsAway.cs" "$src\TestsPapers.cs" "$src\TestsBill.cs" "$src\Glass.cs" "$src\Views.cs" "$src\Face.cs" "$src\App.cs" "$src\Strip.cs" "$src\Host.cs"
$failed = $LASTEXITCODE; Remove-Item $shader, $uia
if ($failed) { throw 'A compilação falhou.' }
