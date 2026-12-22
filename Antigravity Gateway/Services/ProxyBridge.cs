using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AntigravityGateway.Models;

namespace AntigravityGateway.Services
{
	public class ProxyBridge : IDisposable
	{
		private static readonly Lazy<ProxyBridge> _instance = new Lazy<ProxyBridge>(() => new ProxyBridge());

		private TcpListener _listener;

		private CancellationTokenSource _cts;

		private ProxyInfo _upstreamProxy;

		private readonly object _lock = new object();

		private int _consecutiveUpstreamFailures;

		public event Action<string> OnUpstreamFailure;

		public ProxyInfo CurrentUpstream
		{
			get
			{
				lock (_lock)
				{
					return _upstreamProxy;
				}
			}
		}

		public static ProxyBridge Instance => _instance.Value;

		public int CurrentPort { get; private set; } = 8586;


		public bool IsRunning { get; private set; }

		internal ProxyBridge()
		{
		}

		public int Start(ProxyInfo upstream, int preferredPort = 8586)
		{
			lock (_lock)
			{
				if (IsRunning && _upstreamProxy != null && string.Equals(_upstreamProxy.Scheme, upstream.Scheme, StringComparison.OrdinalIgnoreCase) && _upstreamProxy.Host == upstream.Host && _upstreamProxy.Port == upstream.Port && _upstreamProxy.Username == upstream.Username && _upstreamProxy.Password == upstream.Password)
				{
					return CurrentPort;
				}
				if (IsRunning)
				{
					_upstreamProxy = upstream;
					Interlocked.Exchange(ref _consecutiveUpstreamFailures, 0);
					LocalRelayService.Instance.Log("[ProxyBridge] Выходной прокси переключён без смены локального порта.");
					return CurrentPort;
				}
				Stop();
				_upstreamProxy = upstream;
				Interlocked.Exchange(ref _consecutiveUpstreamFailures, 0);
				_cts = new CancellationTokenSource();
				int num = preferredPort;
				for (int i = 0; i < 15; i++)
				{
					try
					{
						TcpListener listener = new TcpListener(IPAddress.Loopback, num);
						listener.Start();
						_listener = listener;
						CurrentPort = ((IPEndPoint)listener.LocalEndpoint).Port;
						IsRunning = true;
						CancellationToken token = _cts.Token;
						Task.Run(() => AcceptLoopAsync(listener, token));
						LocalRelayService.Instance.Log($"[ProxyBridge] Локальный мост запущен на 127.0.0.1:{CurrentPort} -> {upstream.Scheme}://{upstream.Host}:{upstream.Port}");
						return CurrentPort;
					}
					catch
					{
						num++;
					}
				}
				LocalRelayService.Instance.Log("[ProxyBridge] Ошибка: Не удалось выделить порт для локального моста прокси.");
				return 0;
			}
		}

		public void Stop()
		{
			lock (_lock)
			{
				IsRunning = false;
				if (_cts != null)
				{
					try
					{
						_cts.Cancel();
						_cts.Dispose();
					}
					catch
					{
					}
					_cts = null;
				}
				if (_listener != null)
				{
					try
					{
						_listener.Stop();
					}
					catch
					{
					}
					_listener = null;
				}
			}
		}

		private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
		{
			while (!token.IsCancellationRequested && IsRunning)
			{
				try
				{
					TcpClient client = await listener.AcceptTcpClientAsync();
					ProxyInfo upstream;
					lock (_lock)
					{
						upstream = _upstreamProxy;
					}
					Task.Run(() => HandleClientAsync(client, upstream, token));
				}
				catch
				{
					break;
				}
			}
		}

