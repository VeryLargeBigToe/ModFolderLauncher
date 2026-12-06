using System;
using System.IO;
using System.Runtime.InteropServices;
using ModFolderLauncher.Core;

namespace ModFolderLauncher;

internal static class PhysicalMemory
{
	public static int TotalGigabytes()
	{
		try
		{
			if (OperatingSystem.IsWindows())
			{
				return WindowsTotal();
			}
			if (OperatingSystem.IsMacOS())
			{
				return MacTotal();
			}
			return LinuxTotal();
		}
		catch (DllNotFoundException)
		{
			return 0;
		}
		catch (EntryPointNotFoundException)
		{
			return 0;
		}
		catch (IOException)
		{
			return 0;
		}
	}

	private static int WindowsTotal()
	{
		MemoryStatusEx status = default;
		status.dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>();
		if (!GlobalMemoryStatusEx(ref status) || status.ullTotalPhys == 0)
		{
			return 0;
		}
		return RamLimits.GigabytesFromBytes(status.ullTotalPhys);
	}

	private static int MacTotal()
	{
		nint size = sizeof(long);
		if (sysctlbyname("hw.memsize", out long mem, ref size, IntPtr.Zero, 0) == 0 && mem > 0)
		{
			return RamLimits.GigabytesFromBytes((ulong)mem);
		}
		return 0;
	}

	private static int LinuxTotal()
	{
		foreach (string line in File.ReadLines("/proc/meminfo"))
		{
			if (!line.StartsWith("MemTotal:", StringComparison.Ordinal))
			{
				continue;
			}
			string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length >= 2 && long.TryParse(parts[1], out long kb) && kb > 0)
			{
				return RamLimits.GigabytesFromBytes((ulong)kb * 1024UL);
			}
		}
		return 0;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	private struct MemoryStatusEx
	{
		public uint dwLength;
		public uint dwMemoryLoad;
		public ulong ullTotalPhys;
		public ulong ullAvailPhys;
		public ulong ullTotalPageFile;
		public ulong ullAvailPageFile;
		public ulong ullTotalVirtual;
		public ulong ullAvailVirtual;
		public ulong ullAvailExtendedVirtual;
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

	[DllImport("libc", SetLastError = true)]
	private static extern int sysctlbyname(string name, out long oldp, ref nint oldlenp, IntPtr newp, nint newlen);
}
