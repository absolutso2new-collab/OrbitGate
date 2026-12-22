using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using AntigravityGateway.Models;

namespace AntigravityGateway.Services
{
	public class ProxyConfig
	{
		public string proxy_url { get; set; } = "http://127.0.0.1:10809";


		public string last_custom_proxy_url { get; set; } = "";


		public string custom_exe_path { get; set; } = "";

		public string custom_gemini_exe_path { get; set; } = "";


		public long first_run_utc_ticks { get; set; }

		public long next_support_reminder_utc_ticks { get; set; }

		public int support_reminder_stage { get; set; }

		public string theme { get; set; } = "amoled";

		private static string GetConfigPath()
		{
			return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "proxy_config.json");
		}

		public static ProxyConfig Load()
		{
			string configPath = GetConfigPath();
			if (File.Exists(configPath))
			{
				try
				{
					string input = File.ReadAllText(configPath);
					ProxyConfig proxyConfig = new JavaScriptSerializer().Deserialize<ProxyConfig>(input);
					if (proxyConfig != null && !string.IsNullOrWhiteSpace(proxyConfig.proxy_url))
					{
						proxyConfig.RememberCustomProxy();
						return proxyConfig;
					}
				}
				catch
				{
				}
			}
			return new ProxyConfig();
		}

		private void RememberCustomProxy()
		{
			ProxyInfo proxyInfo = ProxyParser.Parse(proxy_url);
			if (proxyInfo.IsValid && !proxyInfo.IsDirect)
			{
				string canonical = proxyInfo.ToCanonicalString();
				if (!NetworkTester.CommonPresets.Any((ProxyPreset p) => string.Equals(p.Url, canonical, StringComparison.OrdinalIgnoreCase)))
				{
					last_custom_proxy_url = canonical;
				}
			}
		}

		public void Save()
		{
			RememberCustomProxy();
			string configPath = GetConfigPath();
			try
			{
				string contents = new JavaScriptSerializer().Serialize(this);
				File.WriteAllText(configPath, contents);
			}
			catch
			{
			}
		}
	}
}
