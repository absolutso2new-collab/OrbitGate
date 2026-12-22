using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using AntigravityGateway.Models;

namespace AntigravityGateway.Services
{
	public class LocalRelayService : IDisposable
	{
		private sealed class RelayClient
		{
			public HttpClient Http;

			public int Requests;

			public bool Retired;
		}

		private static readonly Lazy<LocalRelayService> _lazyInstance = new Lazy<LocalRelayService>(() => new LocalRelayService());

		public const string DefaultUpstreamBase = "https://daily-cloudcode-pa.googleapis.com";

		public const int DefaultPort = 8585;

		private HttpListener _listener;

		private RelayClient _client;

		private bool _isRunning;

		private string _activeProxyUrl;

		private readonly object _lock = new object();

		private int _activeRequests;

		private readonly Queue<string> _diagnosticLog = new Queue<string>();

		private readonly Queue<RelayDiagnostic> _recentErrors = new Queue<RelayDiagnostic>();

		public static LocalRelayService Instance => _lazyInstance.Value;

		public int CurrentPort { get; private set; } = 8585;


		public bool IsRunning => _isRunning;

		public RelayDiagnostic LastGeneration { get; private set; }

		public RelayDiagnostic LastServiceRequest { get; private set; }

		public RelayDiagnostic[] RecentErrors
		{
			get
			{
				lock (_lock)
				{
					return _recentErrors.ToArray();
				}
			}
		}

		public static bool EnableDebugDump => File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug.flag"));

		public event Action<string> OnLog;

		public event Action<RelayDiagnostic> OnDiagnostic;

		private void RetireClient(RelayClient client)
		{
			if (client != null)
			{
				client.Retired = true;
				if (client.Requests == 0)
				{
					((HttpMessageInvoker)client.Http).Dispose();
				}
			}
		}

		public bool UpdateProxy(string proxyUrl)
		{
			lock (_lock)
			{
				if (!_isRunning)
				{
					return false;
				}
				if (_activeProxyUrl == proxyUrl)
				{
					return true;
				}
				RelayClient client = BuildHttpClient(proxyUrl);
				RelayClient client2 = _client;
				_client = client;
				_activeProxyUrl = proxyUrl;
				ResetDiagnostics();
				RetireClient(client2);
				Log("[Relay] Выходной прокси применён без перезапуска Antigravity.");
				return true;
			}
		}

		public bool TryTrimWorkingSetWhenIdle(out bool succeeded)
		{
			lock (_lock)
			{
				succeeded = false;
				if (_activeRequests != 0)
				{
					return false;
				}
				succeeded = MemoryTrimmer.TryTrimCurrentProcess();
				return true;
			}
		}

		private void PublishDiagnostic(RelayDiagnostic diagnostic, RelayClient client)
		{
			lock (_lock)
			{
				if (client.Retired)
				{
					return;
				}
				_diagnosticLog.Enqueue(diagnostic.Time.ToString("yyyy-MM-dd ") + diagnostic.Display);
				while (_diagnosticLog.Count > 200)
				{
					_diagnosticLog.Dequeue();
				}
				if (diagnostic.IsGeneration)
				{
					LastGeneration = diagnostic;
				}
				else
				{
					LastServiceRequest = diagnostic;
				}
				if (diagnostic.IsError)
				{
					_recentErrors.Enqueue(diagnostic);
					while (_recentErrors.Count > 10)
					{
						_recentErrors.Dequeue();
					}
				}
			}
			try
			{
				this.OnDiagnostic?.Invoke(diagnostic);
			}
			catch
			{
			}
			Log("[Relay status] " + diagnostic.Display.Replace("\n", " | "));
		}

