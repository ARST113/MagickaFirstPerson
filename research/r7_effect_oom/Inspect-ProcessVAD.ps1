<#
Read-only VirtualQueryEx address-space survey for a LIVE Windows WOW64 process.
Does not launch/alter/allocate remote memory. 64-bit PowerShell required.
Example: powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Inspect-ProcessVAD.ps1 -TargetProcessId 12345 -Samples 5
Outputs PS objects suitable for Export-Csv. Inspect the process only while its owner authorizes the survey.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidateRange(1,2147483647)][int] $TargetProcessId,
    [ValidateRange(1,120)][int] $Samples = 1,
    [ValidateRange(1,60)][int] $IntervalSeconds = 1
)
$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitProcess) { throw '64-bit PowerShell is required to inspect both low and high WOW64 user VA' }

if (-not ('R7EffectOOMReadOnlyVad' -as [type])) {
    Add-Type -ErrorAction Stop -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class R7EffectOOMReadOnlyVad {
    // MEMORY_BASIC_INFORMATION on 64-bit Windows. Explicit padding is required.
    [StructLayout(LayoutKind.Sequential)]
    public struct MemoryBasicInformation64 {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public UInt32 AllocationProtect;
        public UInt32 Align1;
        public UIntPtr RegionSize;
        public UInt32 State;
        public UInt32 Protect;
        public UInt32 Type;
        public UInt32 Align2;
    }
    [DllImport("kernel32.dll", SetLastError=true)]
    private static extern IntPtr OpenProcess(UInt32 access, bool inheritHandle, UInt32 processId);
    [DllImport("kernel32.dll", SetLastError=true)]
    private static extern bool CloseHandle(IntPtr process);
    [DllImport("kernel32.dll", SetLastError=true, EntryPoint="VirtualQueryEx")]
    private static extern UIntPtr VirtualQueryEx(IntPtr process, IntPtr baseAddress,
        out MemoryBasicInformation64 buffer, UIntPtr bufferLength);

    public sealed class Snapshot {
        public long scanned_regions;
        public long low_2g_free_bytes;
        public long high_2g_free_bytes;
        public long largest_low_free_bytes;
        public long largest_high_free_bytes;
        public string largest_low_free_start_hex;
        public string largest_high_free_start_hex;
        public long total_committed_bytes_below_4g;
        public long committed_high_2g_bytes;
        public long total_reserved_bytes_below_4g;
        public long committed_private_bytes_below_4g;
        public long committed_image_bytes_below_4g;
        public long committed_mapped_bytes_below_4g;
        public string highest_committed_end_hex;
    }
    private static void MeasureFree(Snapshot snapshot, ulong a, ulong b, bool high) {
        if (b <= a) return;
        long length = (long)(b - a);
        if (high) {
            snapshot.high_2g_free_bytes += length;
            if (length > snapshot.largest_high_free_bytes) {
                snapshot.largest_high_free_bytes = length;
                snapshot.largest_high_free_start_hex = "0x" + a.ToString("X8");
            }
        } else {
            snapshot.low_2g_free_bytes += length;
            if (length > snapshot.largest_low_free_bytes) {
                snapshot.largest_low_free_bytes = length;
                snapshot.largest_low_free_start_hex = "0x" + a.ToString("X8");
            }
        }
    }
    public static Snapshot Scan(int pid) {
        // PROCESS_QUERY_INFORMATION only, no VM_WRITE/VM_OPERATION/VM_READ permission.
        IntPtr process = OpenProcess(0x0400, false, (UInt32)pid);
        if (process == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "OpenProcess(PROCESS_QUERY_INFORMATION) failed");
        try {
            const ulong twoG = 0x80000000UL;
            const ulong fourG = 0x100000000UL;
            var result = new Snapshot();
            result.highest_committed_end_hex = "0x00000000";
            ulong address = 0;
            ulong highest = 0;
            UIntPtr structSize = new UIntPtr((ulong)Marshal.SizeOf(typeof(MemoryBasicInformation64)));
            if (structSize.ToUInt64() != 48UL) throw new InvalidOperationException("Unexpected MEMORY_BASIC_INFORMATION64 layout");
            while (address < fourG) {
                MemoryBasicInformation64 info;
                ulong written = VirtualQueryEx(process, new IntPtr((long)address), out info, structSize).ToUInt64();
                if (written == 0) throw new Win32Exception(Marshal.GetLastWin32Error(),
                    "VirtualQueryEx failed at 0x" + address.ToString("X8"));
                ulong start = unchecked((ulong)info.BaseAddress.ToInt64());
                ulong size = info.RegionSize.ToUInt64();
                if (size == 0 || start > fourG || size > ulong.MaxValue - start)
                    throw new InvalidOperationException("Invalid VirtualQueryEx region");
                ulong end = Math.Min(start + size, fourG);
                if (end <= address) throw new InvalidOperationException("Non-increasing VirtualQueryEx address");
                start = Math.Max(address, start);
                long span = (long)(end - start);
                result.scanned_regions++;
                switch (info.State) {
                    case 0x10000: // MEM_FREE
                        MeasureFree(result, start, Math.Min(end, twoG), false);
                        MeasureFree(result, Math.Max(start, twoG), end, true);
                        break;
                    case 0x2000: // MEM_RESERVE
                        result.total_reserved_bytes_below_4g += span;
                        break;
                    case 0x1000: // MEM_COMMIT
                        result.total_committed_bytes_below_4g += span;
                        if (end > twoG) result.committed_high_2g_bytes += (long)(end - Math.Max(start, twoG));
                        if (info.Type == 0x20000) result.committed_private_bytes_below_4g += span; // MEM_PRIVATE
                        if (info.Type == 0x1000000) result.committed_image_bytes_below_4g += span; // MEM_IMAGE
                        if (info.Type == 0x40000) result.committed_mapped_bytes_below_4g += span; // MEM_MAPPED
                        if (end > highest) highest = end;
                        break;
                }
                address = end;
            }
            result.highest_committed_end_hex = "0x" + highest.ToString("X8");
            return result;
        } finally { CloseHandle(process); }
    }
}
'@
}

