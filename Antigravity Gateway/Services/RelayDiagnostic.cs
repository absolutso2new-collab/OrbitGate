using System;

namespace AntigravityGateway.Services
{
	public sealed class RelayDiagnostic
	{
		public DateTime Time { get; set; } = DateTime.Now;


		public string Operation { get; set; }

		public bool IsGeneration { get; set; }

		public bool IsError { get; set; }

		public int HttpCode { get; set; }

		public string ApiCode { get; set; }

		public int ApiErrorNumber { get; set; }

		public string Explanation { get; set; }

		public string Advice { get; set; }

		public string Display => $"{Time:HH:mm:ss} • {Operation} • HTTP {HttpCode}" + ((ApiErrorNumber == 0 || ApiErrorNumber == HttpCode) ? "" : $" • Google {ApiErrorNumber}") + (string.IsNullOrEmpty(ApiCode) ? "" : (" • " + ApiCode)) + "\n" + Explanation + (string.IsNullOrEmpty(Advice) ? "" : ("\n" + Advice));
	}
}