		private async Task HandleClientAsync(TcpClient client, ProxyInfo upstream, CancellationToken token)
		{
			using (client)
			{
				client.NoDelay = true;
				try
				{
					NetworkStream clientStream = client.GetStream();
					byte[] buffer = new byte[8192];
					int bytesRead = await clientStream.ReadAsync(buffer, 0, buffer.Length, token);
					if (bytesRead <= 0)
					{
						return;
					}
					string requestHeader = Encoding.ASCII.GetString(buffer, 0, bytesRead);
					string[] array = requestHeader.Split(new string[1] { "\r\n" }, StringSplitOptions.None);
					if (array.Length == 0)
					{
						return;
					}
					string requestLine = array[0];
					string[] reqParts = requestLine.Split(' ');
					if (reqParts.Length < 3)
					{
						return;
					}
					string method = reqParts[0].ToUpperInvariant();
					string targetHost2 = "";
					int targetPort = 80;
					Uri result2;
					if (method == "CONNECT")
					{
						targetHost2 = reqParts[1];
						targetPort = 443;
						int num = targetHost2.LastIndexOf(':');
						if (num > 0 && int.TryParse(targetHost2.Substring(num + 1), out var result))
						{
							targetPort = result;
							targetHost2 = targetHost2.Substring(0, num);
						}
					}
					else if (Uri.TryCreate(reqParts[1], UriKind.Absolute, out result2))
					{
						targetHost2 = result2.DnsSafeHost;
						targetPort = ((result2.Port > 0) ? result2.Port : (result2.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? 443 : 80));
					}
					else
					{
						string[] array2 = array;
						foreach (string text in array2)
						{
							if (text.StartsWith("Host:", StringComparison.OrdinalIgnoreCase))
							{
								string text2 = text.Substring(5).Trim();
								int num2 = text2.LastIndexOf(':');
								if (num2 > 0 && int.TryParse(text2.Substring(num2 + 1), out var result3))
								{
									targetHost2 = text2.Substring(0, num2);
									targetPort = result3;
								}
								else
								{
									targetHost2 = text2;
									targetPort = 80;
								}
								break;
							}
						}
					}
					targetHost2 = targetHost2.Trim('[', ']');
					if (string.IsNullOrEmpty(targetHost2))
					{
						return;
					}
					if (upstream == null || upstream.IsDirect)
					{
						throw new IOException("Прямое подключение (Direct) заблокировано защитой от утечки IP.");
					}
					using TcpClient upstreamClient = new TcpClient();
					upstreamClient.NoDelay = true;
					try
					{
						Task connectTask = upstreamClient.ConnectAsync(upstream.Host, upstream.Port);
						Task timeoutTask = Task.Delay(5000, token);
						if (await Task.WhenAny(connectTask, timeoutTask) == timeoutTask)
						{
							throw new TimeoutException($"Таймаут подключения к прокси {upstream.Host}:{upstream.Port} (5с)");
						}
						await connectTask;
						Interlocked.Exchange(ref _consecutiveUpstreamFailures, 0);
					}
					catch (Exception connectEx)
					{
						if (Interlocked.Increment(ref _consecutiveUpstreamFailures) >= 2)
						{
							NotifyUpstreamFailure("Прокси-сервер перестал отвечать: " + connectEx.Message);
						}
						throw;
					}
					Stream upstreamStream = upstreamClient.GetStream();
					string text3 = ProxyInfo.NormalizeScheme(upstream.Scheme);
					if (text3.StartsWith("socks", StringComparison.OrdinalIgnoreCase) || upstream.IsDirect)
					{
						if (!upstream.IsDirect)
						{
							byte[] array3 = ((!upstream.HasCredentials) ? new byte[3] { 5, 1, 0 } : new byte[4] { 5, 2, 0, 2 });
							await upstreamStream.WriteAsync(array3, 0, array3.Length, token);
							byte[] greetResp = new byte[2];
							await ReadExactAsync(upstreamStream, greetResp, 2, token);
							if (greetResp[0] != 5)
							{
								throw new IOException($"Неподдерживаемая версия протокола SOCKS: {greetResp[0]}");
							}
							if (greetResp[1] == 2)
							{
								byte[] bytes = Encoding.UTF8.GetBytes(upstream.Username ?? "");
								byte[] bytes2 = Encoding.UTF8.GetBytes(upstream.Password ?? "");
								byte[] array4 = new byte[2 + bytes.Length + 1 + bytes2.Length];
								array4[0] = 1;
								array4[1] = (byte)bytes.Length;
								Buffer.BlockCopy(bytes, 0, array4, 2, bytes.Length);
								array4[2 + bytes.Length] = (byte)bytes2.Length;
								Buffer.BlockCopy(bytes2, 0, array4, 3 + bytes.Length, bytes2.Length);
								await upstreamStream.WriteAsync(array4, 0, array4.Length, token);
								byte[] authResp2 = new byte[2];
								await ReadExactAsync(upstreamStream, authResp2, 2, token);
								if (authResp2[1] != 0)
								{
									NotifyUpstreamFailure("Прокси отклонил логин/пароль (возможно, срок прокси истёк).");
									throw new IOException($"Ошибка авторизации SOCKS5: неверный логин или пароль (код: {authResp2[1]}).");
								}
							}
							else
							{
								if (greetResp[1] == byte.MaxValue)
								{
									NotifyUpstreamFailure("Сервер SOCKS5 отклонил авторизацию (0xFF).");
									throw new IOException("Сервер SOCKS5 отклонил методы авторизации (0xFF).");
								}
								if (greetResp[1] != 0)
								{
									throw new IOException($"Неподдерживаемый метод аутентификации SOCKS5: {greetResp[1]}");
								}
							}
							byte[] array5;
							if (IPAddress.TryParse(targetHost2, out var address))
							{
								if (address.AddressFamily == AddressFamily.InterNetwork)
								{
									byte[] addressBytes = address.GetAddressBytes();
									array5 = new byte[10] { 5, 1, 0, 1, 0, 0, 0, 0, 0, 0 };
									Buffer.BlockCopy(addressBytes, 0, array5, 4, 4);
									array5[8] = (byte)(targetPort >> 8);
									array5[9] = (byte)((uint)targetPort & 0xFFu);
								}
								else if (address.AddressFamily == AddressFamily.InterNetworkV6)
								{
									byte[] addressBytes2 = address.GetAddressBytes();
									array5 = new byte[22]
									{
										5, 1, 0, 4, 0, 0, 0, 0, 0, 0,
										0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
										0, 0
									};
									Buffer.BlockCopy(addressBytes2, 0, array5, 4, 16);
									array5[20] = (byte)(targetPort >> 8);
									array5[21] = (byte)((uint)targetPort & 0xFFu);
								}
								else
								{
									byte[] bytes3 = Encoding.ASCII.GetBytes(targetHost2);
									array5 = new byte[5 + bytes3.Length + 2];
									array5[0] = 5;
									array5[1] = 1;
									array5[2] = 0;
									array5[3] = 3;
									array5[4] = (byte)bytes3.Length;
									Buffer.BlockCopy(bytes3, 0, array5, 5, bytes3.Length);
									array5[5 + bytes3.Length] = (byte)(targetPort >> 8);
									array5[6 + bytes3.Length] = (byte)((uint)targetPort & 0xFFu);
								}
							}
							else
							{
								byte[] bytes4 = Encoding.ASCII.GetBytes(targetHost2);
								array5 = new byte[5 + bytes4.Length + 2];
								array5[0] = 5;
								array5[1] = 1;
								array5[2] = 0;
								array5[3] = 3;
								array5[4] = (byte)bytes4.Length;
								Buffer.BlockCopy(bytes4, 0, array5, 5, bytes4.Length);
								array5[5 + bytes4.Length] = (byte)(targetPort >> 8);
								array5[6 + bytes4.Length] = (byte)((uint)targetPort & 0xFFu);
							}
							await upstreamStream.WriteAsync(array5, 0, array5.Length, token);
							byte[] connResp = new byte[4];
							await ReadExactAsync(upstreamStream, connResp, 4, token);
							if (connResp[1] != 0)
							{
								throw new IOException($"Сбой соединения SOCKS5 с {targetHost2}:{targetPort}: {GetSocks5Error(connResp[1])}");
							}
							switch (connResp[3])
							{
							case 1:
							{
								byte[] buffer3 = new byte[6];
								await ReadExactAsync(upstreamStream, buffer3, 6, token);
								break;
							}
							case 4:
							{
								byte[] buffer2 = new byte[18];
								await ReadExactAsync(upstreamStream, buffer2, 18, token);
								break;
							}
							case 3:
							{
								byte[] authResp2 = new byte[1];
								await ReadExactAsync(upstreamStream, authResp2, 1, token);
								byte[] array6 = new byte[authResp2[0] + 2];
								await ReadExactAsync(upstreamStream, array6, array6.Length, token);
								break;
							}
							}
						}
						if (method == "CONNECT")
						{
							byte[] bytes5 = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
							await clientStream.WriteAsync(bytes5, 0, bytes5.Length, token);
							Task task = clientStream.CopyToAsync(upstreamStream, 8192, token);
							Task task2 = upstreamStream.CopyToAsync(clientStream, 8192, token);
							await Task.WhenAny(task, task2);
						}
						else
						{
							byte[] array7 = buffer;
							int count = bytesRead;
							if (reqParts[1].StartsWith("http://", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(reqParts[1], UriKind.Absolute, out var result4))
							{
								string pathAndQuery = result4.PathAndQuery;
								string s = string.Concat(reqParts[0] + " " + pathAndQuery + " " + reqParts[2], requestHeader.Substring(requestLine.Length));
								array7 = Encoding.UTF8.GetBytes(s);
								count = array7.Length;
							}
							await upstreamStream.WriteAsync(array7, 0, count, token);
							Task task3 = clientStream.CopyToAsync(upstreamStream, 8192, token);
							Task task4 = upstreamStream.CopyToAsync(clientStream, 8192, token);
							await Task.WhenAny(task3, task4);
						}
					}
					else
					{
						if (text3.Equals("https", StringComparison.OrdinalIgnoreCase))
						{
							SslStream sslStream = new SslStream(upstreamStream, leaveInnerStreamOpen: false, (object sender, X509Certificate cert, X509Chain chain, SslPolicyErrors sslPolicyErrors) => true);
							await sslStream.AuthenticateAsClientAsync(upstream.Host);
							upstreamStream = sslStream;
						}
						string text4 = "";
						if (upstream.HasCredentials)
						{
							string s2 = upstream.Username + ":" + upstream.Password;
							string text5 = Convert.ToBase64String(Encoding.UTF8.GetBytes(s2));
							text4 = "Proxy-Authorization: Basic " + text5 + "\r\n";
						}
						if (method == "CONNECT")
						{
							string s3 = requestLine + "\r\nHost: " + reqParts[1] + "\r\n" + text4 + "Proxy-Connection: Keep-Alive\r\n\r\n";
							byte[] bytes6 = Encoding.ASCII.GetBytes(s3);
							await upstreamStream.WriteAsync(bytes6, 0, bytes6.Length, token);
							byte[] connResp = new byte[8192];
							int num3 = await upstreamStream.ReadAsync(connResp, 0, connResp.Length, token);
							if (num3 <= 0)
							{
								return;
							}
							string @string = Encoding.ASCII.GetString(connResp, 0, num3);
							if (@string.StartsWith("HTTP/1.0 200", StringComparison.OrdinalIgnoreCase) || @string.StartsWith("HTTP/1.1 200", StringComparison.OrdinalIgnoreCase))
							{
								byte[] bytes7 = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n");
								await clientStream.WriteAsync(bytes7, 0, bytes7.Length, token);
								Task task5 = clientStream.CopyToAsync(upstreamStream, 8192, token);
								Task task6 = upstreamStream.CopyToAsync(clientStream, 8192, token);
								await Task.WhenAny(task5, task6);
							}
							else
							{
								if (@string.StartsWith("HTTP/1.0 407", StringComparison.OrdinalIgnoreCase) || @string.StartsWith("HTTP/1.1 407", StringComparison.OrdinalIgnoreCase))
								{
									NotifyUpstreamFailure("HTTP-прокси вернул 407 (прокси истёк или неверный пароль).");
								}
								await clientStream.WriteAsync(connResp, 0, num3, token);
							}
						}
						else
						{
							string s4 = requestHeader.Insert(requestHeader.IndexOf("\r\n") + 2, text4);
							byte[] bytes8 = Encoding.UTF8.GetBytes(s4);
							await upstreamStream.WriteAsync(bytes8, 0, bytes8.Length, token);
							Task task7 = clientStream.CopyToAsync(upstreamStream, 8192, token);
							Task task8 = upstreamStream.CopyToAsync(clientStream, 8192, token);
							await Task.WhenAny(task7, task8);
						}
					}
					try
					{
						client.Close();
					}
					catch
					{
					}
					try
					{
						upstreamClient.Close();
					}
					catch
					{
					}
				}
				catch (Exception ex)
				{
					try
					{
						if (client.Connected)
						{
							NetworkStream stream = client.GetStream();
							string s5 = "HTTP/1.1 502 Bad Gateway\r\nContent-Type: text/plain; charset=utf-8\r\nConnection: close\r\n\r\nОшибка прокси-моста: " + ex.Message + "\r\n";
							byte[] bytes9 = Encoding.UTF8.GetBytes(s5);
							await stream.WriteAsync(bytes9, 0, bytes9.Length);
						}
					}
					catch
					{
					}
				}
			}
		}

		private void NotifyUpstreamFailure(string reason)
		{
			try
			{
				this.OnUpstreamFailure?.Invoke(reason);
			}
			catch
			{
			}
		}

		private static async Task ReadExactAsync(Stream stream, byte[] buffer, int count, CancellationToken ct)
		{
			int num;
			for (int totalRead = 0; totalRead < count; totalRead += num)
			{
				num = await stream.ReadAsync(buffer, totalRead, count - totalRead, ct);
				if (num <= 0)
				{
					throw new IOException($"Преждевременное закрытие соединения upstream прокси (получено {totalRead} из {count} байт).");
				}
			}
		}

		private static string GetSocks5Error(byte code)
		{
			return code switch
			{
				1 => "Общая ошибка SOCKS5 сервера", 
				2 => "Соединение запрещено правилами SOCKS5", 
				3 => "Сеть недоступна", 
				4 => "Хост недоступен", 
				5 => "Соединение отклонено удалённым узлом", 
				6 => "Истёк TTL", 
				7 => "Команда не поддерживается", 
				8 => "Тип адреса не поддерживается", 
				_ => $"Код ошибки SOCKS5: {code}", 
			};
		}

		public void Dispose()
		{
			Stop();
		}
	}
}
