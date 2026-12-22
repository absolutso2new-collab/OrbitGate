using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Web.Script.Serialization;

namespace AntigravityGateway.Services
{
	internal sealed class RelayCapture : IDisposable
	{
		private readonly string _directory;

		private readonly Dictionary<string, object> _metadata;

		private FileStream _response;

		public string Id { get; private set; }

		private RelayCapture(HttpListenerRequest request)
		{
			Id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N");
			_directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "relay-dumps", Id);
			Directory.CreateDirectory(_directory);
			_metadata = new Dictionary<string, object>
			{
				{ "id", Id },
				{
					"startedUtc",
					DateTime.UtcNow.ToString("o")
				},
				{ "method", request.HttpMethod },
				{ "path", request.RawUrl },
				{
					"requestHeaders",
					IncomingHeaders(request)
				},
				{ "complete", false }
			};
			SaveMetadata();
			_response = File.Create(Path.Combine(_directory, "response.body.bin"));
		}

		public static RelayCapture Begin(HttpListenerRequest request)
		{
			if (!LocalRelayService.EnableDebugDump)
			{
				return null;
			}
			try
			{
				return new RelayCapture(request);
			}
			catch
			{
				return null;
			}
		}

		private static string HeaderValue(string name, string value)
		{
			switch (name.ToLowerInvariant())
			{
			case "content-encoding":
			case "x-client-version":
			case "connection":
			case "user-agent":
			case "transfer-encoding":
			case "x-goog-api-client":
			case "content-type":
			case "content-length":
			case "accept":
			case "accept-encoding":
			case "host":
				return value;
			default:
				return "[REDACTED]";
			}
		}

		private static Dictionary<string, string> IncomingHeaders(HttpListenerRequest request)
		{
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			string[] allKeys = request.Headers.AllKeys;
			foreach (string text in allKeys)
			{
				dictionary[text] = HeaderValue(text, request.Headers[text]);
			}
			return dictionary;
		}

		public void RequestBody(MemoryStream body)
		{
			try
			{
				using FileStream stream = File.Create(Path.Combine(_directory, "request.body.bin"));
				body?.WriteTo(stream);
			}
			catch
			{
			}
		}

		public void UpstreamResponse(HttpResponseMessage response)
		{
			try
			{
				_metadata["upstreamStatus"] = (int)response.StatusCode;
				Dictionary<string, string> dictionary = new Dictionary<string, string>();
				foreach (KeyValuePair<string, IEnumerable<string>> item in (HttpHeaders)response.Headers)
				{
					dictionary[item.Key] = HeaderValue(item.Key, string.Join(", ", item.Value));
				}
				foreach (KeyValuePair<string, IEnumerable<string>> item2 in (HttpHeaders)response.Content.Headers)
				{
					dictionary[item2.Key] = HeaderValue(item2.Key, string.Join(", ", item2.Value));
				}
				_metadata["responseHeaders"] = dictionary;
				SaveMetadata();
			}
			catch
			{
			}
		}

		public void ResponseBytes(byte[] bytes, int count)
		{
			try
			{
				_response?.Write(bytes, 0, count);
			}
			catch
			{
				try
				{
					_response?.Dispose();
				}
				catch
				{
				}
				_response = null;
			}
		}

		public void PatchedResponse(byte[] bytes)
		{
			try
			{
				File.WriteAllBytes(Path.Combine(_directory, "patched-response.body.bin"), bytes);
			}
			catch
			{
			}
		}

		public void Complete(int status)
		{
			_metadata["downstreamStatus"] = status;
			_metadata["complete"] = true;
		}

		public void Failed(Exception error)
		{
			_metadata["exceptionType"] = error.GetType().FullName;
		}

		private void SaveMetadata()
		{
			File.WriteAllText(Path.Combine(_directory, "metadata.json"), new JavaScriptSerializer().Serialize(_metadata), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}

		public void Dispose()
		{
			try
			{
				_response?.Dispose();
			}
			catch
			{
			}
			try
			{
				_metadata["finishedUtc"] = DateTime.UtcNow.ToString("o");
				SaveMetadata();
			}
			catch
			{
			}
		}
	}
}
