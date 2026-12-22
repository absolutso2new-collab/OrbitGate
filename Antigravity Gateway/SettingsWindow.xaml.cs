using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using AntigravityGateway.Services;
using Microsoft.Win32;

namespace AntigravityGateway
{
	public partial class SettingsWindow : Window
	{
		public SettingsWindow()
		{
			this.InitializeComponent();
			base.SourceInitialized += delegate { App.ApplyTitleBarTheme(this); };
			this._config = ProxyConfig.Load();
			this.TxtExePath.Text = this._config.custom_exe_path ?? "";
			this.TxtGeminiExePath.Text = this._config.custom_gemini_exe_path ?? "";
			this.UpdateCurrentDetectedLabel();
		}

		private void UpdateCurrentDetectedLabel()
		{
			string agPath = string.IsNullOrWhiteSpace(this.TxtExePath.Text) ? AntigravityService.GetAntigravityExePath() : this.TxtExePath.Text.Trim();
			if (File.Exists(agPath))
			{
				this.LblCurrentExeDetected.Text = "Текущий путь: " + agPath + " (найден)";
				this.LblCurrentExeDetected.Foreground = new SolidColorBrush(Color.FromRgb(74, 222, 128));
			}
			else
			{
				this.LblCurrentExeDetected.Text = "Текущий путь: " + agPath + " (НЕ найден)";
				this.LblCurrentExeDetected.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
			}

			string gmPath = string.IsNullOrWhiteSpace(this.TxtGeminiExePath.Text) ? AntigravityService.GetGeminiExePath() : AntigravityService.ResolveGeminiBinary(this.TxtGeminiExePath.Text.Trim());
			if (File.Exists(gmPath))
			{
				this.LblCurrentGeminiExeDetected.Text = "Текущий путь: " + gmPath + " (найден)";
				this.LblCurrentGeminiExeDetected.Foreground = new SolidColorBrush(Color.FromRgb(74, 222, 128));
			}
			else
			{
				this.LblCurrentGeminiExeDetected.Text = "Текущий путь: " + gmPath + " (НЕ найден)";
				this.LblCurrentGeminiExeDetected.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
			}
		}

		private void BtnBrowseExe_Click(object sender, RoutedEventArgs e)
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = "Выберите исполняемый файл Antigravity",
				Filter = "Antigravity.exe|Antigravity.exe;*.exe|Все файлы (*.*)|*.*",
				InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
			};
			if (openFileDialog.ShowDialog(this).GetValueOrDefault())
			{
				this.TxtExePath.Text = openFileDialog.FileName;
				this.UpdateCurrentDetectedLabel();
			}
		}

		private void BtnResetExe_Click(object sender, RoutedEventArgs e)
		{
			this.TxtExePath.Text = "";
			this.UpdateCurrentDetectedLabel();
		}

		private void BtnBrowseGeminiExe_Click(object sender, RoutedEventArgs e)
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = "Выберите исполняемый файл Gemini",
				Filter = "Gemini.exe|Gemini.exe;*.exe|Все файлы (*.*)|*.*",
				InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
			};
			if (openFileDialog.ShowDialog(this).GetValueOrDefault())
			{
				this.TxtGeminiExePath.Text = openFileDialog.FileName;
				this.UpdateCurrentDetectedLabel();
			}
		}

		private void BtnResetGeminiExe_Click(object sender, RoutedEventArgs e)
		{
			this.TxtGeminiExePath.Text = "";
			this.UpdateCurrentDetectedLabel();
		}

		private void BtnSave_Click(object sender, RoutedEventArgs e)
		{
			string text = this.TxtExePath.Text.Trim();
			if (!string.IsNullOrWhiteSpace(text) && !File.Exists(text) && MessageBox.Show(this, "Указанный файл Antigravity не существует:\n" + text + "\n\nВсё равно сохранить этот путь?", "Файл не найден", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) != MessageBoxResult.Yes)
			{
				return;
			}
			string gmText = this.TxtGeminiExePath.Text.Trim();
			if (!string.IsNullOrWhiteSpace(gmText) && !File.Exists(gmText) && MessageBox.Show(this, "Указанный файл Gemini не существует:\n" + gmText + "\n\nВсё равно сохранить этот путь?", "Файл не найден", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) != MessageBoxResult.Yes)
			{
				return;
			}
			this._config.custom_exe_path = text;
			this._config.custom_gemini_exe_path = gmText;
			this._config.Save();
			base.DialogResult = new bool?(true);
			base.Close();
		}

		private void BtnCancel_Click(object sender, RoutedEventArgs e)
		{
			base.DialogResult = new bool?(false);
			base.Close();
		}

		private readonly ProxyConfig _config;
	}
}
