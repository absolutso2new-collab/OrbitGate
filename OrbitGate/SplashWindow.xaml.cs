using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using AntigravityGateway.Models;
using AntigravityGateway.Services;

namespace AntigravityGateway
{
	public partial class SplashWindow : Window
	{
		public SplashWindow(bool launchGemini = false)
		{
			this._launchGemini = launchGemini;
			this.InitializeComponent();
			this._config = ProxyConfig.Load();
			this._targetUrl = this._config.proxy_url;
			base.Loaded += async delegate(object s, RoutedEventArgs e)
			{
				await this.StartVerificationAndLaunchAsync();
			};
		}

		private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
		{
			if (e.LeftButton == MouseButtonState.Pressed)
			{
				base.DragMove();
			}
		}

		private async Task StartVerificationAndLaunchAsync()
		{
			if (!this._isScanning)
			{
				this._isScanning = true;
				this.SetScanningState();
				string text;
				if ((text = this._targetUrl) == null)
				{
					text = this._config.proxy_url ?? "http://127.0.0.1:10809";
				}
				string url = text;
				bool flag = string.IsNullOrWhiteSpace(url) || url.Trim().Equals("direct", StringComparison.OrdinalIgnoreCase);
				this.TxtStatusDetails.Text = (flag ? "Тестирование прямого подключения / защищённого соединения..." : ("Тестирование прокси: " + url + "..."));
				try
				{
					TestResult testResult = await NetworkTester.TestConnectionAsync(url);
					TestResult res = testResult;
					if (!res.Success || !res.GoogleOk || res.IsRegionBlocked || res.IsSpamBlocked)
					{
						AutoDetectResult autoDetectResult = await NetworkTester.DetectBestGatewayAsync();
						if (autoDetectResult.Found && autoDetectResult.Preset != null && autoDetectResult.Test != null && autoDetectResult.Test.GoogleOk && !autoDetectResult.Test.IsRegionBlocked)
						{
							url = autoDetectResult.Preset.Url;
							this._targetUrl = url;
							this._config.proxy_url = url;
							this._config.Save();
							res = autoDetectResult.Test;
						}
					}
					if (res.Success && (res.GoogleOk || !res.IsRegionBlocked))
					{
						this.TxtStatusIcon.Text = "✅";
						this.TxtStatusTitle.Text = "✓ Соединение проверено! Запуск...";
						this.TxtStatusDetails.Text = string.Format("{0} • Пинг: {1} ms", res.LocationDisplay, res.LatencyMs);
						this.PnlHintBanner.Visibility = Visibility.Collapsed;
						if (this._launchGemini ? AntigravityService.IsGeminiRunning() : AntigravityService.IsAntigravityRunning())
						{
							this.ShowRunningState(url);
							return;
						}
						await Task.Delay(350);
						try
						{
							if (this._launchGemini)
							{
								AntigravityService.LaunchGemini(url);
							}
							else
							{
								AntigravityService.LaunchAntigravity(url);
							}
							((App)Application.Current).KeepGatewayAlive(this);
							base.Close();
							return;
						}
						catch (Exception ex)
						{
							this.ShowFailureState(this._launchGemini ? "Не удалось запустить Gemini" : "Не удалось запустить Antigravity", ex.Message);
							goto IL_0438;
						}
					}
					if (res.IsRegionBlocked)
					{
						this.ShowFailureState("Регион заблокирован Google Gemini (" + res.CountryName + ")", res.FailureReason ?? "Текущий IP-адрес находится под ограничениями Google. Включите клиент или защищённое соединение.");
					}
					else if (res.IsSpamBlocked)
					{
						this.ShowFailureState("Сервер заблокирован фильтром Google", res.FailureReason ?? "IP-адрес в спам-базе. Смените узел в прокси-клиенте.");
					}
					else if (!res.Success)
					{
						this.ShowFailureState("Шлюз недоступен или порт закрыт", "Не удалось подключиться к адресу " + url + ". Клиент не запущен или порт изменен.");
					}
					else
					{
						this.ShowFailureState("Доступ к серверам Google ограничен", res.FailureReason ?? "Не все узлы Google AI ответили на запрос.");
					}
					IL_0438:
					res = null;
				}
				catch (Exception ex2)
				{
					this.ShowFailureState("Сбой проверки соединения", ex2.Message);
				}
				finally
				{
					this._isScanning = false;
				}
			}
		}

