using System;
using System.Runtime.InteropServices;

namespace AntigravityGateway.Services
{
	public static class MemoryTrimmer
	{
		[DllImport("kernel32.dll")]
		private static extern IntPtr GetCurrentProcess();

		[DllImport("psapi.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool EmptyWorkingSet(IntPtr process);

		public static bool TryTrimCurrentProcess()
		{
			try
			{
				return EmptyWorkingSet(GetCurrentProcess());
			}
			catch (DllNotFoundException)
			{
				return false;
			}
			catch (EntryPointNotFoundException)
			{
				return false;
			}
		}
	}
}
