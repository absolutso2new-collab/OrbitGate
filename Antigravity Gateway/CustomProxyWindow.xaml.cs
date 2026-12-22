using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using AntigravityGateway.Models;
using AntigravityGateway.Services;

namespace AntigravityGateway
{
	public partial class CustomProxyWindow : Window
	{
		public string ResultProxyString { get; private set; }

		public CustomProxyWindow(string currentProxyUrl = "")
		{
			this._isUpdatingUi = true;
			this.InitializeComponent();
			base.SourceInitialized += delegate { App.ApplyTitleBarTheme(this); };
			this._isUpdatingUi = false;
			this.LoadFromProxyString(currentProxyUrl);
		}

		private void LoadFromProxyString(string proxyStr)
		{
			this._isUpdatingUi = true;
			try
			{
				ProxyInfo proxyInfo = ProxyParser.Parse(proxyStr);
				if (proxyInfo.IsDirect || !proxyInfo.IsValid)
				{
					if (this.RbHttp != null)
					{
						this.RbHttp.IsChecked = new bool?(true);
					}
					if (this.TxtHost != null)
					{
						this.TxtHost.Text = "";
					}
					if (this.TxtPort != null)
					{
						this.TxtPort.Text = "8080";
					}
					if (this.TxtUsername != null)
					{
						this.TxtUsername.Text = "";
					}
					if (this.TxtPassword != null)
					{
						this.TxtPassword.Password = "";
					}
				}
				else
				{
					if (proxyInfo.Scheme.StartsWith("socks", StringComparison.OrdinalIgnoreCase))
					{
						if (this.RbSocks5 != null)
						{
							this.RbSocks5.IsChecked = new bool?(true);
						}
					}
					else if (proxyInfo.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
					{
						if (this.RbHttps != null)
						{
							this.RbHttps.IsChecked = new bool?(true);
						}
					}
					else if (this.RbHttp != null)
					{
						this.RbHttp.IsChecked = new bool?(true);
					}
					if (this.TxtHost != null)
					{
						this.TxtHost.Text = proxyInfo.Host ?? "";
					}
					if (this.TxtPort != null)
					{
						this.TxtPort.Text = ((proxyInfo.Port > 0) ? proxyInfo.Port.ToString() : "8080");
					}
					if (this.TxtUsername != null)
					{
						this.TxtUsername.Text = proxyInfo.Username ?? "";
					}
					if (this.TxtPassword != null)
					{
						this.TxtPassword.Password = proxyInfo.Password ?? "";
					}
				}
			}
			finally
			{
				this._isUpdatingUi = false;
			}
			this.UpdatePreview();
		}

		private ProxyInfo BuildCurrentProxyInfo()
		{
			if (this.TxtHost == null || this.TxtPort == null || this.TxtUsername == null || this.TxtPassword == null)
			{
				return new ProxyInfo
				{
					IsDirect = false
				};
			}
			string text = "http";
			RadioButton rbSocks = this.RbSocks5;
			if (rbSocks != null && rbSocks.IsChecked.GetValueOrDefault())
			{
				text = "socks5";
			}
			else
			{
				RadioButton rbHttps = this.RbHttps;
				if (rbHttps != null && rbHttps.IsChecked.GetValueOrDefault())
				{
					text = "https";
				}
			}
			string text2 = this.TxtHost.Text;
			string text3 = ((text2 != null) ? text2.Trim() : null) ?? "";
			string text4 = this.TxtPort.Text;
			int num;
			int.TryParse(((text4 != null) ? text4.Trim() : null) ?? "8080", out num);
			string text5 = this.TxtUsername.Text;
			string text6 = ((text5 != null) ? text5.Trim() : null) ?? "";
			string text7 = this.TxtPassword.Password ?? "";
			return new ProxyInfo
			{
				Scheme = text,
				Host = text3,
				Port = ((num > 0) ? num : 8080),
				Username = text6,
				Password = text7,
				IsDirect = false
			};
		}

		private void UpdatePreview()
		{
			if (this._isUpdatingUi || this.LblPreviewString == null)
			{
				return;
			}
			ProxyInfo proxyInfo = this.BuildCurrentProxyInfo();
			if (string.IsNullOrWhiteSpace(proxyInfo.Host))
			{
				this.LblPreviewString.Text = "Итог: (введите адрес сервера)";
				this.LblPreviewString.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
				return;
			}
			this.LblPreviewString.Text = "Итог: " + proxyInfo.ToDisplayString();
			this.LblPreviewString.Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59));
		}

