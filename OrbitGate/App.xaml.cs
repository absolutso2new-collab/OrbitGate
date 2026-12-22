using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AntigravityGateway.Services;

namespace AntigravityGateway
{
	public partial class App : System.Windows.Application
	{
		private NotifyIcon _tray;

		private volatile int _memoryTrimVersion;

		public bool IsExiting { get; private set; }

		public static bool IsAmoledTheme { get; private set; } = true;

		[DllImport("dwmapi.dll")]
		private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

		public static void ApplyTitleBarTheme(Window window)
		{
			if (window == null) return;
			try
			{
				IntPtr handle = new WindowInteropHelper(window).Handle;
				if (handle != IntPtr.Zero)
				{
					int useDark = IsAmoledTheme ? 1 : 0;
					DwmSetWindowAttribute(handle, 20, ref useDark, sizeof(int));
				}
			}
			catch
			{
			}
		}

		public static void ApplyGlobalTheme(bool isAmoled)
		{
			IsAmoledTheme = isAmoled;
			ResourceDictionary res = System.Windows.Application.Current.Resources;
			if (isAmoled)
			{
				res["BgWindow"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 0, 0));
				res["BgHeader"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(5, 5, 7));
				res["BgCard"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(12, 13, 18));
				res["BgSubCard"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(19, 21, 30));
				res["BgInput"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(17, 19, 27));
				res["BorderSubtle"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(34, 38, 52));
				res["TextPrimary"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 250, 252));
				res["TextSecondary"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(176, 184, 201));
				res["TextMuted"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(136, 146, 166));
				res["HeaderBtnHover"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(23, 26, 36));
				res["HeaderBtnPressed"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(34, 39, 54));
				res["CleanBtnBg"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 25, 36));
				res["CleanBtnHover"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(32, 37, 54));
				res["CleanBtnPressed"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(42, 49, 71));
				res["CleanBtnBorder"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(43, 49, 69));
				res["CleanBtnFg"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(241, 245, 249));
				res["ComboPopupBg"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(17, 19, 27));
				res["ComboItemHover"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 35, 51));
			}
			else
			{
				res["BgWindow"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 247, 250));
				res["BgHeader"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 255, 255));
				res["BgCard"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 255, 255));
				res["BgSubCard"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 250, 252));
				res["BgInput"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 250, 252));
				res["BorderSubtle"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(226, 232, 240));
				res["TextPrimary"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(15, 23, 42));
				res["TextSecondary"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(71, 85, 105));
				res["TextMuted"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(100, 116, 139));
				res["HeaderBtnHover"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(241, 245, 249));
				res["HeaderBtnPressed"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(226, 232, 240));
				res["CleanBtnBg"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 250, 252));
				res["CleanBtnHover"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(241, 245, 249));
				res["CleanBtnPressed"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(226, 232, 240));
				res["CleanBtnBorder"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(203, 213, 225));
				res["CleanBtnFg"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 41, 59));
				res["ComboPopupBg"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 255, 255));
				res["ComboItemHover"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(241, 245, 249));
			}
			foreach (Window win in System.Windows.Application.Current.Windows)
			{
				ApplyTitleBarTheme(win);
			}
		}

		public void MinimizeToTray(Window window)
		{
			base.ShutdownMode = ShutdownMode.OnExplicitShutdown;
			window.Hide();
			int version = ++_memoryTrimVersion;
			Task.Run(async delegate
			{
				await Task.Delay(500);
				if (version != _memoryTrimVersion)
				{
					return;
				}
				try
				{
					GC.Collect(2, GCCollectionMode.Forced, blocking: false);
					GC.WaitForPendingFinalizers();
					MemoryTrimmer.TryTrimCurrentProcess();
				}
				catch
				{
				}
			});
		}

		public void KeepGatewayAlive(Window closingWindow)
		{
			MinimizeToTray(closingWindow);
		}

		public void ExitApplication()
		{
			IsExiting = true;
			_memoryTrimVersion++;
			if (AntigravityService.IsGeminiRunning())
			{
				AntigravityService.KillGeminiProcesses();
			}
			AntigravityService.DisconnectGateway();
			_tray?.Dispose();
			_tray = null;
			if (!base.Dispatcher.HasShutdownStarted)
			{
				base.Dispatcher.BeginInvoke(new Action(base.Shutdown));
			}
		}

		private void ShowGateway()
		{
			_memoryTrimVersion++;
			MainWindow mainWindow = base.Windows.OfType<MainWindow>().FirstOrDefault();
			if (mainWindow == null)
			{
				mainWindow = new MainWindow();
			}
			base.MainWindow = mainWindow;
			mainWindow.Show();
			mainWindow.WindowState = WindowState.Normal;
			mainWindow.Activate();
		}

		protected override void OnExit(ExitEventArgs e)
		{
			_tray?.Dispose();
			AntigravityService.DisconnectGateway();
			base.OnExit(e);
		}

		protected override void OnStartup(StartupEventArgs e)
		{
			base.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs args)
			{
				System.Windows.MessageBox.Show("Произошла ошибка в интерфейсе программы:\n" + args.Exception?.Message + "\n\n" + args.Exception?.StackTrace, "Ошибка Antigravity Gateway", MessageBoxButton.OK, MessageBoxImage.Hand);
				args.Handled = true;
			};
			try
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
			}
			catch
			{
			}
			base.OnStartup(e);
			_tray = new NotifyIcon
			{
				Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
				Text = "Antigravity Gateway — статус запросов",
				Visible = true
			};
			ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
			contextMenuStrip.Items.Add("Открыть Antigravity Gateway", null, delegate
			{
				base.Dispatcher.BeginInvoke(new Action(ShowGateway));
			});
			contextMenuStrip.Items.Add(new ToolStripSeparator());
			contextMenuStrip.Items.Add("Выход", null, delegate
			{
				base.Dispatcher.BeginInvoke(new Action(ExitApplication));
			});
			_tray.ContextMenuStrip = contextMenuStrip;
			_tray.DoubleClick += delegate
			{
				base.Dispatcher.BeginInvoke(new Action(ShowGateway));
			};
			AntigravityService.OnKillSwitchTriggered += delegate(string reason)
			{
				if (!base.Dispatcher.HasShutdownStarted)
				{
					base.Dispatcher.BeginInvoke((Action)delegate
					{
						_tray?.ShowBalloonTip(5000, "⛔ Kill-Switch: Gemini закрыт!", "Связь с прокси потеряна (" + reason + "). Gemini экстренно завершён для защиты вашего IP.", ToolTipIcon.Warning);
					});
				}
			};
			LocalRelayService.Instance.OnDiagnostic += delegate
			{
				if (!base.Dispatcher.HasShutdownStarted)
				{
					base.Dispatcher.BeginInvoke((Action)delegate
					{
						if (_tray != null)
						{
							RelayDiagnostic lastGeneration = LocalRelayService.Instance.LastGeneration;
							_tray.Text = ((lastGeneration == null) ? "Antigravity Gateway — генерация не проверена" : (lastGeneration.IsError ? ("Antigravity Gateway — ошибка генерации HTTP " + lastGeneration.HttpCode) : "Antigravity Gateway — ответ генерации получен"));
						}
					});
				}
			};
			if (e.Args.Any((string a) => string.Equals(a, "-launch-gemini", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "/launch-gemini", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "--launch-gemini", StringComparison.OrdinalIgnoreCase)))
			{
				new SplashWindow(launchGemini: true).Show();
			}
			else if (e.Args.Any((string a) => string.Equals(a, "-launch", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "/launch", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "--launch", StringComparison.OrdinalIgnoreCase)))
			{
				new SplashWindow().Show();
			}
			else
			{
				new MainWindow().Show();
			}
		}
	}
}