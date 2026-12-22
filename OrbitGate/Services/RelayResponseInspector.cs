using System;
using System.IO;
using System.Text;

namespace AntigravityGateway.Services
{
	public sealed class RelayResponseInspector
	{
		private const int Limit = 65536;

		private readonly MemoryStream _prefix = new MemoryStream();

		private readonly StringBuilder _line = new StringBuilder();

		private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();

		private char[] _chars = Array.Empty<char>();

		private bool _skipLine;

		private string _streamError;

		private long _bytes;

		public void Append(byte[] bytes, int count)
		{
			_bytes += count;
			int num = Math.Min(count, 65536 - (int)_prefix.Length);
			if (num > 0)
			{
				_prefix.Write(bytes, 0, num);
			}
			int maxCharCount = Encoding.UTF8.GetMaxCharCount(count);
			if (_chars.Length < maxCharCount)
			{
				_chars = new char[maxCharCount];
			}
			int chars = _decoder.GetChars(bytes, 0, count, _chars, 0);
			for (int i = 0; i < chars; i++)
			{
				if (_chars[i] == '\n')
				{
					if (!_skipLine)
					{
						InspectLine(_line.ToString());
					}
					_line.Clear();
					_skipLine = false;
				}
				else if (!_skipLine)
				{
					if (_line.Length < 65536)
					{
						_line.Append(_chars[i]);
						continue;
					}
					_line.Clear();
					_skipLine = true;
				}
			}
		}

		private void InspectLine(string line)
		{
			if (line.StartsWith("data:", StringComparison.Ordinal) && (line.IndexOf("\"error\"", StringComparison.Ordinal) >= 0 || line.IndexOf("\\u", StringComparison.Ordinal) >= 0))
			{
				string text = line.Substring(5).Trim();
				if (RelayDiagnostics.HasError(text))
				{
					_streamError = text;
				}
			}
		}

		public RelayDiagnostic Complete(string path, int code)
		{
			if (!_skipLine)
			{
				InspectLine(_line.ToString());
			}
			RelayDiagnostic relayDiagnostic = RelayDiagnostics.Analyze(path, code, _streamError ?? Encoding.UTF8.GetString(_prefix.ToArray()));
			if (!relayDiagnostic.IsError && relayDiagnostic.IsGeneration && _bytes == 0L)
			{
				relayDiagnostic.IsError = true;
				relayDiagnostic.ApiCode = "EMPTY_RESPONSE";
				relayDiagnostic.Explanation = "Google вернул пустой ответ на запрос генерации.";
				relayDiagnostic.Advice = "Повторите запрос. Если ошибка сохраняется, проверьте другой сервер.";
			}
			return relayDiagnostic;
		}
	}
}