for ($i=0; $i -lt $Samples; $i++) {
    $time = [DateTime]::UtcNow.ToString('o')
    $r = [R7EffectOOMReadOnlyVad]::Scan($TargetProcessId)
    $p = Get-Process -Id $TargetProcessId -ErrorAction Stop
    $p.Refresh()
    [pscustomobject]@{
        utc = $time
        pid = $TargetProcessId
        virtual_bytes = $p.VirtualMemorySize64
        private_bytes = $p.PrivateMemorySize64
        working_set_bytes = $p.WorkingSet64
        scanned_regions = $r.scanned_regions
        low_2g_free_bytes = $r.low_2g_free_bytes
        high_2g_free_bytes = $r.high_2g_free_bytes
        largest_low_free_bytes = $r.largest_low_free_bytes
        largest_high_free_bytes = $r.largest_high_free_bytes
        largest_low_free_start_hex = $r.largest_low_free_start_hex
        largest_high_free_start_hex = $r.largest_high_free_start_hex
        total_committed_bytes_below_4g = $r.total_committed_bytes_below_4g
        total_reserved_bytes_below_4g = $r.total_reserved_bytes_below_4g
        committed_private_bytes_below_4g = $r.committed_private_bytes_below_4g
        committed_image_bytes_below_4g = $r.committed_image_bytes_below_4g
        committed_mapped_bytes_below_4g = $r.committed_mapped_bytes_below_4g
        committed_high_2g_bytes = $r.committed_high_2g_bytes
        highest_committed_end_hex = $r.highest_committed_end_hex
    }
    if ($i + 1 -lt $Samples) { Start-Sleep -Seconds $IntervalSeconds }
}
