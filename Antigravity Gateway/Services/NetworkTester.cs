using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using AntigravityGateway.Models;

namespace AntigravityGateway.Services
{
	public static class NetworkTester
	{
		public static readonly HashSet<string> BlockedRegions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "RU", "BY", "CN", "HK", "IR", "KP", "CU", "SY", "SD" };

		public static readonly string[] RussianTransitKeywords = new string[10] { "transtelecom", "rostelecom", "megafon", "beeline", "mts", "er-telecom", "dom.ru", "selectel", "yota", "tele2" };

		public static readonly Dictionary<string, string> CountryNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			{ "EE", "Эстония" },
			{ "DE", "Германия" },
			{ "NL", "Нидерланды" },
			{ "US", "США" },
			{ "GB", "Великобритания" },
			{ "FR", "Франция" },
			{ "FI", "Финляндия" },
			{ "SE", "Швеция" },
			{ "PL", "Польша" },
			{ "TR", "Турция" },
			{ "KZ", "Казахстан" },
			{ "GE", "Грузия" },
			{ "AM", "Армения" },
			{ "CH", "Швейцария" },
			{ "AT", "Австрия" },
			{ "CZ", "Чехия" },
			{ "ES", "Испания" },
			{ "IT", "Италия" },
			{ "SG", "Сингапур" },
			{ "JP", "Япония" },
			{ "CA", "Канада" },
			{ "AE", "ОАЭ" },
			{ "CY", "Кипр" },
			{ "LT", "Литва" },
			{ "LV", "Латвия" },
			{ "MD", "Молдова" },
			{ "UA", "Украина" },
			{ "NO", "Норвегия" },
			{ "DK", "Дания" },
			{ "RO", "Румыния" },
			{ "BG", "Болгария" },
			{ "RS", "Сербия" },
			{ "HU", "Венгрия" },
			{ "SK", "Словакия" },
			{ "SI", "Словения" },
			{ "HR", "Хорватия" },
			{ "GR", "Греция" },
			{ "PT", "Португалия" },
			{ "IE", "Ирландия" },
			{ "IS", "Исландия" },
			{ "IL", "Израиль" },
			{ "IN", "Индия" },
			{ "KR", "Южная Корея" },
			{ "AU", "Австралия" },
			{ "BR", "Бразилия" },
			{ "AR", "Аргентина" },
			{ "RU", "Россия" }
		};

		public static readonly List<ProxyPreset> CommonPresets = new List<ProxyPreset>
		{
			new ProxyPreset
			{
				Title = "Happ / Xray / v2rayN (HTTP: 10809)",
				Url = "http://127.0.0.1:10809",
				Host = "127.0.0.1",
				Port = 10809
			},
			new ProxyPreset
			{
				Title = "Happ / Xray / v2rayN (SOCKS5: 10808)",
				Url = "socks5://127.0.0.1:10808",
				Host = "127.0.0.1",
				Port = 10808
			},
			new ProxyPreset
			{
				Title = "Clash / Mihomo / FlClash (HTTP: 7890)",
				Url = "http://127.0.0.1:7890",
				Host = "127.0.0.1",
				Port = 7890
			},
			new ProxyPreset
			{
				Title = "Nekoray / Hiddify (HTTP: 2081)",
				Url = "http://127.0.0.1:2081",
				Host = "127.0.0.1",
				Port = 2081
			},
			new ProxyPreset
			{
				Title = "Sing-box / Hiddify (SOCKS: 2080)",
				Url = "socks5://127.0.0.1:2080",
				Host = "127.0.0.1",
				Port = 2080
			},
			new ProxyPreset
			{
				Title = "Shadowsocks / Outline (SOCKS: 1080)",
				Url = "socks5://127.0.0.1:1080",
				Host = "127.0.0.1",
				Port = 1080
			},
			new ProxyPreset
			{
				Title = "\ud83c\udf10 Свой прокси (ввести вручную)...",
				Url = "custom",
				Host = "",
				Port = 0
			}
		};

		public static string GetFlagEmoji(string countryCode)
		{
			if (string.IsNullOrWhiteSpace(countryCode) || countryCode.Length != 2)
			{
				return "\ud83c\udf0d";
			}
			countryCode = countryCode.ToUpperInvariant();
			try
			{
				int utf = 127462 + (countryCode[0] - 65);
				return string.Concat(str1: char.ConvertFromUtf32(127462 + (countryCode[1] - 65)), str0: char.ConvertFromUtf32(utf));
			}
			catch
			{
				return "\ud83c\udf0d";
			}
		}

		public static async Task<bool> IsPortOpenAsync(string host, int port, int timeoutMs = 300)
		{
			try
			{
				using TcpClient client = new TcpClient();
				Task connectTask = client.ConnectAsync(host, port);
				Task task = Task.Delay(timeoutMs);
				return await Task.WhenAny(connectTask, task) == connectTask && client.Connected;
			}
			catch
			{
				return false;
			}
		}

		public static async Task<AutoDetectResult> DetectBestGatewayAsync()
		{
			AutoDetectResult result = new AutoDetectResult();
			ProxyPreset foundLocalPreset = null;
			foreach (ProxyPreset preset in CommonPresets)
			{
				if (!preset.IsDirect && await IsPortOpenAsync(preset.Host, preset.Port, 200))
				{
					foundLocalPreset = preset;
					break;
				}
			}
			TestResult localTest = null;
			if (foundLocalPreset != null)
			{
				try
				{
					localTest = await TestConnectionAsync(foundLocalPreset.Url);
					if (localTest.Success && (localTest.GoogleOk || !localTest.IsRegionBlocked))
					{
						result.Found = true;
						result.Preset = foundLocalPreset;
						result.Test = localTest;
						result.IsLocalProxyWorking = true;
						result.Message = "Обнаружен активный клиент: " + foundLocalPreset.Title + " (" + localTest.LocationDisplay + ")";
						return result;
					}
				}
				catch
				{
				}
			}
			result.Found = false;
			result.Test = localTest;
			if (foundLocalPreset != null && localTest != null && (!localTest.GoogleOk || localTest.IsRegionBlocked))
			{
				result.Message = "Порт клиента " + foundLocalPreset.Title + " открыт, но доступ к Google Gemini отсутствует (" + (localTest.FailureReason ?? "сбой соединения") + ").";
			}
			else
			{
				result.Message = "Активные локальные прокси-клиенты не найдены. Прямое подключение отключено для защиты от утечки реального IP.";
			}
			return result;
		}

		public static async Task<ProxyPreset> DetectActiveLocalProxyAsync()
		{
			AutoDetectResult autoDetectResult = await DetectBestGatewayAsync();
			return autoDetectResult.Found ? autoDetectResult.Preset : null;
		}

		public static async Task<TestResult> TestConnectionAsync(string proxyUrl)
		{
			ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
			TestResult res = new TestResult();
			ProxyInfo proxyInfo = ProxyParser.Parse(proxyUrl);
			bool isDirect = proxyInfo.IsDirect;
			Stopwatch sw = Stopwatch.StartNew();
			if (isDirect)
			{
				sw.Stop();
				res.Success = false;
				res.ErrorMessage = "Прямое подключение отключено для защиты вашего реального IP. Укажите прокси.";
				res.LatencyMs = (int)sw.ElapsedMilliseconds;
				return res;
			}
			if (!proxyInfo.IsValid)
			{
				sw.Stop();
				res.Success = false;
				res.ErrorMessage = "Неверный формат адреса прокси. Пример: 185.220.101.5:8080 или IP:PORT:USER:PASS";
				res.LatencyMs = (int)sw.ElapsedMilliseconds;
				return res;
			}
			using (ProxyBridge testBridge = new ProxyBridge())
			{
				_ = 3;
				try
				{
					HttpClientHandler val = new HttpClientHandler();
					if (!isDirect)
					{
						if (proxyInfo.NeedsBridge)
						{
							int num = testBridge.Start(proxyInfo, 0);
							if (num <= 0)
							{
								sw.Stop();
								res.Success = false;
								res.ErrorMessage = "Не удалось запустить локальный мост для прокси.";
								res.LatencyMs = (int)sw.ElapsedMilliseconds;
								return res;
							}
							val.Proxy = new WebProxy($"http://127.0.0.1:{num}");
							val.UseProxy = true;
						}
						else
						{
							WebProxy webProxy = new WebProxy(proxyInfo.ToCleanUri());
							if (proxyInfo.HasCredentials)
							{
								webProxy.Credentials = new NetworkCredential(proxyInfo.Username, proxyInfo.Password);
							}
							val.Proxy = webProxy;
							val.UseProxy = true;
							val.PreAuthenticate = true;
						}
					}
					else
					{
						val.UseProxy = false;
					}
					HttpClient client = new HttpClient((HttpMessageHandler)(object)val)
					{
						Timeout = TimeSpan.FromSeconds(6.0)
					};
					try
					{
						client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
						client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9");
						bool geoResolved = false;
						try
						{
							string[] array = new string[4] { "https://ipwho.is/", "https://ipinfo.io/json", "http://ip-api.com/json/", "https://ipapi.co/json/" };
							string[] array2 = array;
							foreach (string text in array2)
							{
								try
								{
									using (CancellationTokenSource geoCts = new CancellationTokenSource(TimeSpan.FromSeconds(3.0)))
									{
										HttpResponseMessage val2 = await client.GetAsync(text, geoCts.Token);
										if (val2.IsSuccessStatusCode && ParseGeoResponse(await val2.Content.ReadAsStringAsync(), res))
										{
											geoResolved = true;
											break;
										}
									}
									continue;
								}
								catch
								{
									continue;
								}
							}
						}
						catch
						{
						}
						if (!geoResolved)
						{
							res.Ip = "—";
							res.CountryCode = "—";
							res.CountryName = "Локация не определена";
							res.Flag = "\ud83c\udf10";
							res.LocationDisplay = "\ud83c\udf10 Локация не определена (гео-сервер недоступен)";
						}
						if (geoResolved && !string.IsNullOrEmpty(res.CountryCode) && BlockedRegions.Contains(res.CountryCode))
						{
							sw.Stop();
							res.LatencyMs = (int)sw.ElapsedMilliseconds;
							res.Success = true;
							res.IsRegionBlocked = true;
							res.GoogleOk = false;
							res.FailureReason = "Страна IP: " + res.CountryName + " (" + res.CountryCode + "); возможны региональные ограничения. Это оценка по геолокации, а не ответ модели.";
							return res;
						}
						string[] russianTransitKeywords;
						if (geoResolved)
						{
							string text2 = res.Org?.ToLowerInvariant() ?? "";
							russianTransitKeywords = RussianTransitKeywords;
							foreach (string value in russianTransitKeywords)
							{
								if (text2.Contains(value))
								{
									sw.Stop();
									res.LatencyMs = (int)sw.ElapsedMilliseconds;
									res.Success = true;
									res.IsRegionBlocked = true;
									res.GoogleOk = false;
									res.FailureReason = "Геосервис сообщил российского провайдера: " + res.Org + ". Возможны ограничения; генерация не проверялась.";
									return res;
								}
							}
						}
						int googleLatency = 0;
						try
						{
							Stopwatch antiSw = Stopwatch.StartNew();
							HttpResponseMessage val3 = await client.GetAsync("https://www.google.com/generate_204");
							antiSw.Stop();
							googleLatency = (int)antiSw.ElapsedMilliseconds;
							if (val3.StatusCode == (HttpStatusCode)429)
							{
								goto IL_06d2;
							}
							HttpRequestMessage requestMessage = val3.RequestMessage;
							if (((requestMessage == null) ? null : requestMessage.RequestUri?.ToString().Contains("sorry")).GetValueOrDefault())
							{
								goto IL_06d2;
							}
							goto end_IL_05e2;
							IL_06d2:
							sw.Stop();
							res.LatencyMs = googleLatency;
							res.Success = true;
							res.IsSpamBlocked = true;
							res.GoogleOk = false;
							res.FailureReason = "Google вернул 429 или страницу капчи при анонимной проверке. Доступность модели не проверялась.";
							return res;
							end_IL_05e2:;
						}
						catch (Exception)
						{
						}
						string[] endpoints = new string[5] { "https://oauth2.googleapis.com", "https://cloudaicompanion.googleapis.com", "https://aicode.googleapis.com", "https://generativelanguage.googleapis.com", "https://daily-cloudcode-pa.googleapis.com" };
						res.EndpointsTotal = endpoints.Length;
						int passed = 0;
						string endpointError = null;
						List<Task> list = new List<Task>();
						russianTransitKeywords = endpoints;
						foreach (string ep in russianTransitKeywords)
						{
							list.Add(Task.Run(async delegate
							{
								try
								{
									using CancellationTokenSource epCts = new CancellationTokenSource(TimeSpan.FromSeconds(5.0));
									int statusCode = (int)(await client.GetAsync(ep, epCts.Token)).StatusCode;
									if (statusCode < 500 && statusCode != 429)
									{
										Interlocked.Increment(ref passed);
									}
									else if (statusCode == 429)
									{
										endpointError = "Сервер Google AI отклонил запрос по лимиту (429) на " + ep;
									}
								}
								catch (Exception ex3)
								{
									endpointError = "Сбой SSL/таймаут связи с " + ep + ": " + ex3.Message;
								}
							}));
						}
						await Task.WhenAll(list);
						sw.Stop();
						res.EndpointsPassed = passed;
						res.LatencyMs = (int)((googleLatency > 0) ? googleLatency : sw.ElapsedMilliseconds);
						if (passed > 0)
						{
							res.Success = true;
							if (passed == endpoints.Length)
							{
								res.GoogleOk = true;
							}
							else
							{
								res.GoogleOk = true;
								res.FailureReason = endpointError ?? $"Ответили {passed} из {endpoints.Length} AI-узлов Google.";
							}
							if (!geoResolved)
							{
								res.LocationDisplay = $"\ud83c\udf10 Google AI узлы доступны ({passed}/{endpoints.Length})";
							}
						}
						else
						{
							res.Success = false;
							res.GoogleOk = false;
							res.ErrorMessage = endpointError ?? "Шлюз не может связаться с серверами Google Gemini (таймаут или блокировка узла).";
							res.FailureReason = res.ErrorMessage;
						}
					}
					finally
					{
						if (client != null)
						{
							((IDisposable)client).Dispose();
						}
					}
				}
				catch (Exception ex2)
				{
					sw.Stop();
					res.Success = false;
					res.ErrorMessage = "Сбой соединения (" + ex2.Message + "). Проверьте адрес прокси или активность узла (возможна блокировка провайдера/РКН).";
					res.LatencyMs = (int)sw.ElapsedMilliseconds;
				}
			}
			return res;
		}

		private static bool ParseGeoResponse(string json, TestResult res)
		{
			if (string.IsNullOrWhiteSpace(json))
			{
				return false;
			}
			try
			{
				Dictionary<string, object> dictionary = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
				if (dictionary == null)
				{
					return false;
				}
				string text = null;
				if (dictionary.ContainsKey("ip") && dictionary["ip"] != null)
				{
					text = dictionary["ip"].ToString();
				}
				else if (dictionary.ContainsKey("query") && dictionary["query"] != null)
				{
					text = dictionary["query"].ToString();
				}
				if (string.IsNullOrWhiteSpace(text))
				{
					return false;
				}
				res.Ip = text.Trim();
				string text2 = null;
				if (dictionary.ContainsKey("country_code") && dictionary["country_code"] != null)
				{
					text2 = dictionary["country_code"].ToString();
				}
				else if (dictionary.ContainsKey("countryCode") && dictionary["countryCode"] != null)
				{
					text2 = dictionary["countryCode"].ToString();
				}
				else if (dictionary.ContainsKey("country") && dictionary["country"] != null && dictionary["country"].ToString().Length == 2)
				{
					text2 = dictionary["country"].ToString();
				}
				res.CountryCode = text2?.Trim().ToUpperInvariant() ?? "—";
				res.City = ((!dictionary.ContainsKey("city")) ? "" : (dictionary["city"]?.ToString() ?? ""));
				res.Region = ((!dictionary.ContainsKey("region")) ? ((!dictionary.ContainsKey("regionName")) ? "" : (dictionary["regionName"]?.ToString() ?? "")) : (dictionary["region"]?.ToString() ?? ""));
				if (dictionary.ContainsKey("org") && dictionary["org"] != null)
				{
					res.Org = dictionary["org"].ToString();
				}
				else if (dictionary.ContainsKey("connection") && dictionary["connection"] is Dictionary<string, object> dictionary2)
				{
					if (dictionary2.ContainsKey("org") && dictionary2["org"] != null)
					{
						res.Org = dictionary2["org"].ToString();
					}
					else if (dictionary2.ContainsKey("isp") && dictionary2["isp"] != null)
					{
						res.Org = dictionary2["isp"].ToString();
					}
				}
				else if (dictionary.ContainsKey("isp") && dictionary["isp"] != null)
				{
					res.Org = dictionary["isp"].ToString();
				}
				res.Flag = GetFlagEmoji(res.CountryCode);
				if (!string.IsNullOrEmpty(res.CountryCode) && CountryNames.TryGetValue(res.CountryCode, out var value))
				{
					res.CountryName = value;
				}
				else if (dictionary.ContainsKey("country") && dictionary["country"] != null && dictionary["country"].ToString().Length > 2)
				{
					res.CountryName = dictionary["country"].ToString();
				}
				else
				{
					res.CountryName = res.CountryCode;
				}
				List<string> list = new List<string>();
				if (!string.IsNullOrEmpty(res.CountryName) && res.CountryName != "—")
				{
					list.Add(res.CountryName);
				}
				if (!string.IsNullOrEmpty(res.City) && !res.City.Equals(res.CountryName, StringComparison.OrdinalIgnoreCase))
				{
					list.Add(res.City);
				}
				string text3 = string.Join(", ", list);
				if (!string.IsNullOrEmpty(res.CountryCode) && res.CountryCode != "—")
				{
					text3 = text3 + " (" + res.CountryCode + ")";
				}
				res.LocationDisplay = (res.Flag + " " + text3).Trim();
				return true;
			}
			catch
			{
				return false;
			}
		}
	}
}
