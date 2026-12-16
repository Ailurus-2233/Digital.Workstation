using DigitalWorkstation.Clash.Resources;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DigitalWorkstation.Clash.Services;

/// <summary>只管理本次启动的内核。Windows 宿主意外退出时，由系统关闭作业并回收子进程。</summary>
internal sealed class MihomoProcess : IDisposable
{
    private readonly SafeFileHandle? job;
    internal Process Child { get; }

    internal MihomoProcess(ProcessStartInfo start)
    {
        if (OperatingSystem.IsWindows()) job = CreateLifetimeJob();
        try
        {
            Child = Process.Start(start) ?? throw new IOException(ClashResources.StartFailed);
            if (job != null && !AssignProcessToJobObject(job, Child.SafeHandle))
            {
                var error = new Win32Exception();
                if (Child.HasExited) return;
                try { Stop(Child); }
                finally { Child.Dispose(); }
                throw error;
            }
        }
        catch
        {
            job?.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        try
        {
            job?.Dispose();
            if (job == null || !Child.WaitForExit(500)) Stop(Child);
        }
        finally { Child.Dispose(); }
    }

    private static void Stop(Process child)
    {
        if (child.HasExited) return;
        try { child.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) when (child.HasExited) { return; }
        if (!child.WaitForExit(2000)) throw new TimeoutException("mihomo did not exit.");
    }

    private static SafeFileHandle CreateLifetimeJob()
    {
        const int extendedLimitInformation = 9;
        const uint killOnJobClose = 0x2000;
        var handle = CreateJobObjectW(IntPtr.Zero, IntPtr.Zero);
        if (handle.IsInvalid) throw new Win32Exception();
        var limits = new ExtendedLimits { LimitFlags = killOnJobClose };
        if (SetInformationJobObject(handle, extendedLimitInformation, ref limits, Marshal.SizeOf<ExtendedLimits>()))
            return handle;
        var error = new Win32Exception();
        handle.Dispose();
        throw error;
    }

    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION，保留原生结构的指针宽度与对齐。
    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimits
    {
        public long ProcessTime, JobTime;
        public uint LimitFlags;
        public nuint MinWorkingSet, MaxWorkingSet;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass, SchedulingClass;
        public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
        public nuint ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    private static extern SafeFileHandle CreateJobObjectW(IntPtr attributes, IntPtr name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int infoClass, ref ExtendedLimits limits, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);
}