		public string GetDiagnosticLog()
		{
			lock (_lock)
			{
				return "ГЕНЕРАЦИЯ\n" + (LastGeneration?.Display ?? "Запросов ещё не было на этом маршруте.") + "\n\nСЛУЖЕБНЫЙ ЗАПРОС\n" + (LastServiceRequest?.Display ?? "Запросов ещё не было на этом маршруте.") + "\n\nИСТОРИЯ ЗАПРОСОВ (до 200 записей)\n" + ((_diagnosticLog.Count == 0) ? "Записей ещё нет." : string.Join("\n\n", _diagnosticLog));
			}
		}

		private void ResetDiagnostics()
		{
			LastGeneration = null;
			LastServiceRequest = null;
			_diagnosticLog.Enqueue(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " • Маршрут релея обновлён. Ожидание новых запросов.");
			while (_diagnosticLog.Count > 200)
			{
				_diagnosticLog.Dequeue();
			}
			try
			{
				this.OnDiagnostic?.Invoke(null);
			}
			catch
			{
			}
		}

		private LocalRelayService()
		{
		}

		public bool Start(string upstreamProxyUrl, int preferredPort = 8585)
		{
			lock (_lock)
			{
				if (_isRunning && _activeProxyUrl == upstreamProxyUrl && _listener != null && _listener.IsListening)
				{
					return true;
				}
				Stop();
				_activeProxyUrl = upstreamProxyUrl;
				_client = BuildHttpClient(upstreamProxyUrl);
				ResetDiagnostics();
				int num = preferredPort;
				for (int i = 0; i < 10; i++)
				{
					try
					{
						HttpListener httpListener = new HttpListener();
						httpListener.Prefixes.Add($"http://127.0.0.1:{num}/");
						httpListener.Start();
						_listener = httpListener;
						CurrentPort = num;
						_isRunning = true;
						Task.Run((Func<Task>)ListenLoopAsync);
						try
						{
							Environment.SetEnvironmentVariable("CLOUD_CODE_URL", $"http://127.0.0.1:{num}", EnvironmentVariableTarget.User);
						}
						catch
						{
						}
						Log(string.Format("[Relay] Локальный шлюз запущен на http://127.0.0.1:{0} (Upstream: {1})", num, "https://daily-cloudcode-pa.googleapis.com"));
						return true;
					}
					catch (Exception ex)
					{
						Log($"[Relay] Порт {num} недоступен ({ex.Message}), пробуем следующий...");
						num++;
					}
				}
				Log("[Relay] ОШИБКА: Не удалось занять ни один локальный порт для релея.");
				return false;
			}
		}

		public void Stop()
		{
			lock (_lock)
			{
				bool flag = _isRunning && _listener != null;
				_isRunning = false;
				try
				{
					string text = $"http://127.0.0.1:{CurrentPort}";
					if (flag && Environment.GetEnvironmentVariable("CLOUD_CODE_URL", EnvironmentVariableTarget.User) == text)
					{
						Environment.SetEnvironmentVariable("CLOUD_CODE_URL", null, EnvironmentVariableTarget.User);
					}
				}
				catch
				{
				}
				if (_listener != null)
				{
					try
					{
						_listener.Stop();
						_listener.Close();
					}
					catch
					{
					}
					_listener = null;
				}
				RetireClient(_client);
				_client = null;
				Log("[Relay] Локальный шлюз остановлен.");
			}
		}

		private RelayClient BuildHttpClient(string proxyUrl)
		{
			//IL_003a: Unknown result type (might be due to invalid IL or missing references)
			//IL_003f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0046: Unknown result type (might be due to invalid IL or missing references)
			//IL_004d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0054: Unknown result type (might be due to invalid IL or missing references)
			//IL_006f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0077: Expected O, but got Unknown
			//IL_007e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0083: Unknown result type (might be due to invalid IL or missing references)
			//IL_009c: Expected O, but got Unknown
			ProxyInfo proxyInfo = ProxyParser.Parse(proxyUrl);
			if (!proxyInfo.IsValid)
			{
				throw new ArgumentException("Неверный адрес прокси.");
			}
			int num = ProxyBridge.Instance.Start(proxyInfo);
			if (num <= 0)
			{
				throw new InvalidOperationException("Не удалось запустить мост прокси.");
			}
			HttpClientHandler val = new HttpClientHandler
			{
				AllowAutoRedirect = false,
				UseCookies = false,
				AutomaticDecompression = (DecompressionMethods.GZip | DecompressionMethods.Deflate),
				Proxy = new WebProxy($"http://127.0.0.1:{num}"),
				UseProxy = true
			};
			return new RelayClient
			{
				Http = new HttpClient((HttpMessageHandler)(object)val)
				{
					Timeout = TimeSpan.FromMinutes(10.0)
				}
			};
		}

