using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AntigravityGateway.Models;
using Microsoft.Win32;

namespace AntigravityGateway.Services
{
	public static class AntigravityService
	{
		public static string GetAntigravityExePath()
		{
			try
			{
				ProxyConfig proxyConfig = ProxyConfig.Load();
				if (!string.IsNullOrWhiteSpace(proxyConfig.custom_exe_path) && File.Exists(proxyConfig.custom_exe_path))
				{
					return proxyConfig.custom_exe_path;
				}
			}
			catch
			{
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs\\Antigravity\\Antigravity.exe");
		}

		public static string GetLanguageServerExePath()
		{
			string antigravityExePath = GetAntigravityExePath();
			if (File.Exists(antigravityExePath))
			{
				string text = Path.Combine(Path.GetDirectoryName(antigravityExePath), "resources\\bin\\language_server.exe");
				if (File.Exists(text))
				{
					return text;
				}
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs\\Antigravity\\resources\\bin\\language_server.exe");
		}

		public static string GetAntigravityFolder()
		{
			string antigravityExePath = GetAntigravityExePath();
			if (File.Exists(antigravityExePath))
			{
				return Path.GetDirectoryName(antigravityExePath);
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs\\Antigravity");
		}

		public static bool IsAntigravityInstalled()
		{
			return File.Exists(GetAntigravityExePath());
		}

		public static bool IsAntigravityRunning()
		{
			if (Process.GetProcessesByName("Antigravity").Length == 0)
			{
				return Process.GetProcessesByName("language_server").Length != 0;
			}
			return true;
		}

		public static void KillAntigravityProcesses()
		{
			string[] array = new string[2] { "Antigravity", "language_server" };
			for (int i = 0; i < array.Length; i++)
			{
				Process[] processesByName = Process.GetProcessesByName(array[i]);
				foreach (Process process in processesByName)
				{
					try
					{
						process.Kill();
						process.WaitForExit(1000);
					}
					catch
					{
					}
				}
			}
		}

		public static bool LaunchAntigravity(string proxyUrl)
		{
			string antigravityExePath = GetAntigravityExePath();
			if (!File.Exists(antigravityExePath))
			{
				throw new FileNotFoundException("Файл Antigravity не найден по пути:\n" + antigravityExePath);
			}
			ProxyInfo parsed = ProxyParser.Parse(proxyUrl);
			if (!parsed.IsValid || parsed.IsDirect)
			{
				throw new ArgumentException("Укажите прокси! Прямое подключение запрещено для защиты вашего IP.");
			}
			if (!LocalRelayService.Instance.Start(proxyUrl))
			{
				throw new InvalidOperationException("Не удалось запустить локальный релей.");
			}
			string text = $"http://127.0.0.1:{LocalRelayService.Instance.CurrentPort}";
			string text2 = $"http://127.0.0.1:{ProxyBridge.Instance.CurrentPort}";
			ProcessStartInfo processStartInfo = new ProcessStartInfo
			{
				FileName = antigravityExePath,
				UseShellExecute = false,
				Arguments = "--proxy-server=\"" + text2 + "\" --proxy-bypass-list=\"<local>;localhost;127.0.0.1;::1\" " + HardenedChromiumFlags + " --cloud_code_endpoint=\"" + text + "\""
			};
			processStartInfo.EnvironmentVariables["CLOUD_CODE_URL"] = text;
			processStartInfo.EnvironmentVariables["AG_LS_PROXY"] = text2;
			ApplyPrivacyEnvironment(processStartInfo, text2);
			Process.Start(processStartInfo);
			return true;
		}

		public static bool IsLanguageServerPatched()
		{
			string languageServerExePath = GetLanguageServerExePath();
			if (!File.Exists(languageServerExePath))
			{
				return false;
			}
			try
			{
				byte[] bytes = Encoding.ASCII.GetBytes("AG_LS_PROXY");
				return IndexOfSequence(File.ReadAllBytes(languageServerExePath), bytes) >= 0;
			}
			catch
			{
				return false;
			}
		}

		public static bool RestoreLanguageServerBinary(out string message)
		{
			string languageServerExePath = GetLanguageServerExePath();
			if (!File.Exists(languageServerExePath))
			{
				message = "Файл language_server.exe не найден.";
				return false;
			}
			if (IsAntigravityRunning())
			{
				message = "Antigravity запущен! Закройте программу перед восстановлением.";
				return false;
			}
			try
			{
				byte[] bytes = Encoding.ASCII.GetBytes("AG_LS_PROXY");
				byte[] bytes2 = Encoding.ASCII.GetBytes("https_proxy");
				byte[] array = File.ReadAllBytes(languageServerExePath);
				int num = 0;
				int startIndex = 0;
				while ((startIndex = IndexOfSequence(array, bytes, startIndex)) >= 0)
				{
					Buffer.BlockCopy(bytes2, 0, array, startIndex, bytes2.Length);
					num++;
					startIndex += bytes.Length;
				}
				if (num > 0)
				{
					string text = languageServerExePath + ".confeden.bak";
					if (!File.Exists(text))
					{
						File.Copy(languageServerExePath, text);
					}
					File.WriteAllBytes(languageServerExePath, array);
					message = $"Успешно восстановлено вхождений: {num}. Файл вернулся к заводскому состоянию!";
					return true;
				}
				message = "Файл уже находится в оригинальном заводском состоянии!";
				return true;
			}
			catch (Exception ex)
			{
				message = "Ошибка восстановления: " + ex.Message;
				return false;
			}
		}

		private const string UserEnvKey = @"Environment";

		private const string WinInetKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

		private const string HardenedChromiumFlags = "--host-resolver-rules=\"MAP * ~NOTFOUND , EXCLUDE 127.0.0.1\" --disable-quic --disable-features=DnsOverHttps,WebRtcHideLocalIpsWithMdns,Ipv6Probing --force-webrtc-ip-handling-policy=disable_non_proxied_udp --webrtc-ip-handling-policy=disable_non_proxied_udp --lang=en-US --accept-lang=en-US,en --disable-breakpad --disable-crash-reporter --no-pings";

		private static bool _gatewayEnvActive;

		private static bool _pacManaged;

		private static int _watchdogRunning;

		private static long _lastKillSwitchTicks;

		[DllImport("wininet.dll", SetLastError = true)]
		private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

		private static void NotifyWinInetProxyChanged()
		{
			try
			{
				InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0);
				InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0);
			}
			catch
			{
			}
		}

		public static void EnableGeminiPac(int relayPort)
		{
			try
			{
				string pacUrl = $"http://127.0.0.1:{relayPort}/gemini.pac?t={DateTime.UtcNow.Ticks}";
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(WinInetKey, writable: true))
				{
					if (key != null)
					{
						key.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);
						key.SetValue("AutoConfigURL", pacUrl, RegistryValueKind.String);
						_pacManaged = true;
					}
				}
				NotifyWinInetProxyChanged();
				LocalRelayService.Instance.Log("[Gemini] Включён изолированный PAC-маршрут только для Google/Gemini (Steam и остальные сайты напрямую): " + pacUrl);
			}
			catch (Exception ex)
			{
				LocalRelayService.Instance.Log("[Gemini] Ошибка настройки PAC: " + ex.Message);
			}
		}

