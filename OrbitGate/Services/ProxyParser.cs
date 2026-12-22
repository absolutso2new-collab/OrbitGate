using System;
using System.Text.RegularExpressions;
using AntigravityGateway.Models;

namespace AntigravityGateway.Services
{
	public static class ProxyParser
	{
		public static ProxyInfo Parse(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return new ProxyInfo
				{
					IsDirect = true
				};
			}
			string text = raw.Trim().TrimEnd('/');
			if (text.Equals("direct", StringComparison.OrdinalIgnoreCase))
			{
				return new ProxyInfo
				{
					IsDirect = true
				};
			}
			string scheme = "http";
			Match match = Regex.Match(text, "^(?<sc>[a-zA-Z0-9]+):\\/\\/", RegexOptions.IgnoreCase);
			if (match.Success)
			{
				string text2 = match.Groups["sc"].Value.ToLowerInvariant();
				scheme = (text2.StartsWith("socks") ? "socks5" : ((!(text2 == "https")) ? "http" : "https"));
				text = text.Substring(match.Length).Trim();
			}
			string username = "";
			string password = "";
			string host = "";
			int result = 0;
			int num = text.LastIndexOf('@');
			if (num > 0)
			{
				string text3 = text.Substring(0, num);
				string raw2 = text.Substring(num + 1);
				int num2 = text3.IndexOf(':');
				if (num2 >= 0)
				{
					username = Uri.UnescapeDataString(text3.Substring(0, num2));
					password = Uri.UnescapeDataString(text3.Substring(num2 + 1));
				}
				else
				{
					username = Uri.UnescapeDataString(text3);
				}
				ParseHostPort(raw2, out host, out result);
			}
			else
			{
				string[] array = text.Split(':');
				if (array.Length == 4)
				{
					host = array[0].Trim();
					int.TryParse(array[1].Trim(), out result);
					username = array[2].Trim();
					password = array[3].Trim();
				}
				else if (array.Length == 2)
				{
					host = array[0].Trim();
					int.TryParse(array[1].Trim(), out result);
				}
				else if (array.Length == 3)
				{
					host = array[0].Trim();
					int.TryParse(array[1].Trim(), out result);
					username = array[2].Trim();
				}
				else
				{
					try
					{
						Uri uri = new Uri("http://" + text);
						host = uri.Host;
						result = ((uri.Port > 0) ? uri.Port : 80);
						if (!string.IsNullOrEmpty(uri.UserInfo))
						{
							string[] array2 = uri.UserInfo.Split(':');
							username = array2[0];
							if (array2.Length > 1)
							{
								password = array2[1];
							}
						}
					}
					catch
					{
						host = text;
						result = 8080;
					}
				}
			}
			return new ProxyInfo
			{
				Scheme = scheme,
				Host = host,
				Port = ((result > 0) ? result : 8080),
				Username = username,
				Password = password,
				IsDirect = false
			};
		}

		private static void ParseHostPort(string raw, out string host, out int port)
		{
			host = raw;
			port = 8080;
			int num = raw.LastIndexOf(':');
			if (num >= 0 && num < raw.Length - 1)
			{
				host = raw.Substring(0, num).Trim();
				if (int.TryParse(raw.Substring(num + 1).Trim(), out var result))
				{
					port = result;
				}
			}
		}
	}
}