		private async Task ListenLoopAsync()
		{
			while (_isRunning && _listener != null && _listener.IsListening)
			{
				try
				{
					HttpListenerContext context = await _listener.GetContextAsync();
					Task.Run(() => ProcessContextAsync(context));
				}
				catch (HttpListenerException)
				{
					break;
				}
				catch (Exception ex2)
				{
					if (_isRunning)
					{
						Log("[Relay] Ошибка в цикле приёма запросов: " + ex2.Message);
					}
				}
			}
		}

		private async Task ProcessContextAsync(HttpListenerContext context)
		{
			RelayClient client;
			lock (_lock)
			{
				client = _client;
				if (client == null)
				{
					context.Response.StatusCode = 503;
					context.Response.Close();
					return;
				}
				client.Requests++;
				_activeRequests++;
			}
			HttpListenerRequest req = context.Request;
			HttpListenerResponse resp = context.Response;
			string rawUrl = req.RawUrl;
			if (rawUrl.StartsWith("/gemini.pac", StringComparison.OrdinalIgnoreCase))
			{
				try
				{
					int bridgePort = ProxyBridge.Instance.CurrentPort;
					string pac =
						"function FindProxyForURL(url, host) {\n" +
						"  host = (host || '').toLowerCase();\n" +
						"  if (\n" +
						"    host === 'google.com' || dnsDomainIs(host, '.google.com') ||\n" +
						"    host === 'googleapis.com' || dnsDomainIs(host, '.googleapis.com') ||\n" +
						"    host === 'gstatic.com' || dnsDomainIs(host, '.gstatic.com') ||\n" +
						"    host === 'googleusercontent.com' || dnsDomainIs(host, '.googleusercontent.com') ||\n" +
						"    host === 'gvt1.com' || dnsDomainIs(host, '.gvt1.com') ||\n" +
						"    host === 'gvt2.com' || dnsDomainIs(host, '.gvt2.com') ||\n" +
						"    host === 'ggpht.com' || dnsDomainIs(host, '.ggpht.com') ||\n" +
						"    host === 'googlevideo.com' || dnsDomainIs(host, '.googlevideo.com') ||\n" +
						"    host === 'withgoogle.com' || dnsDomainIs(host, '.withgoogle.com') ||\n" +
						"    host === 'deepmind.com' || dnsDomainIs(host, '.deepmind.com') ||\n" +
						"    host === 'deepmind.google' || dnsDomainIs(host, '.deepmind.google') ||\n" +
						"    host === 'gemini.google' || dnsDomainIs(host, '.gemini.google') ||\n" +
						"    host === 'recaptcha.net' || dnsDomainIs(host, '.recaptcha.net') ||\n" +
						"    host === 'ai.google.dev' || dnsDomainIs(host, '.ai.google.dev')\n" +
						"  ) {\n" +
						$"    return 'PROXY 127.0.0.1:{bridgePort}';\n" +
						"  }\n" +
						"  return 'DIRECT';\n" +
						"}\n";
					byte[] pacBytes = Encoding.UTF8.GetBytes(pac);
					resp.StatusCode = 200;
					resp.ContentType = "application/x-ns-proxy-autoconfig; charset=utf-8";
					resp.Headers["Cache-Control"] = "no-store";
					resp.ContentLength64 = pacBytes.Length;
					await resp.OutputStream.WriteAsync(pacBytes, 0, pacBytes.Length);
					resp.Close();
				}
				catch
				{
				}
				finally
				{
					lock (_lock)
					{
						client.Requests--;
						_activeRequests--;
					}
				}
				return;
			}
			RelayCapture capture = RelayCapture.Begin(context.Request);
			string text = "https://daily-cloudcode-pa.googleapis.com".TrimEnd('/') + rawUrl;
			bool responseStarted = false;
			int upstreamStatusCode = 0;
			RelayResponseInspector inspector = new RelayResponseInspector();
			bool isLoadCodeAssist = rawUrl.IndexOf("loadCodeAssist", StringComparison.OrdinalIgnoreCase) >= 0;
			Log("[Relay] -> " + req.HttpMethod + " " + rawUrl + ((capture == null) ? "" : (" [capture=" + capture.Id + "]")));
			try
			{
				HttpRequestMessage upstreamReq = new HttpRequestMessage(new HttpMethod(req.HttpMethod), text);
				try
				{
					string[] allKeys = req.Headers.AllKeys;
					foreach (string text2 in allKeys)
					{
						if (!IsHopByHopHeader(text2) && !IsPrivacySensitiveHeader(text2) && !text2.Equals("Content-Type", StringComparison.OrdinalIgnoreCase) && !text2.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) && !text2.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase))
						{
							string text3 = req.Headers[text2];
							((HttpHeaders)upstreamReq.Headers).TryAddWithoutValidation(text2, text3);
						}
					}
					((HttpHeaders)upstreamReq.Headers).TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
					upstreamReq.Headers.Host = "daily-cloudcode-pa.googleapis.com";
					if (req.HasEntityBody)
					{
						MemoryStream memStream = new MemoryStream();
						await req.InputStream.CopyToAsync(memStream);
						memStream.Position = 0L;
						capture?.RequestBody(memStream);
						StreamContent val = new StreamContent((Stream)memStream);
						if (!string.IsNullOrEmpty(req.ContentType))
						{
							((HttpHeaders)((HttpContent)val).Headers).TryAddWithoutValidation("Content-Type", req.ContentType);
						}
						upstreamReq.Content = (HttpContent)(object)val;
					}
					if (!req.HasEntityBody)
					{
						capture?.RequestBody(null);
					}
					HttpResponseMessage upstreamResp = await client.Http.SendAsync(upstreamReq, (HttpCompletionOption)1);
					try
					{
						upstreamStatusCode = (int)upstreamResp.StatusCode;
						capture?.UpstreamResponse(upstreamResp);
						if (isLoadCodeAssist)
						{
							string text4 = await upstreamResp.Content.ReadAsStringAsync();
							byte[] bytes = Encoding.UTF8.GetBytes(text4);
							capture?.ResponseBytes(bytes, bytes.Length);
							inspector.Append(bytes, bytes.Length);
							PublishDiagnostic(inspector.Complete(rawUrl, (int)upstreamResp.StatusCode), client);
							string s = PatchLoadCodeAssist(text4);
							byte[] bytes2 = Encoding.UTF8.GetBytes(s);
							capture?.PatchedResponse(bytes2);
							resp.StatusCode = 200;
							resp.ContentType = "application/json; charset=utf-8";
							resp.ContentLength64 = bytes2.Length;
							responseStarted = true;
							await resp.OutputStream.WriteAsync(bytes2, 0, bytes2.Length);
							resp.Close();
							capture?.Complete(200);
							Log("[Relay] \ud83d\udfe2 Перехвачен loadCodeAssist -> Ответ loadCodeAssist обработан; доступность генерации проверяется отдельно.");
							return;
						}
						resp.StatusCode = (int)upstreamResp.StatusCode;
						foreach (KeyValuePair<string, IEnumerable<string>> item in (HttpHeaders)upstreamResp.Headers)
						{
							if (!IsHopByHopHeader(item.Key))
							{
								try
								{
									resp.Headers[item.Key] = string.Join(", ", item.Value);
								}
								catch
								{
								}
							}
						}
						foreach (KeyValuePair<string, IEnumerable<string>> item2 in (HttpHeaders)upstreamResp.Content.Headers)
						{
							if (IsHopByHopHeader(item2.Key))
							{
								continue;
							}
							if (item2.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
							{
								resp.ContentType = item2.Value.FirstOrDefault();
								continue;
							}
							try
							{
								resp.Headers[item2.Key] = string.Join(", ", item2.Value);
							}
							catch
							{
							}
						}
						if (upstreamResp.Content.Headers.ContentLength.HasValue)
						{
							resp.ContentLength64 = upstreamResp.Content.Headers.ContentLength.Value;
						}
						else
						{
							resp.SendChunked = true;
						}
						using (Stream upstreamStream = await upstreamResp.Content.ReadAsStreamAsync())
						{
							byte[] buffer = new byte[8192];
							int count;
							while ((count = await upstreamStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
							{
								capture?.ResponseBytes(buffer, count);
								inspector.Append(buffer, count);
								responseStarted = true;
								await resp.OutputStream.WriteAsync(buffer, 0, count);
								await resp.OutputStream.FlushAsync();
							}
						}
						PublishDiagnostic(inspector.Complete(rawUrl, (int)upstreamResp.StatusCode), client);
						capture?.Complete((int)upstreamResp.StatusCode);
						resp.Close();
						Log($"[Relay] <- {req.HttpMethod} {rawUrl} [{resp.StatusCode}]");
					}
					finally
					{
						((IDisposable)upstreamResp)?.Dispose();
					}
				}
				finally
				{
					((IDisposable)upstreamReq)?.Dispose();
				}
			}
			catch (Exception ex)
			{
				capture?.Failed(ex);
				RelayDiagnostic relayDiagnostic = RelayDiagnostics.TransportFailure(rawUrl, ex is TaskCanceledException, responseStarted);
				if (responseStarted && upstreamStatusCode != 0)
				{
					relayDiagnostic.HttpCode = upstreamStatusCode;
				}
				PublishDiagnostic(relayDiagnostic, client);
				Log("[Relay] ⚠\ufe0f Ошибка проксирования " + rawUrl + ": " + ex.Message);
				try
				{
					resp.StatusCode = ((ex is TaskCanceledException) ? 504 : 502);
					byte[] bytes3 = Encoding.UTF8.GetBytes("{\"error\": \"Relay gateway error: " + ex.Message + "\"}");
					resp.ContentType = "application/json";
					resp.ContentLength64 = bytes3.Length;
					await resp.OutputStream.WriteAsync(bytes3, 0, bytes3.Length);
					resp.Close();
				}
				catch
				{
				}
			}
			finally
			{
				capture?.Dispose();
				lock (_lock)
				{
					client.Requests--;
					_activeRequests--;
					if (client.Retired && client.Requests == 0)
					{
						((HttpMessageInvoker)client.Http).Dispose();
					}
				}
			}
		}

		private string PatchLoadCodeAssist(string json)
		{
			if (EnableDebugDump)
			{
				try
				{
					File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "loadCodeAssist_raw.json"), json, Encoding.UTF8);
				}
				catch
				{
				}
			}
			try
			{
				JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
				Dictionary<string, object> dictionary = javaScriptSerializer.Deserialize<Dictionary<string, object>>(json);
				if (dictionary != null)
				{
					object obj2 = null;
					string[] array = new string[4] { "inexigibleTiers", "inexigible_tiers", "ineligibleTiers", "ineligible_tiers" };
					string[] array2 = array;
					foreach (string key in array2)
					{
						if (!dictionary.ContainsKey(key) || !(dictionary[key] is IEnumerable enumerable))
						{
							continue;
						}
						foreach (object item in enumerable)
						{
							if (item is Dictionary<string, object> dictionary2 && dictionary2.ContainsKey("tier") && dictionary2["tier"] != null)
							{
								obj2 = dictionary2["tier"];
								break;
							}
						}
						if (obj2 != null)
						{
							break;
						}
					}
					array2 = array;
					foreach (string key2 in array2)
					{
						dictionary.Remove(key2);
					}
					dictionary.Remove("failureDetails");
					dictionary.Remove("failure_details");
					dictionary.Remove("projectValidationError");
					dictionary.Remove("project_validation_error");
					dictionary.Remove("error");
					if (!dictionary.ContainsKey("currentTier") || dictionary["currentTier"] == null)
					{
						if (obj2 != null)
						{
							dictionary["currentTier"] = obj2;
						}
						else
						{
							dictionary["currentTier"] = new Dictionary<string, object>
							{
								{ "id", "free-tier" },
								{ "name", "FREE_TIER" },
								{ "description", "Antigravity Free Tier" },
								{ "isDefault", true }
							};
						}
					}
					if (!dictionary.ContainsKey("allowedTiers") || !(dictionary["allowedTiers"] is IEnumerable enumerable2) || !enumerable2.GetEnumerator().MoveNext())
					{
						dictionary["allowedTiers"] = new object[1] { dictionary["currentTier"] };
					}
					string text = javaScriptSerializer.Serialize(dictionary);
					if (EnableDebugDump)
					{
						try
						{
							File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "loadCodeAssist_patched.json"), text, Encoding.UTF8);
						}
						catch
						{
						}
					}
					return text;
				}
			}
			catch (Exception ex)
			{
				Log("[Relay] Ошибка десериализации JSON loadCodeAssist: " + ex.Message + ". Применяем строковый патч.");
			}
			string input = json;
			input = Regex.Replace(input, "\"ineligible_?tiers\"\\s*:\\s*\\[[^\\]]*\\],?", "", RegexOptions.IgnoreCase);
			input = Regex.Replace(input, "\"inexigible_?tiers\"\\s*:\\s*\\[[^\\]]*\\],?", "", RegexOptions.IgnoreCase);
			input = Regex.Replace(input, "\"failure_?details\"\\s*:\\s*\\{[^\\}]*\\},?", "", RegexOptions.IgnoreCase);
			if (!input.Contains("\"currentTier\""))
			{
				input = input.TrimEnd('}', ' ', '\r', '\n') + ", \"currentTier\": {\"id\": \"free-tier\", \"name\": \"FREE_TIER\", \"description\": \"Free Tier\", \"isDefault\": true}}";
			}
			if (EnableDebugDump)
			{
				try
				{
					File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "loadCodeAssist_patched.json"), input, Encoding.UTF8);
				}
				catch
				{
				}
			}
			return input;
		}

		private static bool IsPrivacySensitiveHeader(string name)
		{
			if (string.IsNullOrEmpty(name)) return false;
			switch (name.ToLowerInvariant())
			{
			case "accept-language":
			case "x-forwarded-for":
			case "x-real-ip":
			case "forwarded":
			case "via":
			case "x-client-ip":
				return true;
			default:
				return false;
			}
		}

		private static bool IsHopByHopHeader(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return true;
			}
			switch (name.ToLowerInvariant())
			{
			case "connection":
			case "keep-alive":
			case "trailer":
			case "upgrade":
			case "proxy-authenticate":
			case "proxy-authorization":
			case "te":
			case "trailers":
			case "transfer-encoding":
			case "host":
				return true;
			default:
				return false;
			}
		}

		public void Log(string msg)
		{
			string text = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {msg}";
			if (EnableDebugDump)
			{
				try
				{
					File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "relay.log"), text + Environment.NewLine, Encoding.UTF8);
				}
				catch
				{
				}
			}
			this.OnLog?.Invoke(msg);
		}

		public void Dispose()
		{
			Stop();
		}
	}
}
