using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AntigravityGateway.Services;

namespace AntigravityGateway
{
	public partial class SupportReminderWindow : Window
	{
		public SupportReminderWindow(ProxyConfig config, bool isFinal)
		{
			this.InitializeComponent();
			this._config = config;
			this._isFinal = isFinal;
			if (this._isFinal)
			{
				base.Title = "Последнее напоминание";
				this.LblTitle.Text = "Последнее напоминание";
				this.LblMessage.Text = "Это последнее предложение поддержать независимого разработчика. После ответа напоминания больше не появятся.";
				this.LblNote.Text = "Спасибо, что пользуетесь Antigravity Gateway.";
				this.BtnLater.Content = "Больше не показывать";
			}
		}

		private void BtnSupport_Click(object sender, RoutedEventArgs e)
		{
			SupportReminderPolicy.RecordAnswer(this._config, SupportReminderAnswer.Support, DateTime.UtcNow);
			SupportReminderPolicy.OpenSupportUrl();
			base.Close();
		}

		private void BtnAlreadySupported_Click(object sender, RoutedEventArgs e)
		{
			SupportReminderPolicy.RecordAnswer(this._config, SupportReminderAnswer.AlreadySupported, DateTime.UtcNow);
			base.Close();
		}

		private void BtnLater_Click(object sender, RoutedEventArgs e)
		{
			SupportReminderPolicy.RecordAnswer(this._config, SupportReminderAnswer.Later, DateTime.UtcNow);
			base.Close();
		}

		private readonly ProxyConfig _config;

		private readonly bool _isFinal;
	}
}
