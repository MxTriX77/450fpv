# The weak-PC profiles of tools/bench_farmland.ps1 (r2-weak-pc 1.19, D-179), dot-sourced by it. Functions only: nothing runs here.
# S1 is this machine as it is. W1 holds the player to 4 logical processors on 4 cores (0x55), on the discrete GPU. W2 is the
# built-in GPU with every processor. W3 is 4 cores with 8 threads (0xFF) on the built-in GPU. All of it is per process: no
# Windows setting changes.

if (-not ("BenchNative" -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

public static class BenchNative
{
    // Windows' own list of the graphics adapters (dxcore.h), which says which one is built in. It creates no device.
    [ComImport, Guid("78ee5945-c36e-4b13-a669-005dd11c0f06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFactory { void CreateAdapterList(uint count, in Guid attribute, in Guid iid, out IList list); }

    [ComImport, Guid("526c7776-40e9-459b-b711-f32ad76dfc28"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IList { void GetAdapter(uint index, in Guid iid, out IAdapter adapter); [PreserveSig] uint GetAdapterCount(); }

    [ComImport, Guid("f0db4c7f-fe5a-42a2-bd62-f2a6cf6fc83e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAdapter
    {
        [PreserveSig] byte IsValid();
        [PreserveSig] byte IsAttributeSupported(in Guid attribute);
        [PreserveSig] byte IsPropertySupported(uint property);
        void GetProperty(uint property, nuint size, [Out, MarshalAs(UnmanagedType.LPArray)] byte[] data);
        void GetPropertySize(uint property, out nuint size);
    }

    [DllImport("dxcore.dll", PreserveSig = false)]
    static extern void DXCoreCreateAdapterFactory(in Guid iid, out IFactory factory);

    static byte[] Property(IAdapter a, uint property)
    {
        a.GetPropertySize(property, out nuint size);
        var data = new byte[(int)size];
        a.GetProperty(property, size, data);
        return data;
    }

    /// <summary>The hardware adapters: each one's name, and whether it is built in.</summary>
    public static List<KeyValuePair<string, bool>> Adapters()
    {
        const uint DriverDescription = 2, IsHardware = 11, IsIntegrated = 12;
        var d3d11Graphics = new Guid("8c47866b-7583-450d-f0f0-6bada895af4b");
        DXCoreCreateAdapterFactory(typeof(IFactory).GUID, out IFactory factory);
        factory.CreateAdapterList(1, d3d11Graphics, typeof(IList).GUID, out IList list);
        var found = new List<KeyValuePair<string, bool>>();
        for (uint i = 0; i < list.GetAdapterCount(); i++)
        {
            list.GetAdapter(i, typeof(IAdapter).GUID, out IAdapter a);
            if (Property(a, IsHardware)[0] == 0) continue; // Microsoft's software renderer
            found.Add(new KeyValuePair<string, bool>(Encoding.UTF8.GetString(Property(a, DriverDescription)).TrimEnd('\0'), Property(a, IsIntegrated)[0] != 0));
        }
        return found;
    }

    [DllImport("kernel32.dll")] static extern IntPtr OpenThread(uint access, bool inherit, uint id);
    [DllImport("kernel32.dll")] static extern int GetThreadDescription(IntPtr thread, out IntPtr name);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);

    /// <summary>The names of a process's threads, those that have one.</summary>
    public static List<string> ThreadNames(int pid)
    {
        const uint ThreadQueryLimitedInformation = 0x0800;
        var names = new List<string>();
        using (Process p = Process.GetProcessById(pid))
            foreach (ProcessThread t in p.Threads)
            {
                IntPtr handle = OpenThread(ThreadQueryLimitedInformation, false, (uint)t.Id);
                if (handle == IntPtr.Zero) continue; // it has ended
                if (GetThreadDescription(handle, out IntPtr text) >= 0)
                {
                    string name = Marshal.PtrToStringUni(text);
                    LocalFree(text);
                    if (!string.IsNullOrEmpty(name)) names.Add(name);
                }
                CloseHandle(handle);
            }
        return names;
    }
}
'@
}

function Format-Mask([long]$Mask) { "0x{0:X2}" -f $Mask }

# A profile's settings. Mask 0 leaves the processors alone, Workers 0 leaves Unity's job workers alone; Gpu "" takes the GPU the
# player picks, unchecked. Workers is what Unity would start on a machine with that many processors: one fewer (assumed; the count
# S1 prints on all of this machine's processors checks it).
function Get-BenchProfile([string]$Name, [long]$Affinity = 0) {
    $x = switch ($Name) {
        "S1" { @{ Mask = 0L; Gpu = "" } }
        "W1" { @{ Mask = 0x55L; Gpu = "discrete" } }
        "W2" { @{ Mask = 0L; Gpu = "built-in" } }
        "W3" { @{ Mask = 0xFFL; Gpu = "built-in" } }
        default { throw "no profile $Name" }
    }
    if ($Affinity) {
        if (-not $x.Mask) { throw "-Affinity goes with W1 or W3: $Name keeps every processor" }
        $x.Mask = $Affinity
    }
    $processors = [Numerics.BitOperations]::PopCount([uint64]$x.Mask)
    [pscustomobject]@{ Name = $Name; Mask = $x.Mask; Gpu = $x.Gpu; Processors = $processors; Workers = $(if ($x.Mask) { [math]::Max(1, $processors - 1) } else { 0 }) }
}

# Copies the player's build folder to $To and sets job-worker-count in the copy's boot.config; gives the copy's exe. The build
# itself is only read.
function Copy-BenchPlayer([string]$Exe, [string]$To, [int]$Workers) {
    Copy-Item -LiteralPath (Split-Path $Exe) -Destination $To -Recurse
    $copy = Join-Path $To (Split-Path $Exe -Leaf)
    $boot = Join-Path $To "$([IO.Path]::GetFileNameWithoutExtension($Exe))_Data\boot.config"
    $lines = @(Get-Content -LiteralPath $boot | Where-Object { $_ -and $_ -notmatch '^job-worker-count=' }) + "job-worker-count=$Workers"
    [IO.File]::WriteAllText($boot, ($lines -join "`n") + "`n")
    $copy
}

# Removes the copy. The player's crash handler can hold its own exe for a moment after the player has gone.
function Remove-BenchPlayer([string]$Folder) {
    for ($i = 0; $i -lt 20 -and (Test-Path -LiteralPath $Folder); $i++) {
        if ($i) { Start-Sleep -Milliseconds 500 }
        Remove-Item -LiteralPath $Folder -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path -LiteralPath $Folder) { Write-Host "NOT REMOVED: the player's copy $Folder" -ForegroundColor Red }
}

# What the player says of itself as it starts, from its log's first lines ("" where it says nothing).
function Read-PlayerLog([string]$Log) {
    $text = @(Get-Content -LiteralPath $Log -TotalCount 400 -ErrorAction SilentlyContinue) -join "`n"
    $first = { param($pattern) if ($text -match $pattern) { $Matches[1] } else { "" } }
    [pscustomobject]@{
        Adapter = & $first '(?m)^\s+Renderer:\s+(.+?)(?: \(ID=0x[0-9a-fA-F]+\))?\s*\n\s+Vendor:' # with the next line, so never half a name
        Api = & $first '(?m)^\s+Version:\s+(Direct3D .+?)\s*$'
        Processors = & $first 'Processor Count: (\d+)'
        Workers = & $first 'Creating JobQueue using job-worker-count value (\d+)'
    }
}

# Unity's job worker threads in the process, by their names (Job.Worker 0, 1, ...); its background workers are not counted.
function Get-JobWorkerThreads([int]$ProcessId) { @([BenchNative]::ThreadNames($ProcessId) | Where-Object { $_ -match '^Job\W*Worker' }).Count }

# Starts the player under the profile and gives its process (null when it never ran on the profile's GPU) and what was tried.
# - The mask is this script's own while the player starts, so the player has it from birth: Windows hands it to a child process.
# - The built-in GPU's index is the player's own to say. Its exe asks the drivers for the fast GPU (NvOptimusEnablement), which can
#   reorder the adapters it sees, so another program's list does not give its indices. Each index below the number of adapters is
#   tried until the player's log names the built-in one; one past the list would raise the player's error dialog.
function Start-BenchPlayer([string]$Exe, [string[]]$PlayerArgs, $Bench, $Adapters, [string]$Log, [int]$WaitS = 60) {
    if ($Bench.Name -eq "S1") { return [pscustomobject]@{ Process = (Start-Process -FilePath $Exe -ArgumentList $PlayerArgs -PassThru); Tried = @() } }
    $builtIn = @($Adapters | Where-Object Value | ForEach-Object Key)
    $wantBuiltIn = $Bench.Gpu -eq "built-in"
    $tried = @()
    $me = [Diagnostics.Process]::GetCurrentProcess()
    foreach ($n in $(if ($wantBuiltIn) { 0..(@($Adapters).Count - 1) } else { -1 })) {
        $line = if ($wantBuiltIn) { $PlayerArgs + @("-force-device-index", "$n") } else { $PlayerArgs }
        Remove-Item -LiteralPath $Log -ErrorAction SilentlyContinue
        $p = $null; $right = $false; $was = $me.ProcessorAffinity
        try {
            if ($Bench.Mask) { $me.ProcessorAffinity = [IntPtr]$Bench.Mask }
            try { $p = Start-Process -FilePath $Exe -ArgumentList $line -PassThru } finally { $me.ProcessorAffinity = $was }
            $until = (Get-Date).AddSeconds($WaitS)
            while (-not ($adapter = (Read-PlayerLog $Log).Adapter) -and -not $p.HasExited -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 200 }
            $tried += "$(if ($wantBuiltIn) { "index $n" } else { 'its own choice' }): $(if ($adapter) { $adapter } else { 'no adapter in its log' })"
            $right = $adapter -and ($builtIn -contains $adapter) -eq $wantBuiltIn
            if ($right) { return [pscustomobject]@{ Process = $p; Tried = $tried } }
        } finally {
            if (-not $right -and $p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force; $p.WaitForExit(10000) | Out-Null }
        }
    }
    [pscustomobject]@{ Process = $null; Tried = $tried }
}
