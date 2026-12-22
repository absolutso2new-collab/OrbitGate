using System;
using System.Diagnostics;

namespace AntigravityGateway.Services
{
	public static class SupportReminderPolicy
	{
		public const string SupportUrl = "https://boosty.to/codomagia/donate";

		public const int Initial = 0;

		public const int Final = 1;

		public const int Completed = 2;

		public static readonly TimeSpan ReminderDelay = TimeSpan.FromDays(7.0);

		public static bool CheckIfDue(ProxyConfig config, DateTime nowUtc, out bool configChanged)
		{
			configChanged = false;
			if (config == null)
			{
				return false;
			}
			if (config.support_reminder_stage >= 2)
			{
				return false;
			}
			if (config.first_run_utc_ticks <= 0)
			{
				config.first_run_utc_ticks = nowUtc.Ticks;
				config.next_support_reminder_utc_ticks = nowUtc.Add(ReminderDelay).Ticks;
				config.support_reminder_stage = 0;
				configChanged = true;
				return false;
			}
			if (config.next_support_reminder_utc_ticks <= 0)
			{
				config.next_support_reminder_utc_ticks = new DateTime(config.first_run_utc_ticks, DateTimeKind.Utc).Add(ReminderDelay).Ticks;
				configChanged = true;
			}
			return nowUtc.Ticks >= config.next_support_reminder_utc_ticks;
		}

		public static void RecordAnswer(ProxyConfig config, SupportReminderAnswer answer, DateTime nowUtc)
		{
			if (config != null)
			{
				bool flag = config.support_reminder_stage == 1;
				if (answer == SupportReminderAnswer.Support || answer == SupportReminderAnswer.AlreadySupported || flag)
				{
					config.support_reminder_stage = 2;
					config.next_support_reminder_utc_ticks = 0L;
				}
				else
				{
					config.support_reminder_stage = 1;
					config.next_support_reminder_utc_ticks = nowUtc.Add(ReminderDelay).Ticks;
				}
				config.Save();
			}
		}

		public static void OpenSupportUrl()
		{
			try
			{
				Process.Start("explorer.exe", "https://boosty.to/codomagia/donate");
				return;
			}
			catch
			{
			}
			try
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = "https://boosty.to/codomagia/donate",
					UseShellExecute = true
				});
			}
			catch
			{
			}
		}
	}
}
