using System;

namespace AntigravityGateway.Models
{
	public class ProxyInfo
	{
		public string Scheme { get; set; } = "http";


		public string Host { get; set; } = "";


		public int Port { get; set; }

		public string Username { get; set; } = "";


		public string Password { get; set; } = "";


		public bool IsDirect { get; set; }

		public bool HasCredentials => !string.IsNullOrWhiteSpace(Username);

		public bool NeedsBridge
		{
			get
			{
				if (!IsDirect)
				{
					if (NormalizeScheme(Scheme).Equals("http", StringComparison.OrdinalIgnoreCase))
					{
						return HasCredentials;
					}
					return true;
				}
				return false;
			}
		}

		public bool IsValid
		{
			get
			{
				if (!IsDirect)
				{
					if (!string.IsNullOrWhiteSpace(Host) && Port > 0)
					{
						return Port <= 65535;
					}
					return false;
				}
				return true;
			}
		}

		public Uri ToCleanUri()
		{
			if (IsDirect)
			{
				return null;
			}
			string arg = NormalizeScheme(Scheme);
			return new Uri($"{arg}://{Host}:{Port}");
		}

		public string ToChromiumProxyString()
		{
			if (IsDirect)
			{
				return "";
			}
			string arg = NormalizeScheme(Scheme);
			return $"{arg}://{Host}:{Port}";
		}

		public string ToCanonicalString()
		{
			if (IsDirect)
			{
				return "direct";
			}
			string text = NormalizeScheme(Scheme);
			if (HasCredentials)
			{
				string text2 = Uri.EscapeDataString(Username ?? "");
				string text3 = Uri.EscapeDataString(Password ?? "");
				return $"{text}://{text2}:{text3}@{Host}:{Port}";
			}
			return $"{text}://{Host}:{Port}";
		}

		public string ToDisplayString()
		{
			if (IsDirect)
			{
				return "\ud83d\udee1\ufe0f Direct (системное / прямое)";
			}
			string text = NormalizeScheme(Scheme).ToUpperInvariant();
			if (HasCredentials)
			{
				return $"{text}://{Username}:••••••@{Host}:{Port}";
			}
			return $"{text}://{Host}:{Port}";
		}

		public static string NormalizeScheme(string s)
		{
			if (string.IsNullOrWhiteSpace(s))
			{
				return "http";
			}
			string text = s.ToLowerInvariant();
			if (text.StartsWith("socks"))
			{
				return "socks5";
			}
			if (text == "https")
			{
				return "https";
			}
			return "http";
		}
	}
}
