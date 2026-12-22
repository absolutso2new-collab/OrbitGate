using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using AntigravityGateway.Models;
using AntigravityGateway.Services;

namespace AntigravityGateway
{
	public partial class MainWindow : Window
	{
		public MainWindow()
		{
			this.InitializeComponent();
			LocalRelayService.Instance.OnDiagnostic += this.RelayDiagnosticChanged;
			base.Closed += delegate(object s, EventArgs e)
			{
				this._processTimer.Stop();
				this._processTimer.Tick -= this.ProcessTimer_Tick;
				LocalRelayService.Instance.OnDiagnostic -= this.RelayDiagnosticChanged;
			};
			this.RefreshRelayStatus();
			this._config = ProxyConfig.Load();
			this._isAmoled = !string.Equals(this._config.theme, "light", StringComparison.OrdinalIgnoreCase);
			this.ApplyTheme(this._isAmoled);
			this.TxtProxyInput.Text = this._config.proxy_url;
			this.PopulatePresets();
			this._processTimer = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(2.0)
			};
			this._processTimer.Tick += this.ProcessTimer_Tick;
			this._processTimer.Start();
			this.UpdateProcessStatus();
			base.IsVisibleChanged += delegate
			{
				if (base.IsVisible)
				{
					this.UpdateProcessStatus();
					this._processTimer.Start();
				}
				else
				{
					this._processTimer.Stop();
				}
			};
			base.SourceInitialized += delegate
			{
				this.ApplyTitleBarTheme(this._isAmoled);
			};
			base.Loaded += async delegate(object s, RoutedEventArgs e)
			{
				await this.RunNetworkTestAsync();
			};
			base.Closing += this.MainWindow_Closing;
		}

		[DllImport("dwmapi.dll")]
		private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

		private void ApplyTitleBarTheme(bool isAmoled)
		{
			try
			{
				IntPtr handle = new WindowInteropHelper(this).Handle;
				if (handle != IntPtr.Zero)
				{
					int useDark = isAmoled ? 1 : 0;
					DwmSetWindowAttribute(handle, 20, ref useDark, sizeof(int));
				}
			}
			catch
			{
			}
		}

		private void ApplyTheme(bool isAmoled)
		{
			this._isAmoled = isAmoled;
			App.ApplyGlobalTheme(isAmoled);
			if (this.BtnThemeToggle != null)
			{
				this.BtnThemeToggle.Content = isAmoled ? "☀ Светлая" : "🌙 AMOLED";
			}
			this.ApplyTitleBarTheme(isAmoled);
			this.UpdateProcessStatus();
		}

		private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
		{
			this.ApplyTheme(!this._isAmoled);
			this._config.theme = this._isAmoled ? "amoled" : "light";
			this._config.Save();
		}

		private void RelayDiagnosticChanged(RelayDiagnostic diagnostic)
		{
			if (!base.Dispatcher.HasShutdownStarted)
			{
				base.Dispatcher.BeginInvoke(new Action(this.RefreshRelayStatus), Array.Empty<object>());
			}
		}

		private void RefreshRelayStatus()
		{
			RelayDiagnostic lastGeneration = LocalRelayService.Instance.LastGeneration;
			this.LblRelayGeneration.Text = ((lastGeneration == null) ? (AntigravityService.IsGatewayConnected ? $"Gateway активен (:{LocalRelayService.Instance.CurrentPort})" : "Генерация: запросов ещё не было.") : (lastGeneration.IsError ? (string.Format("Генерация: ошибка HTTP {0}", lastGeneration.HttpCode) + (string.IsNullOrEmpty(lastGeneration.ApiCode) ? "" : (" • " + lastGeneration.ApiCode)) + " — подробности в логе") : string.Format("Генерация: ответ получен • {0:HH:mm:ss}", lastGeneration.Time)));
			this.LblRelayGeneration.Foreground = new SolidColorBrush((lastGeneration == null) ? (AntigravityService.IsGatewayConnected ? Color.FromRgb(74, 222, 128) : Color.FromRgb(136, 146, 166)) : (lastGeneration.IsError ? Color.FromRgb(248, 113, 113) : Color.FromRgb(74, 222, 128)));
			this.UpdateGatewayButtonState();
		}