		private void SetScanningState()
		{
			this.TxtStatusIcon.Text = "⏳";
			this.TxtStatusTitle.Text = "Проверка подключения к шлюзу...";
			this.PnlHintBanner.Visibility = Visibility.Collapsed;
			this.BtnSettings.Visibility = Visibility.Collapsed;
			this.BtnRetry.Visibility = Visibility.Collapsed;
			this.BtnLaunchAnyway.Visibility = Visibility.Collapsed;
			this.BtnCancelScan.Visibility = Visibility.Visible;
			this.BtnCancelScan.Content = "Отмена";
		}

		private void ShowFailureState(string title, string details)
		{
			this.TxtStatusIcon.Text = "⚠\ufe0f";
			this.TxtStatusTitle.Text = title;
			this.TxtStatusDetails.Text = details;
			this.TxtHintText.Text = "\ud83d\udca1 Включите защищённое соединение или запустите клиент (Happ, Hiddify, Clash).";
			this.PnlHintBanner.Visibility = Visibility.Visible;
			this.BtnSettings.Visibility = Visibility.Visible;
			this.BtnRetry.Visibility = Visibility.Visible;
			this.BtnLaunchAnyway.Content = "\ud83d\ude80 Запустить всё равно";
			this.BtnLaunchAnyway.Visibility = Visibility.Visible;
			this.BtnCancelScan.Visibility = Visibility.Collapsed;
		}

		private void ShowRunningState(string url)
		{
			this.TxtStatusIcon.Text = "⚠\ufe0f";
			this.TxtStatusTitle.Text = this._launchGemini ? "Gemini уже запущен в системе" : "Antigravity уже запущен в системе";
			this.TxtStatusDetails.Text = "Для применения параметров прокси рекомендуется перезапустить приложение.";
			this.PnlHintBanner.Visibility = Visibility.Collapsed;
			this.BtnLaunchAnyway.Content = "\ud83d\udd04 Перезапустить";
			this.BtnLaunchAnyway.Visibility = Visibility.Visible;
			this.BtnSettings.Visibility = Visibility.Visible;
			this.BtnRetry.Visibility = Visibility.Collapsed;
			this.BtnCancelScan.Visibility = Visibility.Visible;
			this.BtnCancelScan.Content = "Отмена";
		}

		private void BtnSettings_Click(object sender, RoutedEventArgs e)
		{
			new MainWindow().Show();
			base.Close();
		}

		private async void BtnRetry_Click(object sender, RoutedEventArgs e)
		{
			await this.StartVerificationAndLaunchAsync();
		}

		private void BtnLaunchAnyway_Click(object sender, RoutedEventArgs e)
		{
			if (this._launchGemini)
			{
				if (AntigravityService.IsGeminiRunning())
				{
					AntigravityService.KillGeminiProcesses();
				}
			}
			else if (AntigravityService.IsAntigravityRunning())
			{
				AntigravityService.KillAntigravityProcesses();
			}
			string text;
			if ((text = this._targetUrl) == null)
			{
				text = this._config.proxy_url ?? "http://127.0.0.1:10809";
			}
			string text2 = text;
			try
			{
				if (this._launchGemini)
				{
					AntigravityService.LaunchGemini(text2);
				}
				else
				{
					AntigravityService.LaunchAntigravity(text2);
				}
				((App)Application.Current).KeepGatewayAlive(this);
				base.Close();
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "Ошибка запуска: " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
		}

		private void BtnClose_Click(object sender, RoutedEventArgs e)
		{
			ProxyBridge.Instance.Stop();
			Application.Current.Shutdown();
		}

		private readonly ProxyConfig _config;

		private bool _isScanning;

		private string _targetUrl;

		private readonly bool _launchGemini;
	}
}