		public static void DisableGeminiPacIfManaged()
		{
			try
			{
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(WinInetKey, writable: true))
				{
					if (key != null)
					{
						string current = key.GetValue("AutoConfigURL") as string;
						if (_pacManaged || (!string.IsNullOrEmpty(current) && current.Contains("/gemini.pac")))
						{
							key.DeleteValue("AutoConfigURL", throwOnMissingValue: false);
							_pacManaged = false;
							NotifyWinInetProxyChanged();
							LocalRelayService.Instance.Log("[Gemini] PAC-маршрут очищен.");
						}
					}
				}
			}
			catch
			{
			}
		}

		public static event Action<string> OnKillSwitchTriggered;

		static AntigravityService()
		{
			ProxyBridge.Instance.OnUpstreamFailure += TriggerKillSwitch;
		}

		public static void TriggerKillSwitch(string reason)
		{
			long now = DateTime.UtcNow.Ticks;
			long prev = Interlocked.Exchange(ref _lastKillSwitchTicks, now);
			if (now - prev < TimeSpan.FromSeconds(3).Ticks)
			{
				return;
			}
			bool geminiWasRunning = IsGeminiRunning();
			if (geminiWasRunning)
			{
				KillGeminiProcesses();
			}
			DisableGeminiPacIfManaged();
			LocalRelayService.Instance.Log("[KILL-SWITCH] ⛔ Обрыв/отказ прокси (" + reason + ")" + (geminiWasRunning ? " -> Gemini экстренно закрыт!" : ""));
			if (geminiWasRunning)
			{
				try
				{
					OnKillSwitchTriggered?.Invoke(reason);
				}
				catch
				{
				}
			}
		}

		private static void StartGeminiWatchdogIfNeeded()
		{
			if (Interlocked.CompareExchange(ref _watchdogRunning, 1, 0) != 0)
			{
				return;
			}
			Task.Run(async delegate
			{
				try
				{
					int deadCount = 0;
					while (IsGeminiRunning())
					{
						await Task.Delay(6000);
						if (!IsGeminiRunning())
						{
							break;
						}
						ProxyInfo upstream = ProxyBridge.Instance.CurrentUpstream;
						if (upstream == null || upstream.IsDirect || !ProxyBridge.Instance.IsRunning)
						{
							TriggerKillSwitch("Локальный мост остановлен или не настроен");
							break;
						}
						bool alive = await NetworkTester.IsPortOpenAsync(upstream.Host, upstream.Port, 2500);
						if (!alive)
						{
							deadCount++;
							if (deadCount >= 2)
							{
								TriggerKillSwitch($"Прокси {upstream.Host}:{upstream.Port} перестал отвечать");
								break;
							}
						}
						else
						{
							deadCount = 0;
						}
					}
				}
				catch
				{
				}
				finally
				{
					Interlocked.Exchange(ref _watchdogRunning, 0);
					if (!IsGeminiRunning())
					{
						DisableGeminiPacIfManaged();
					}
				}
			});
		}

		private static void ApplyPrivacyEnvironment(ProcessStartInfo psi, string bridgeUrl)
		{
			psi.EnvironmentVariables["NO_PROXY"] = "localhost,127.0.0.1,::1";
			psi.EnvironmentVariables["no_proxy"] = "localhost,127.0.0.1,::1";
			psi.EnvironmentVariables["TZ"] = "UTC";
			psi.EnvironmentVariables["LANG"] = "en_US.UTF-8";
			psi.EnvironmentVariables["LC_ALL"] = "en_US.UTF-8";
			psi.EnvironmentVariables["LANGUAGE"] = "en_US:en";
			string[] envVars = new string[6] { "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "http_proxy", "https_proxy", "all_proxy" };
			foreach (string key in envVars)
			{
				psi.EnvironmentVariables[key] = bridgeUrl;
			}
		}

		[DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
		private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

		private static void BroadcastEnvironmentChange()
		{
			try
			{
				SendMessageTimeout(new IntPtr(0xFFFF), 0x001A, UIntPtr.Zero, "Environment", 0x0002, 1000, out _);
			}
			catch
			{
			}
		}

		public static bool IsGatewayConnected => LocalRelayService.Instance.IsRunning;

		public static bool ConnectGateway(string proxyUrl)
		{
			ProxyInfo parsed = ProxyParser.Parse(proxyUrl);
			if (!parsed.IsValid || parsed.IsDirect)
			{
				throw new ArgumentException("Укажите прокси! Прямое подключение запрещено для защиты вашего IP.");
			}
			if (!LocalRelayService.Instance.Start(proxyUrl))
			{
				throw new InvalidOperationException("Не удалось запустить локальный релей.");
			}
			string relayUrl = $"http://127.0.0.1:{LocalRelayService.Instance.CurrentPort}";
			try
			{
				using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserEnvKey, writable: true))
				{
					key?.SetValue("CLOUD_CODE_URL", relayUrl, RegistryValueKind.String);
				}
				_gatewayEnvActive = true;
				BroadcastEnvironmentChange();
				LocalRelayService.Instance.Log("[Gateway] Подключён для Antigravity / IDE / CLI: " + relayUrl);
			}
			catch (Exception ex)
			{
				LocalRelayService.Instance.Log("[Gateway] Релей запущен, но не удалось обновить CLOUD_CODE_URL: " + ex.Message);
			}
			return true;
		}

		public static void DisconnectGateway()
		{
			try
			{
				if (_gatewayEnvActive)
				{
					using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserEnvKey, writable: true))
					{
						if (key != null && key.GetValue("CLOUD_CODE_URL") != null)
						{
							key.DeleteValue("CLOUD_CODE_URL", throwOnMissingValue: false);
						}
					}
					_gatewayEnvActive = false;
					BroadcastEnvironmentChange();
				}
			}
			catch
			{
			}
			DisableGeminiPacIfManaged();
			LocalRelayService.Instance.Stop();
			ProxyBridge.Instance.Stop();
			LocalRelayService.Instance.Log("[Gateway] Отключён.");
		}

		private static Version ParseAppVersion(string dirPath)
		{
			string name = Path.GetFileName(dirPath) ?? "";
			if (name.StartsWith("app-", StringComparison.OrdinalIgnoreCase))
			{
				name = name.Substring(4);
			}
			return Version.TryParse(name, out Version ver) ? ver : new Version(0, 0);
		}

		public static string ResolveGeminiBinary(string candidatePath)
		{
			if (string.IsNullOrWhiteSpace(candidatePath))
			{
				return "";
			}
			string dir = Directory.Exists(candidatePath) ? candidatePath : Path.GetDirectoryName(candidatePath);
			bool isStub = File.Exists(candidatePath) && new FileInfo(candidatePath).Length < 5L * 1024L * 1024L;
			if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir) && (Directory.Exists(candidatePath) || isStub))
			{
				try
				{
					string latest = Directory.GetDirectories(dir, "app-*")
						.OrderBy(ParseAppVersion)
						.Select(d => Path.Combine(d, "Gemini.exe"))
						.LastOrDefault(File.Exists);
					if (!string.IsNullOrEmpty(latest))
					{
						return latest;
					}
				}
				catch
				{
				}
			}
			return candidatePath;
		}

		public static string GetGeminiExePath()
		{
			try
			{
				ProxyConfig proxyConfig = ProxyConfig.Load();
				if (!string.IsNullOrWhiteSpace(proxyConfig.custom_gemini_exe_path))
				{
					string resolved = ResolveGeminiBinary(proxyConfig.custom_gemini_exe_path);
					if (File.Exists(resolved))
					{
						return resolved;
					}
				}
			}
			catch
			{
			}
			string baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Gemini");
			string autoResolved = ResolveGeminiBinary(baseDir);
			if (File.Exists(autoResolved))
			{
				return autoResolved;
			}
			return Path.Combine(baseDir, "Gemini.exe");
		}

		public static bool IsGeminiRunning()
		{
			return Process.GetProcessesByName("Gemini").Length != 0;
		}

		public static bool IsAnyManagedAppRunning()
		{
			return IsAntigravityRunning() || IsGeminiRunning();
		}

		public static void KillGeminiProcesses()
		{
			string[] array = new string[3] { "Gemini", "GeminiAppLauncher", "GeminiCrashpadHandler" };
			for (int i = 0; i < array.Length; i++)
			{
				Process[] processesByName = Process.GetProcessesByName(array[i]);
				foreach (Process process in processesByName)
				{
					try
					{
						process.Kill();
						process.WaitForExit(1000);
					}
					catch
					{
					}
				}
			}
		}

		public static bool LaunchGemini(string proxyUrl)
		{
			string geminiExePath = GetGeminiExePath();
			if (!File.Exists(geminiExePath))
			{
				throw new FileNotFoundException("Файл Gemini.exe не найден по пути:\n" + geminiExePath);
			}
			ProxyInfo parsed = ProxyParser.Parse(proxyUrl);
			if (!parsed.IsValid || parsed.IsDirect)
			{
				throw new ArgumentException("Укажите прокси! Прямое подключение запрещено для защиты вашего IP.");
			}
			if (!LocalRelayService.Instance.Start(proxyUrl))
			{
				throw new InvalidOperationException("Не удалось запустить локальный релей.");
			}
			string bridgeUrl = $"http://127.0.0.1:{ProxyBridge.Instance.CurrentPort}";
			EnableGeminiPac(LocalRelayService.Instance.CurrentPort);
			ProcessStartInfo processStartInfo = new ProcessStartInfo
			{
				FileName = geminiExePath,
				WorkingDirectory = Path.GetDirectoryName(geminiExePath),
				UseShellExecute = false,
				Arguments = ""
			};
			ApplyPrivacyEnvironment(processStartInfo, bridgeUrl);
			Process proc = Process.Start(processStartInfo);
			StartGeminiWatchdogIfNeeded();
			LocalRelayService.Instance.Log($"[Gemini] Запущен чисто (без CLI-флагов, PAC -> {bridgeUrl}, PID={proc?.Id})");
			return true;
		}

		public static bool CreateGeminiDesktopShortcut(string proxyUrl, out string shortcutPath)
		{
			shortcutPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Gemini (Proxy).lnk");
			string fileName = Process.GetCurrentProcess().MainModule.FileName;
			string text = GetGeminiExePath();
			if (!File.Exists(text))
			{
				text = fileName;
			}
			try
			{
				dynamic val = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
				dynamic val2 = val.CreateShortcut(shortcutPath);
				val2.TargetPath = fileName;
				val2.Arguments = "-launch-gemini";
				val2.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
				val2.Description = "Запуск Google Gemini через шлюз Antigravity Gateway";
				val2.IconLocation = text + ",0";
				val2.Save();
				return true;
			}
			catch
			{
				return false;
			}
		}

		public static bool CreateDesktopShortcut(string proxyUrl, out string shortcutPath)
		{
			shortcutPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Antigravity (Proxy).lnk");
			string fileName = Process.GetCurrentProcess().MainModule.FileName;
			string text = GetAntigravityExePath();
			if (!File.Exists(text))
			{
				text = fileName;
			}
			try
			{
				dynamic val = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
				dynamic val2 = val.CreateShortcut(shortcutPath);
				val2.TargetPath = fileName;
				val2.Arguments = "-launch";
				val2.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
				val2.Description = "Запуск Google Antigravity через изолированный шлюз";
				val2.IconLocation = text + ",0";
				val2.Save();
				return true;
			}
			catch
			{
				return false;
			}
		}

		private static int IndexOfSequence(byte[] source, byte[] pattern, int startIndex = 0)
		{
			for (int i = startIndex; i <= source.Length - pattern.Length; i++)
			{
				bool flag = true;
				for (int j = 0; j < pattern.Length; j++)
				{
					if (source[i + j] != pattern[j])
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					return i;
				}
			}
			return -1;
		}
	}
}
