using System;

namespace ModFolderLauncher.Core;

public static class RamLimits
{
	public const int MinimumGb = 2;

	public const int DefaultGb = 8;

	public const int AbsoluteMaximumGb = 512;

	public static int MaximumGb(int totalPhysicalGb)
	{
		if (totalPhysicalGb <= 0)
		{
			return 64;
		}
		return Math.Clamp(totalPhysicalGb - 4, 2, 512);
	}

	public static int Clamp(int ramGb, int totalPhysicalGb)
	{
		return Math.Clamp(ramGb, 2, MaximumGb(totalPhysicalGb));
	}

	public static bool ExceedsComfort(int ramGb, int totalPhysicalGb)
	{
		if (totalPhysicalGb > 0)
		{
			return (double)ramGb > (double)totalPhysicalGb * 0.75;
		}
		return false;
	}

	public static int GigabytesFromBytes(ulong bytes)
	{
		double num = (double)bytes / 1024.0 / 1024.0 / 1024.0;
		if (double.IsNaN(num) || num >= 2147483647.0)
		{
			return int.MaxValue;
		}
		return (int)Math.Round(num, MidpointRounding.AwayFromZero);
	}
}