		private void BtnQuickParse_Click(object sender, RoutedEventArgs e)
		{
			string text = this.TxtQuickPaste.Text.Trim();
			if (string.IsNullOrWhiteSpace(text))
			{
				return;
			}
			this.LoadFromProxyString(text);
			this.TxtQuickPaste.Text = "";
		}

		private void Protocol_Changed(object sender, RoutedEventArgs e)
		{
			this.UpdatePreview();
		}

		private void Field_TextChanged(object sender, RoutedEventArgs e)
		{
			this.UpdatePreview();
		}

		private void Field_PasswordChanged(object sender, RoutedEventArgs e)
		{
			this.UpdatePreview();
		}

		private async void BtnTest_Click(object sender, RoutedEventArgs e)
		{
			ProxyInfo proxyInfo = this.BuildCurrentProxyInfo();
			if (string.IsNullOrWhiteSpace(proxyInfo.Host) || proxyInfo.Port <= 0)
			{
				this.ShowBanner("Укажите сервер и порт прокси перед проверкой.", new bool?(false));
			}
			else
			{
				this.BtnTest.IsEnabled = false;
				this.ShowBanner("⏳ Проверка подключения, определение страны и узлов Google Gemini...", null);
				TestResult testResult = await NetworkTester.TestConnectionAsync(proxyInfo.ToCanonicalString());
				this.BtnTest.IsEnabled = true;
				if (testResult.Success && testResult.GoogleOk)
				{
					this.ShowBanner(string.Format("\ud83d\udfe2 Отлично! {0} | Задержка: {1}мс | Google Gemini: доступно ({2}/{3})", new object[] { testResult.LocationDisplay, testResult.LatencyMs, testResult.EndpointsPassed, testResult.EndpointsTotal }), new bool?(true));
				}
				else if (testResult.IsRegionBlocked)
				{
					this.ShowBanner("⚠\ufe0f Прокси работает, но регион " + testResult.CountryName + " заблокирован Google Gemini. Выберите прокси другой страны.", new bool?(false));
				}
				else if (testResult.IsSpamBlocked)
				{
					this.ShowBanner("⚠\ufe0f IP-адрес этого прокси находится в спам-фильтре Google. Попробуйте другой узел.", new bool?(false));
				}
				else
				{
					string text = "✕ Ошибка подключения к прокси: ";
					string text2;
					if ((text2 = testResult.ErrorMessage) == null)
					{
						text2 = testResult.FailureReason ?? "Таймаут или неверные логин/пароль";
					}
					this.ShowBanner(text + text2, new bool?(false));
				}
			}
		}

		private void ShowBanner(string text, bool? isSuccess)
		{
			this.PnlTestStatus.Visibility = Visibility.Visible;
			this.LblTestStatus.Text = text;
			if (isSuccess.GetValueOrDefault())
			{
				this.PnlTestStatus.Background = new SolidColorBrush(Color.FromRgb(236, 253, 245));
				this.PnlTestStatus.BorderBrush = new SolidColorBrush(Color.FromRgb(167, 243, 208));
				this.LblTestStatus.Foreground = new SolidColorBrush(Color.FromRgb(6, 95, 70));
				return;
			}
			bool? flag = isSuccess;
			bool flag2 = false;
			if ((flag.GetValueOrDefault() == flag2) & (flag != null))
			{
				this.PnlTestStatus.Background = new SolidColorBrush(Color.FromRgb(254, 226, 226));
				this.PnlTestStatus.BorderBrush = new SolidColorBrush(Color.FromRgb(254, 205, 205));
				this.LblTestStatus.Foreground = new SolidColorBrush(Color.FromRgb(153, 27, 27));
				return;
			}
			this.PnlTestStatus.Background = new SolidColorBrush(Color.FromRgb(254, 243, 199));
			this.PnlTestStatus.BorderBrush = new SolidColorBrush(Color.FromRgb(253, 230, 138));
			this.LblTestStatus.Foreground = new SolidColorBrush(Color.FromRgb(146, 64, 14));
		}

		private void BtnSave_Click(object sender, RoutedEventArgs e)
		{
			ProxyInfo proxyInfo = this.BuildCurrentProxyInfo();
			if (string.IsNullOrWhiteSpace(proxyInfo.Host) || proxyInfo.Port <= 0)
			{
				MessageBox.Show(this, "Укажите корректный адрес сервера и порт.", "Ошибка ввода", MessageBoxButton.OK, MessageBoxImage.Exclamation);
				return;
			}
			this.ResultProxyString = proxyInfo.ToCanonicalString();
			base.DialogResult = new bool?(true);
			base.Close();
		}

		private void BtnCancel_Click(object sender, RoutedEventArgs e)
		{
			base.DialogResult = new bool?(false);
			base.Close();
		}

		private bool _isUpdatingUi = true;
	}
}
