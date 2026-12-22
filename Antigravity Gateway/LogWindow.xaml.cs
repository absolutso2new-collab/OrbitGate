using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using AntigravityGateway.Services;

namespace AntigravityGateway
{
	public partial class LogWindow : Window
	{
		public LogWindow(Func<string> networkSummary)
		{
			this.InitializeComponent();
			base.SourceInitialized += delegate { App.ApplyTitleBarTheme(this); };
			this._networkSummary = networkSummary;
			this.RefreshLog();
			LocalRelayService.Instance.OnDiagnostic += this.DiagnosticChanged;
			this._refreshTimer = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(1.0)
			};
			this._refreshTimer.Tick += delegate(object s, EventArgs e)
			{
				this.RefreshLog();
			};
			this._refreshTimer.Start();
			base.Closed += delegate(object s, EventArgs e)
			{
				this._refreshTimer.Stop();
				LocalRelayService.Instance.OnDiagnostic -= this.DiagnosticChanged;
			};
		}

		private void DiagnosticChanged(RelayDiagnostic diagnostic)
		{
			if (!base.Dispatcher.HasShutdownStarted)
			{
				base.Dispatcher.BeginInvoke(new Action(this.RefreshLog), Array.Empty<object>());
			}
		}

		private void RefreshLog()
		{
			string text = "АНОНИМНАЯ ПРОВЕРКА СОЕДИНЕНИЯ\n" + this._networkSummary() + "\nГенерация этой проверкой не подтверждается.\n\n" + LocalRelayService.Instance.GetDiagnosticLog();
			if (this.LogText.Text == text)
			{
				return;
			}
			bool flag = !this.LogText.IsKeyboardFocusWithin && this.LogText.VerticalOffset + this.LogText.ViewportHeight >= this.LogText.ExtentHeight - 2.0;
			double verticalOffset = this.LogText.VerticalOffset;
			int selectionStart = this.LogText.SelectionStart;
			int selectionLength = this.LogText.SelectionLength;
			this.LogText.Text = text;
			this.LogText.Select(Math.Min(selectionStart, text.Length), Math.Min(selectionLength, Math.Max(0, text.Length - selectionStart)));
			if (flag)
			{
				this.LogText.ScrollToEnd();
				return;
			}
			this.LogText.ScrollToVerticalOffset(verticalOffset);
		}

		private void CopyLog_Click(object sender, RoutedEventArgs e)
		{
			this.RefreshLog();
			try
			{
				Clipboard.SetText(this.LogText.Text);
				this.CopyStatus.Text = "Лог скопирован в буфер обмена.";
			}
			catch (ExternalException)
			{
				this.CopyStatus.Text = "Буфер обмена занят. Нажмите «Скопировать лог» ещё раз.";
			}
		}

		private void Close_Click(object sender, RoutedEventArgs e)
		{
			base.Close();
		}

		private readonly Func<string> _networkSummary;

		private readonly DispatcherTimer _refreshTimer;
	}
}