		private void UpdateGatewayButtonState()
		{
			if (this.BtnToggleGateway == null) return;
			if (AntigravityService.IsGatewayConnected)
			{
				this.BtnToggleGateway.Content = "⏹ Отключить Gateway";
			}
			else
			{
				this.BtnToggleGateway.Content = "🔌 Подключить Gateway";
			}
		}

		private void BtnToggleGateway_Click(object sender, RoutedEventArgs e)
		{
			if (AntigravityService.IsGatewayConnected)
			{
				AntigravityService.DisconnectGateway();
				this.RefreshRelayStatus();
				this.FooterStatus.Text = "Gateway отключён.";
				return;
			}
			string proxyUrl = this.TxtProxyInput.Text.Trim();
			this.SaveCurrentConfig();
			try
			{
				AntigravityService.ConnectGateway(proxyUrl);
				this.RefreshRelayStatus();
				this.FooterStatus.Text = $"Gateway подключён (127.0.0.1:{LocalRelayService.Instance.CurrentPort}) для Antigravity, IDE и CLI.";
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "Не удалось подключить Gateway:\n" + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
		}

		private void BtnReport_Click(object sender, RoutedEventArgs e)
		{
			try
			{
				string report = string.Join("\n", new string[]
				{
					"=== Antigravity Gateway Report (v3.1.0) ===",
					"Время: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
					"Gateway: " + (AntigravityService.IsGatewayConnected ? $"Подключён (relay :{LocalRelayService.Instance.CurrentPort}, bridge :{ProxyBridge.Instance.CurrentPort})" : "Отключён"),
					"Antigravity: " + (AntigravityService.IsAntigravityRunning() ? "Запущен" : "Остановлен"),
					"Gemini: " + (AntigravityService.IsGeminiRunning() ? "Запущен" : "Остановлен"),
					"Локация: " + this.LblCountryName.Text,
					"Сеть: " + this.LblNetworkInfo.Text,
					"Google: " + this.LblGeminiStatus.Text + " (" + this.LblGeminiDetails.Text + ")",
					"--- Последние записи лога ---",
					LocalRelayService.Instance.GetDiagnosticLog()
				});
				Clipboard.SetText(report);
				this.FooterStatus.Text = "📊 Диагностический отчёт скопирован в буфер обмена (без паролей прокси).";
			}
			catch (Exception ex)
			{
				this.FooterStatus.Text = "Не удалось скопировать отчёт: " + ex.Message;
			}
		}

		private void BtnLog_Click(object sender, RoutedEventArgs e)
		{
			if (this._logWindow == null)
			{
				this._logWindow = new LogWindow(() => string.Concat(new string[]
				{
					this.LblCountryName.Text,
					"\n",
					this.LblNetworkInfo.Text,
					"\n",
					this.LblGeminiStatus.Text,
					"\n",
					this.LblGeminiDetails.Text
				}))
				{
					Owner = this
				};
				this._logWindow.Closed += delegate(object s, EventArgs args)
				{
					this._logWindow = null;
				};
			}
			this._logWindow.Show();
			this._logWindow.WindowState = WindowState.Normal;
			this._logWindow.Activate();
		}

		private void MainWindow_Closing(object sender, CancelEventArgs e)
		{
			App app = Application.Current as App;
			if (app != null && !app.IsExiting)
			{
				e.Cancel = true;
				this._processTimer.Stop();
				app.MinimizeToTray(this);
				return;
			}
			this._processTimer.Stop();
			LocalRelayService.Instance.Stop();
			ProxyBridge.Instance.Stop();
		}

		private void PopulatePresets()
		{
			this._isHandlingPresetChange = true;
			try
			{
				this.PresetCombo.Items.Clear();
				this.PresetCombo.Items.Add(new ComboBoxItem
				{
					Content = "⚡ Выберите готовый пресет...",
					Tag = ""
				});
				foreach (ProxyPreset proxyPreset in NetworkTester.CommonPresets)
				{
					this.PresetCombo.Items.Add(new ComboBoxItem
					{
						Content = ((proxyPreset.Url == "custom" && !string.IsNullOrWhiteSpace(this._config.last_custom_proxy_url)) ? "\ud83c\udf10 Свой прокси (сохранённый)" : proxyPreset.Title),
						Tag = proxyPreset.Url
					});
				}
				ComboBoxItem comboBoxItem = this.PresetCombo.Items.Cast<ComboBoxItem>().FirstOrDefault<ComboBoxItem>((ComboBoxItem item) => string.Equals(item.Tag as string, this._config.proxy_url, StringComparison.OrdinalIgnoreCase));
				if (comboBoxItem == null && this._config.proxy_url == this._config.last_custom_proxy_url)
				{
					comboBoxItem = this.PresetCombo.Items.Cast<ComboBoxItem>().FirstOrDefault<ComboBoxItem>((ComboBoxItem item) => item.Tag as string == "custom");
				}
				this.PresetCombo.SelectedItem = comboBoxItem ?? this.PresetCombo.Items[0];
			}
			finally
			{
				this._isHandlingPresetChange = false;
			}
		}

		private void ProcessTimer_Tick(object sender, EventArgs e)
		{
			this.UpdateProcessStatus();
		}

		private void UpdateProcessStatus()
		{
			bool agRunning = AntigravityService.IsAntigravityRunning();
			bool gmRunning = AntigravityService.IsGeminiRunning();
			if (agRunning && gmRunning)
			{
				this.StatusDot.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
				this.HeaderStatusText.Text = "Antigravity и Gemini запущены";
				this.HeaderStatusText.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38));
				return;
			}
			if (agRunning)
			{
				this.StatusDot.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
				this.HeaderStatusText.Text = "Antigravity запущен";
				this.HeaderStatusText.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38));
				return;
			}
			if (gmRunning)
			{
				this.StatusDot.Foreground = new SolidColorBrush(Color.FromRgb(37, 99, 235));
				this.HeaderStatusText.Text = "Gemini запущен";
				this.HeaderStatusText.Foreground = new SolidColorBrush(Color.FromRgb(29, 78, 216));
				return;
			}
			this.StatusDot.Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129));
			this.HeaderStatusText.Text = "Antigravity и Gemini готовы к запуску";
			this.HeaderStatusText.Foreground = this._isAmoled ? new SolidColorBrush(Color.FromRgb(248, 250, 252)) : new SolidColorBrush(Color.FromRgb(33, 37, 41));
		}

		private async Task RunNetworkTestAsync()
		{
			if (!this._isTesting)
			{
				this._isTesting = true;
				string text = this.TxtProxyInput.Text.Trim();
				this.LblCountryFlag.Text = "\ud83c\udf10";
				this.LblCountryName.Text = "Проверка соединения...";
				this.SetBadge("⏳ Проверка...", Color.FromRgb(254, 243, 199), Color.FromRgb(180, 83, 9));
				this.LblNetworkInfo.Text = "Определение страны, внешнего IP-адреса и маршрута...";
				this.LblGeminiStatus.Text = "Анонимная проверка соединения: тестирование...";
				this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(37, 99, 235));
				this.LblGeminiDetails.Text = "Без входа в аккаунт. Проверка связи, TLS и ответов серверов Google.";
				this.BtnTestConnection.IsEnabled = false;
				this.BtnAutoDetect.IsEnabled = false;
				try
				{
					TestResult testResult = await NetworkTester.TestConnectionAsync(text);
					this.ApplyTestResult(testResult);
				}
				catch (Exception ex)
				{
					this.SetBadge("✕ Сбой проверки", Color.FromRgb(254, 226, 226), Color.FromRgb(185, 28, 28));
					this.LblCountryFlag.Text = "⚠\ufe0f";
					this.LblCountryName.Text = "Ошибка проверки";
					this.LblNetworkInfo.Text = ex.Message;
					this.LblGeminiStatus.Text = "✕ Ошибка сети";
					this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38));
				}
				finally
				{
					this._isTesting = false;
					this.BtnTestConnection.IsEnabled = true;
					this.BtnAutoDetect.IsEnabled = true;
				}
			}
		}

		private void ApplyTestResult(TestResult res)
		{
			if (res == null)
			{
				this.SetBadge("✕ Шлюз недоступен", Color.FromRgb(254, 226, 226), Color.FromRgb(185, 28, 28));
				this.LblCountryFlag.Text = "❌";
				this.LblCountryName.Text = "Ошибка подключения к шлюзу";
				this.LblNetworkInfo.Text = "Не удалось связаться с серверами проверки";
				this.LblGeminiStatus.Text = "✕ Соединение с Google не подтверждено";
				this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38));
				this.LblGeminiDetails.Text = "Убедитесь, что клиент (Happ, Clash, Hiddify) запущен и порт открыт.";
				this.FooterStatus.Text = "Шлюз недоступен. Проверьте настройки порта или защищённого соединения.";
				return;
			}
			if (!res.Success)
			{
				this.SetBadge("✕ Шлюз недоступен", Color.FromRgb(254, 226, 226), Color.FromRgb(185, 28, 28));
				this.LblCountryFlag.Text = "❌";
				this.LblCountryName.Text = "Ошибка подключения к шлюзу";
				this.LblNetworkInfo.Text = "Ошибка: " + (res.ErrorMessage ?? "Порт не отвечает или таймаут соединения");
				this.LblGeminiStatus.Text = "✕ Не удалось соединиться со шлюзом";
				this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38));
				this.LblGeminiDetails.Text = "Убедитесь, что клиент (Happ, v2ray, Clash, Hiddify) запущен и порт открыт.";
				this.FooterStatus.Text = "Ошибка подключения к шлюзу. Проверьте настройки порта или защищённого соединения.";
				return;
			}
			this.LblCountryFlag.Text = (string.IsNullOrWhiteSpace(res.Flag) ? "\ud83c\udf10" : res.Flag);
			this.LblCountryName.Text = res.CountryName + " (" + res.CountryCode + ")";
			string text = (string.IsNullOrWhiteSpace(res.Org) ? "" : (" • " + res.Org));
			this.LblNetworkInfo.Text = string.Format("Внешний IP: {0}{1} • Пинг: {2} ms", res.Ip, text, res.LatencyMs);
			if (res.IsRegionBlocked)
			{
				this.SetBadge("⚠ Региональный риск", Color.FromRgb(254, 226, 226), Color.FromRgb(185, 28, 28));
				this.LblGeminiStatus.Text = "⚠ Страна IP входит в список ограниченных регионов";
				this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38));
				this.LblGeminiDetails.Text = res.FailureReason ?? "Страна находится под ограничениями Google. Включите подходящий шлюз или соединение.";
				this.FooterStatus.Text = "Внимание: страна IP может ограничивать доступ к генерации.";
				return;
			}
			if (res.IsSpamBlocked)
			{
				this.SetBadge("⛔ Спам-фильтр Google", Color.FromRgb(254, 226, 226), Color.FromRgb(185, 28, 28));
				this.LblGeminiStatus.Text = "⚠ Анонимная проверка встретила 429 или капчу Google";
				this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38));
				this.LblGeminiDetails.Text = res.FailureReason ?? "IP-адрес в спам-базе. Смените сервер в прокси-клиенте.";
				this.FooterStatus.Text = "Google вернул 429/капчу при проверке. Попробуйте другой сервер.";
				return;
			}
			if (res.GoogleOk)
			{
				this.SetBadge("✓ Соединение доступно", Color.FromRgb(220, 252, 231), Color.FromRgb(21, 128, 61));
				this.LblGeminiStatus.Text = "✅ Соединение с серверами Google доступно";
				this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(22, 163, 74));
				this.LblGeminiDetails.Text = string.Format("Ответили {0} из {1} узлов. Доступность генерации не проверялась.", res.EndpointsPassed, res.EndpointsTotal);
				this.FooterStatus.Text = "Анонимная проверка пройдена. Результат генерации отображается отдельно.";
				return;
			}
			this.SetBadge("⚠\ufe0f Доступ ограничен", Color.FromRgb(254, 243, 199), Color.FromRgb(180, 83, 9));
			this.LblGeminiStatus.Text = "⚠\ufe0f Частичная доступность серверов Google";
			this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(217, 119, 6));
			this.LblGeminiDetails.Text = res.FailureReason ?? "Не все узлы Google AI ответили на запрос.";
			this.FooterStatus.Text = "Предупреждение: возможны сбои при обращении к узлам Google.";
		}

		private void SetBadge(string text, Color bg, Color fg)
		{
			if (this._isAmoled)
			{
				if (bg.G > bg.R && bg.G >= bg.B)
				{
					bg = Color.FromRgb(13, 42, 27);
					fg = Color.FromRgb(74, 222, 128);
				}
				else if (bg.R > 240 && bg.G > 235)
				{
					bg = Color.FromRgb(43, 33, 11);
					fg = Color.FromRgb(251, 191, 36);
				}
				else
				{
					bg = Color.FromRgb(48, 17, 22);
					fg = Color.FromRgb(248, 113, 113);
				}
			}
			this.BadgeStatus.Background = new SolidColorBrush(bg);
			this.LblBadgeText.Text = text;
			this.LblBadgeText.Foreground = new SolidColorBrush(fg);
		}

		private void PresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (this._isHandlingPresetChange)
			{
				return;
			}
			ComboBoxItem comboBoxItem = this.PresetCombo.SelectedItem as ComboBoxItem;
			if (comboBoxItem != null)
			{
				string text = comboBoxItem.Tag as string;
				if (text == "custom")
				{
					if (!string.IsNullOrWhiteSpace(this._config.last_custom_proxy_url))
					{
						this.TxtProxyInput.Text = this._config.last_custom_proxy_url;
						this.SaveCurrentConfig();
						this.RunNetworkTestAsync();
						return;
					}
					this.OpenCustomProxyDialog();
					this.PopulatePresets();
					return;
				}
				else if (!string.IsNullOrEmpty(text))
				{
					this.TxtProxyInput.Text = text;
					this.SaveCurrentConfig();
					this.RunNetworkTestAsync();
				}
			}
		}

		private void BtnCustomProxy_Click(object sender, RoutedEventArgs e)
		{
			this.OpenCustomProxyDialog();
		}

		private void OpenCustomProxyDialog()
		{
			try
			{
				string last_custom_proxy_url = this._config.last_custom_proxy_url;
				CustomProxyWindow customProxyWindow = new CustomProxyWindow(string.IsNullOrWhiteSpace(last_custom_proxy_url) ? this.TxtProxyInput.Text.Trim() : last_custom_proxy_url)
				{
					Owner = this
				};
				if (customProxyWindow.ShowDialog().GetValueOrDefault() && !string.IsNullOrWhiteSpace(customProxyWindow.ResultProxyString))
				{
					this.TxtProxyInput.Text = customProxyWindow.ResultProxyString;
					this._config.last_custom_proxy_url = customProxyWindow.ResultProxyString;
					this.SaveCurrentConfig();
					this.RunNetworkTestAsync();
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "Не удалось открыть окно настройки прокси:\n" + ex.Message + "\n\n" + ex.StackTrace, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
		}

		private void SaveCurrentConfig()
		{
			ProxyInfo proxyInfo = ProxyParser.Parse(this.TxtProxyInput.Text.Trim());
			if (!proxyInfo.IsValid)
			{
				this.FooterStatus.Text = "Неверный адрес прокси — изменения не применены.";
				return;
			}
			string text = proxyInfo.ToCanonicalString();
			try
			{
				bool flag = LocalRelayService.Instance.UpdateProxy(text);
				this._config.proxy_url = text;
				this.TxtProxyInput.Text = text;
				this._config.Save();
				this.PopulatePresets();
				this.FooterStatus.Text = (flag ? "Прокси применён. Следующие запросы используют новый маршрут." : "Адрес шлюза сохранён.");
			}
			catch (Exception ex)
			{
				this.FooterStatus.Text = "Не удалось применить прокси: " + ex.Message;
			}
		}

		private async void BtnSave_Click(object sender, RoutedEventArgs e)
		{
			this.SaveCurrentConfig();
			await this.RunNetworkTestAsync();
		}

		private async void BtnAutoDetect_Click(object sender, RoutedEventArgs e)
		{
			if (!this._isTesting)
			{
				this._isTesting = true;
				this.BtnTestConnection.IsEnabled = false;
				this.BtnAutoDetect.IsEnabled = false;
				this.LblCountryFlag.Text = "\ud83d\udd0d";
				this.LblCountryName.Text = "Сканирование шлюзов...";
				this.SetBadge("⏳ Поиск...", Color.FromRgb(254, 243, 199), Color.FromRgb(180, 83, 9));
				this.LblNetworkInfo.Text = "Проверка портов Happ, Xray, Clash и системного соединения...";
				this.LblGeminiStatus.Text = "Автопоиск активного соединения...";
				this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(37, 99, 235));
				this.LblGeminiDetails.Text = "Поиск рабочего канала к серверам Google Gemini...";
				this.FooterStatus.Text = "Автопоиск: сканирование локальных портов и соединений...";
				try
				{
					AutoDetectResult autoDetectResult = await NetworkTester.DetectBestGatewayAsync();
					if (autoDetectResult.Found && autoDetectResult.Preset != null)
					{
						this.TxtProxyInput.Text = autoDetectResult.Preset.Url;
						this.SaveCurrentConfig();
						this.FooterStatus.Text = autoDetectResult.Message;
						if (autoDetectResult.Test != null)
						{
							this.ApplyTestResult(autoDetectResult.Test);
						}
						else
						{
							this.ApplyTestResult(await NetworkTester.TestConnectionAsync(autoDetectResult.Preset.Url));
						}
					}
					else
					{
						if (autoDetectResult.Test != null)
						{
							this.ApplyTestResult(autoDetectResult.Test);
						}
						else
						{
							this.SetBadge("✕ Шлюз не найден", Color.FromRgb(254, 226, 226), Color.FromRgb(185, 28, 28));
							this.LblCountryFlag.Text = "❌";
							this.LblCountryName.Text = "Шлюз не обнаружен";
							this.LblNetworkInfo.Text = "Локальные порты закрыты, прямое соединение недоступно.";
							this.LblGeminiStatus.Text = "✕ Соединение с Google не подтверждено";
							this.LblGeminiStatus.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38));
							this.LblGeminiDetails.Text = "Включите защищённое соединение или запустите клиент (Happ, Xray, Sing-box).";
						}
						this.FooterStatus.Text = "Шлюз не обнаружен. Включите клиент или защищённое соединение.";
						MessageBox.Show(this, "Активные клиенты и рабочее системное соединение не обнаружены.\n\n• Если используете Happ / Xray / Clash — убедитесь, что клиент запущен.\n• Если используете прямое защищённое соединение — проверьте его активность.\n\n" + autoDetectResult.Message, "Автопоиск шлюза", MessageBoxButton.OK, MessageBoxImage.Asterisk);
					}
				}
				catch (Exception ex)
				{
					this.SetBadge("✕ Сбой поиска", Color.FromRgb(254, 226, 226), Color.FromRgb(185, 28, 28));
					this.LblCountryFlag.Text = "⚠\ufe0f";
					this.LblCountryName.Text = "Ошибка поиска";
					this.LblNetworkInfo.Text = ex.Message;
				}
				finally
				{
					this._isTesting = false;
					this.BtnTestConnection.IsEnabled = true;
					this.BtnAutoDetect.IsEnabled = true;
				}
			}
		}

		private async void BtnTestConnection_Click(object sender, RoutedEventArgs e)
		{
			await this.RunNetworkTestAsync();
		}

		private void BtnLaunch_Click(object sender, RoutedEventArgs e)
		{
			if (AntigravityService.IsAntigravityRunning())
			{
				if (MessageBox.Show(this, "Antigravity уже запущен в фоновом режиме!\n\nПерезапустить его через Antigravity Gateway для активации шлюза?", "Перезапуск Antigravity", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
				{
					return;
				}
				AntigravityService.KillAntigravityProcesses();
				Thread.Sleep(800);
			}
			string text = this.TxtProxyInput.Text.Trim();
			this.SaveCurrentConfig();
			this.BtnLaunch.IsEnabled = false;
			try
			{
				AntigravityService.LaunchAntigravity(text);
				this.UpdateProcessStatus();
				this.FooterStatus.Text = "Antigravity запущен.";
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "Не удалось запустить Antigravity:\n" + ex.Message, "Ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
			finally
			{
				this.BtnLaunch.IsEnabled = true;
			}
		}

		private void BtnShortcut_Click(object sender, RoutedEventArgs e)
		{
			string text = this.TxtProxyInput.Text.Trim();
			this.SaveCurrentConfig();
			string text2;
			if (AntigravityService.CreateDesktopShortcut(text, out text2))
			{
				MessageBox.Show(this, "Ярлык успешно создан на Рабочем столе:\n" + text2 + "\n\nТеперь вы можете запускать Antigravity прямо с Рабочего стола!", "Ярлык создан", MessageBoxButton.OK, MessageBoxImage.Asterisk);
				return;
			}
			MessageBox.Show(this, "Не удалось создать ярлык на Рабочем столе.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}

		private void BtnLaunchGemini_Click(object sender, RoutedEventArgs e)
		{
			if (AntigravityService.IsGeminiRunning())
			{
				if (MessageBox.Show(this, "Gemini уже запущен!\n\nПерезапустить его через Antigravity Gateway для активации шлюза?", "Перезапуск Gemini", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
				{
					return;
				}
				AntigravityService.KillGeminiProcesses();
				Thread.Sleep(600);
			}
			string text = this.TxtProxyInput.Text.Trim();
			this.SaveCurrentConfig();
			this.BtnLaunchGemini.IsEnabled = false;
			try
			{
				AntigravityService.LaunchGemini(text);
				this.UpdateProcessStatus();
				this.FooterStatus.Text = "Gemini запущен через локальный шлюз.";
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "Не удалось запустить Gemini:\n" + ex.Message, "Ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
			finally
			{
				this.BtnLaunchGemini.IsEnabled = true;
			}
		}

		private void BtnShortcutGemini_Click(object sender, RoutedEventArgs e)
		{
			string text = this.TxtProxyInput.Text.Trim();
			this.SaveCurrentConfig();
			string text2;
			if (AntigravityService.CreateGeminiDesktopShortcut(text, out text2))
			{
				MessageBox.Show(this, "Ярлык Gemini успешно создан на Рабочем столе:\n" + text2 + "\n\nТеперь вы можете запускать Gemini прямо с Рабочего стола!", "Ярлык создан", MessageBoxButton.OK, MessageBoxImage.Asterisk);
				return;
			}
			MessageBox.Show(this, "Не удалось создать ярлык Gemini на Рабочем столе.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}

		private void BtnSettings_Click(object sender, RoutedEventArgs e)
		{
			if (new SettingsWindow
			{
				Owner = this
			}.ShowDialog().GetValueOrDefault())
			{
				this._config = ProxyConfig.Load();
				this.FooterStatus.Text = "Настройки приложения сохранены.";
			}
		}

		private void BtnSupport_Click(object sender, RoutedEventArgs e)
		{
			SupportReminderPolicy.RecordAnswer(this._config, SupportReminderAnswer.Support, DateTime.UtcNow);
			SupportReminderPolicy.OpenSupportUrl();
			this.FooterStatus.Text = "Открыта страница поддержки на Boosty...";
		}

		private async void CheckSupportReminderDelayed()
		{
			await Task.Delay(1500);
			if (base.IsVisible)
			{
				try
				{
					bool flag2;
					bool flag = SupportReminderPolicy.CheckIfDue(this._config, DateTime.UtcNow, out flag2);
					if (flag2)
					{
						this._config.Save();
					}
					if (flag)
					{
						bool flag3 = this._config.support_reminder_stage == 1;
						new SupportReminderWindow(this._config, flag3)
						{
							Owner = this
						}.ShowDialog();
					}
				}
				catch
				{
				}
			}
		}

		private void BtnAbout_Click(object sender, RoutedEventArgs e)
		{
			Window dlg = new Window
			{
				Title = "О программе",
				Owner = this,
				Width = 460,
				SizeToContent = SizeToContent.Height,
				ResizeMode = ResizeMode.NoResize,
				WindowStartupLocation = WindowStartupLocation.CenterOwner,
				ShowInTaskbar = false,
				FontFamily = this.FontFamily
			};
			dlg.SetResourceReference(Control.BackgroundProperty, "BgWindow");
			dlg.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
			dlg.SourceInitialized += delegate { App.ApplyTitleBarTheme(dlg); };

			StackPanel root = new StackPanel { Margin = new Thickness(22, 18, 22, 18) };
			TextBlock title = new TextBlock { Text = "Antigravity Gateway v3.1.0", FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
			title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
			root.Children.Add(title);

			Border card = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 0, 0, 14) };
			card.SetResourceReference(Border.BackgroundProperty, "BgCard");
			card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
			TextBlock body = new TextBlock
			{
				Text = "Лаунчер для запуска Antigravity и Gemini через ВАШЕ любое защищённое соединение (Happ, Hiddify, v2ray, Xray, Clash, Nekoray, Sing-box, AdGuard, WireGuard и др.).\n\n• Изолирует трафик только для Antigravity и Gemini\n• Не включает системный прокси Windows\n• Блокирует утечки DNS / QUIC / WebRTC\n• Работает в трее с минимальной нагрузкой на CPU и ОЗУ\n\n© 2026 Antigravity Gateway Contributors • MIT License",
				TextWrapping = TextWrapping.Wrap,
				FontSize = 12.5,
				LineHeight = 19
			};
			body.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
			card.Child = body;
			root.Children.Add(card);

			Button okBtn = new Button
			{
				Content = "ОК",
				Width = 96,
				Height = 32,
				HorizontalAlignment = HorizontalAlignment.Right,
				IsDefault = true,
				IsCancel = true
			};
			okBtn.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryGreenButton");
			okBtn.Click += delegate { dlg.Close(); };
			root.Children.Add(okBtn);

			dlg.Content = root;
			dlg.ShowDialog();
		}

		private readonly DispatcherTimer _processTimer;

		private ProxyConfig _config;

		private bool _isTesting;

		private LogWindow _logWindow;

		private bool _isHandlingPresetChange;

		private bool _isAmoled = true;
	}
}
