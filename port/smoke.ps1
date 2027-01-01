# Exercise the compiled Windows controls on an isolated fixture.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'CI only' }
$env:LOCALAPPDATA = Join-Path $env:RUNNER_TEMP 'LanternSmokeProfile'
New-Item -ItemType Directory -Force -Path (Join-Path $env:LOCALAPPDATA 'LanternBlood')
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class GalleryWindow {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr hwnd,int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,StringBuilder lp);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
    public static IntPtr FindGallery() { return FindWindow("LanternBlood",null); }
    public static string Status(IntPtr window){
        var b=new StringBuilder(500);
        SendMessage(GetDlgItem(window,111),13,(IntPtr)500,b);
        return b.ToString();
    }
}
'@
$dir = Join-Path $env:RUNNER_TEMP 'Gallery'
$prefs = Join-Path $env:LOCALAPPDATA 'LanternBlood\folder.txt'
[IO.File]::WriteAllText($prefs,$dir)
$app = Start-Process -FilePath '.\LanternBlood.exe' -PassThru
try {
    for ($i=0; $i -lt 100; $i++) {
        if ($app.HasExited) { throw "Early exit $($app.ExitCode)" }
        $window = [GalleryWindow]::FindGallery()
        if ($window -ne [IntPtr]::Zero) {
            $status = [GalleryWindow]::Status($window)
            if ($status -like '1 of 1 files*') { break }
        }
        Start-Sleep -Milliseconds 150
    }
    if ($status -notlike '1 of 1 files*') { throw "Gallery did not start: hwnd=$window status=$status process=$($app.MainWindowTitle)" }
    Write-Output $status
    [void][GalleryWindow]::PostMessage($window,16,[IntPtr]::Zero,[IntPtr]::Zero)
    if (!$app.WaitForExit(5000) -or $app.ExitCode -ne 0) { throw 'Window did not close normally' }
} finally {
    if (!$app.HasExited) { Stop-Process -Id $app.Id }
}
