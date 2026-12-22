using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace StudioChroma
{
    /// <summary>Limita o uso de CPU do Roblox Studio (RobloxStudioBeta.exe) a 20% do total do computador.
    /// Mecanismo principal: Job Object com CpuRateControl (limite rígido de 20%, Windows 8+).
    /// Se o Job Object não puder ser atribuído (ex.: processo já pertence a outro job), usa um
    /// governador adaptativo que mede o tempo de CPU e suspende/retoma o processo rapidamente.</summary>
    public static class CpuCap
    {
        public const int MaxPercent = 20;

        private const int JobObjectCpuRateControlInformation = 15;
        private const uint JOB_OBJECT_CPU_RATE_CONTROL_ENABLE = 0x1;
        private const uint JOB_OBJECT_CPU_RATE_CONTROL_HARD_CAP = 0x4;
        private const uint PROCESS_TERMINATE = 0x0001;
        private const uint PROCESS_SET_QUOTA = 0x0100;
        private const uint PROCESS_SET_INFORMATION = 0x0200;
        private const uint PROCESS_SUSPEND_RESUME = 0x0800;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint BELOW_NORMAL_PRIORITY_CLASS = 0x00004000;

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_CPU_RATE_CONTROL_INFORMATION
        {
            public uint ControlFlags;
            public uint CpuRate;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr hJob, int infoClass,
            ref JOBOBJECT_CPU_RATE_CONTROL_INFORMATION info, int length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr h);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetPriorityClass(IntPtr hProcess, uint priorityClass);

        [DllImport("ntdll.dll")]
        private static extern int NtSuspendProcess(IntPtr processHandle);

        [DllImport("ntdll.dll")]
        private static extern int NtResumeProcess(IntPtr processHandle);

        private static readonly object Sync = new object();
        private static readonly Dictionary<int, IntPtr> Jobs = new Dictionary<int, IntPtr>(); // pid -> job handle
        private static readonly Dictionary<int, long> FallbackPids = new Dictionary<int, long>(); // pid -> último carimbo
        private static Thread _governor;
        private static bool _loggedUnavailable;

        /// <summary>Chamado periodicamente (watcher e aplicativo): aplica o limite a todo RobloxStudioBeta vivo.</summary>
        public static void EnforceOnStudioProcesses()
        {
            Process[] procs;
            try { procs = Process.GetProcessesByName("RobloxStudioBeta"); }
            catch { return; }
            HashSet<int> live = new HashSet<int>();
            foreach (Process p in procs)
            {
                try
                {
                    int pid = p.Id;
                    live.Add(pid);
                    bool knownJob, knownFallback;
                    lock (Sync)
                    {
                        knownJob = Jobs.ContainsKey(pid);
                        knownFallback = FallbackPids.ContainsKey(pid);
                    }
                    if (knownJob || knownFallback) continue;
                    Attach(pid);
                }
                catch { }
                finally { p.Dispose(); }
            }

            // Libera jobs de processos que já terminaram.
            List<int> dead = new List<int>();
            lock (Sync)
            {
                foreach (KeyValuePair<int, IntPtr> kv in Jobs)
                    if (!live.Contains(kv.Key)) dead.Add(kv.Key);
            }
            foreach (int pid in dead)
            {
                IntPtr job;
                lock (Sync)
                {
                    if (!Jobs.TryGetValue(pid, out job)) continue;
                    Jobs.Remove(pid);
                }
                try { if (job != IntPtr.Zero) CloseHandle(job); } catch { }
            }
            if (dead.Count > 0)
            {
                lock (Sync)
                    foreach (int pid in dead) FallbackPids.Remove(pid);
            }
        }

        private static void Attach(int pid)
        {
            IntPtr job = IntPtr.Zero;
            IntPtr proc = IntPtr.Zero;
            try
            {
                job = CreateJobObject(IntPtr.Zero, null);
                if (job != IntPtr.Zero)
                {
                    JOBOBJECT_CPU_RATE_CONTROL_INFORMATION info = new JOBOBJECT_CPU_RATE_CONTROL_INFORMATION();
                    info.ControlFlags = JOB_OBJECT_CPU_RATE_CONTROL_ENABLE | JOB_OBJECT_CPU_RATE_CONTROL_HARD_CAP;
                    info.CpuRate = (uint)(MaxPercent * 100); // 2000 = 20,00%
                    if (SetInformationJobObject(job, JobObjectCpuRateControlInformation, ref info,
                            Marshal.SizeOf(typeof(JOBOBJECT_CPU_RATE_CONTROL_INFORMATION))))
                    {
                        proc = OpenProcess(PROCESS_TERMINATE | PROCESS_SET_QUOTA | PROCESS_SET_INFORMATION |
                            PROCESS_SUSPEND_RESUME | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                        if (proc != IntPtr.Zero)
                        {
                            SetPriorityClass(proc, BELOW_NORMAL_PRIORITY_CLASS);
                            if (AssignProcessToJobObject(job, proc))
                            {
                                CloseHandle(proc); proc = IntPtr.Zero;
                                lock (Sync) Jobs[pid] = job;
                                ModRuntime.Log("Limite de CPU de " + MaxPercent + "% aplicado ao Roblox Studio (PID " + pid + ") via Job Object.");
                                job = IntPtr.Zero; // agora pertence a Jobs
                                return;
                            }
                        }
                    }
                }
                int err = Marshal.GetLastWin32Error();
                if (!_loggedUnavailable)
                {
                    _loggedUnavailable = true;
                    ModRuntime.Log("Não foi possível aplicar o Job Object de CPU (código " + err + "); usando o governador adaptativo.");
                }
                lock (Sync)
                {
                    if (!FallbackPids.ContainsKey(pid)) FallbackPids[pid] = 0;
                }
                EnsureGovernor();
            }
            finally
            {
                if (proc != IntPtr.Zero) try { CloseHandle(proc); } catch { }
                if (job != IntPtr.Zero) try { CloseHandle(job); } catch { }
            }
        }

        private static void EnsureGovernor()
        {
            lock (Sync)
            {
                if (_governor != null && _governor.IsAlive) return;
                _governor = new Thread(GovernorLoop);
                _governor.IsBackground = true;
                _governor.Name = "NiceStudio-CpuCap";
                _governor.Start();
            }
        }

        /// <summary>Fallback: mede o consumo em janelas de 100 ms e suspende/retoma o processo
        /// para manter a média abaixo do limite configurado.</summary>
        private static void GovernorLoop()
        {
            int cores = Math.Max(1, Environment.ProcessorCount);
            double quotaMs = 100.0 * cores * (MaxPercent / 100.0);
            Dictionary<int, TimeSpan> lastCpu = new Dictionary<int, TimeSpan>();
            while (true)
            {
                try
                {
                    List<int> pids;
                    lock (Sync)
                    {
                        if (FallbackPids.Count == 0) { _governor = null; return; }
                        pids = new List<int>(FallbackPids.Keys);
                    }
                    List<int> gone = new List<int>();
                    foreach (int pid in pids)
                    {
                        Process p = null;
                        IntPtr hp = IntPtr.Zero;
                        try
                        {
                            p = Process.GetProcessById(pid);
                            if (p.HasExited) { gone.Add(pid); continue; }
                            TimeSpan cpu = p.TotalProcessorTime;
                            TimeSpan prev;
                            if (!lastCpu.TryGetValue(pid, out prev))
                            {
                                lastCpu[pid] = cpu;
                                continue;
                            }
                            double usedMs = (cpu - prev).TotalMilliseconds;
                            lastCpu[pid] = cpu;
                            if (usedMs <= quotaMs || quotaMs <= 0.0) continue;
                            int sleepMs = (int)Math.Min(100.0, (usedMs - quotaMs) / (quotaMs / 100.0));
                            if (sleepMs < 1) sleepMs = 1;
                            hp = OpenProcess(PROCESS_SUSPEND_RESUME | PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                            if (hp == IntPtr.Zero) continue;
                            if (NtSuspendProcess(hp) == 0)
                            {
                                Thread.Sleep(sleepMs);
                                NtResumeProcess(hp);
                            }
                        }
                        catch { gone.Add(pid); }
                        finally
                        {
                            if (hp != IntPtr.Zero) try { CloseHandle(hp); } catch { }
                            if (p != null) p.Dispose();
                        }
                    }
                    foreach (int pid in gone)
                    {
                        lock (Sync) FallbackPids.Remove(pid);
                        lastCpu.Remove(pid);
                    }
                }
                catch { }
                Thread.Sleep(100);
            }
        }

        /// <summary>Resumo legível para relatórios/logs.</summary>
        public static string DescribeActive()
        {
            lock (Sync)
            {
                return "Limite de CPU do Studio: " + MaxPercent + "% (Job Object: " + Jobs.Count + ", governador: " + FallbackPids.Count + ")";
            }
        }
    }
}
